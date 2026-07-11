using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using LiveNfoEditor.Core.Images;

namespace LiveNfoEditor.Infrastructure.Images;

public sealed class ImageAssetService : IImageAssetService
{
    private static readonly byte[] PngSignature =
        [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private readonly IImageFileAccess fileAccess;

    public ImageAssetService()
        : this(new SystemImageFileAccess())
    {
    }

    internal ImageAssetService(IImageFileAccess fileAccess)
    {
        ArgumentNullException.ThrowIfNull(fileAccess);
        this.fileAccess = fileAccess;
    }

    public Task<ImageInspectionResult> InspectAsync(
        ImageReadRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (cancellationToken.IsCancellationRequested)
        {
            return Task.FromResult(
                ImageInspectionResult.CreateFailure(
                    ImageInspectionStatus.Canceled));
        }

        return Task.Run(
            () => InspectCore(request, cancellationToken),
            CancellationToken.None);
    }

    public Task<ImagePreviewResult> CreatePreviewAsync(
        ImageReadRequest request,
        int maximumPixelWidth,
        int maximumPixelHeight,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (cancellationToken.IsCancellationRequested)
        {
            return Task.FromResult(
                ImagePreviewResult.CreateFailure(
                    ImageInspectionStatus.Canceled));
        }

        return Task.Run(
            () => CreatePreviewCore(
                request,
                maximumPixelWidth,
                maximumPixelHeight,
                cancellationToken),
            CancellationToken.None);
    }

    private ImageInspectionResult InspectCore(
        ImageReadRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            ImageReadOutcome outcome = ReadImage(request, cancellationToken);
            return outcome.Inspection
                ?? ImageInspectionResult.CreateFailure(outcome.Status);
        }
        catch (OperationCanceledException)
        {
            return ImageInspectionResult.CreateFailure(
                ImageInspectionStatus.Canceled);
        }
        catch (Exception exception) when (ImageReadExceptionMapper.IsExpected(exception))
        {
            return ImageInspectionResult.CreateFailure(
                ImageReadExceptionMapper.Map(exception));
        }
    }

    private ImagePreviewResult CreatePreviewCore(
        ImageReadRequest request,
        int maximumPixelWidth,
        int maximumPixelHeight,
        CancellationToken cancellationToken)
    {
        ImageInspectionStatus? previewDimensionsFailure =
            ImageReadLimits.GetPreviewDimensionsFailure(
                maximumPixelWidth,
                maximumPixelHeight);
        if (previewDimensionsFailure is not null)
        {
            return ImagePreviewResult.CreateFailure(previewDimensionsFailure.Value);
        }

        try
        {
            ImageReadOutcome outcome = ReadImage(request, cancellationToken);
            if (outcome.Inspection is null || outcome.PixelSource is null)
            {
                return ImagePreviewResult.CreateFailure(outcome.Status);
            }

            cancellationToken.ThrowIfCancellationRequested();
            ImagePreviewData preview = CreatePreviewData(
                outcome.PixelSource,
                maximumPixelWidth,
                maximumPixelHeight,
                cancellationToken);
            return ImagePreviewResult.CreateSuccess(outcome.Inspection, preview);
        }
        catch (OperationCanceledException)
        {
            return ImagePreviewResult.CreateFailure(
                ImageInspectionStatus.Canceled);
        }
        catch (Exception exception) when (ImageReadExceptionMapper.IsExpected(exception))
        {
            return ImagePreviewResult.CreateFailure(
                ImageReadExceptionMapper.Map(exception));
        }
    }

    private ImageReadOutcome ReadImage(
        ImageReadRequest request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ImageInspectionStatus? pathFailure =
            ImagePathValidator.TryNormalizeSourcePath(
                request,
                out string normalizedSourcePath);
        if (pathFailure is not null)
        {
            return ImageReadOutcome.CreateFailure(pathFailure.Value);
        }

        cancellationToken.ThrowIfCancellationRequested();
        using Stream stream = fileAccess.OpenRead(normalizedSourcePath);
        if (!stream.CanRead || !stream.CanSeek)
        {
            return ImageReadOutcome.CreateFailure(
                ImageInspectionStatus.AccessFailed);
        }

        ImageInspectionStatus? lengthFailure =
            ImageReadLimits.GetEncodedLengthFailure(stream.Length);
        if (lengthFailure is not null)
        {
            return ImageReadOutcome.CreateFailure(lengthFailure.Value);
        }

        cancellationToken.ThrowIfCancellationRequested();
        ImageInspectionStatus? signatureFailure = ReadActualFormat(
            stream,
            cancellationToken,
            out ImageActualFormat actualFormat);
        if (signatureFailure is not null)
        {
            return ImageReadOutcome.CreateFailure(signatureFailure.Value);
        }

        cancellationToken.ThrowIfCancellationRequested();
        stream.Position = 0;
        BitmapDecoder decoder = BitmapDecoder.Create(
            stream,
            BitmapCreateOptions.PreservePixelFormat,
            BitmapCacheOption.OnLoad);
        cancellationToken.ThrowIfCancellationRequested();

        if (!DecoderMatchesFormat(decoder, actualFormat)
            || decoder.Frames.Count != 1)
        {
            return ImageReadOutcome.CreateFailure(
                ImageInspectionStatus.InvalidContent);
        }

        BitmapFrame frame = decoder.Frames[0];
        ImageInspectionStatus? dimensionsFailure =
            ImageReadLimits.GetSourceDimensionsFailure(
                frame.PixelWidth,
                frame.PixelHeight);
        if (dimensionsFailure is not null)
        {
            return ImageReadOutcome.CreateFailure(dimensionsFailure.Value);
        }

        cancellationToken.ThrowIfCancellationRequested();
        var pixelSource = new FormatConvertedBitmap(
            frame,
            PixelFormats.Bgra32,
            destinationPalette: null,
            alphaThreshold: 0);
        pixelSource.Freeze();
        ForceCompletePixelDecode(pixelSource, cancellationToken);

        ImageInspectionResult inspection = ImageInspectionResult.CreateSuccess(
            request.Purpose,
            actualFormat,
            frame.PixelWidth,
            frame.PixelHeight);
        return ImageReadOutcome.CreateSuccess(inspection, pixelSource);
    }

    private static ImageInspectionStatus? ReadActualFormat(
        Stream stream,
        CancellationToken cancellationToken,
        out ImageActualFormat actualFormat)
    {
        actualFormat = default;
        Span<byte> signature = stackalloc byte[PngSignature.Length];
        int bytesRead = 0;
        while (bytesRead < signature.Length)
        {
            cancellationToken.ThrowIfCancellationRequested();
            int count = stream.Read(signature[bytesRead..]);
            if (count == 0)
            {
                break;
            }

            bytesRead += count;
        }

        cancellationToken.ThrowIfCancellationRequested();
        ReadOnlySpan<byte> actualSignature = signature[..bytesRead];
        if (actualSignature.StartsWith(PngSignature))
        {
            actualFormat = ImageActualFormat.Png;
            return null;
        }

        if (bytesRead >= 3
            && signature[0] == 0xFF
            && signature[1] == 0xD8
            && signature[2] == 0xFF)
        {
            actualFormat = ImageActualFormat.Jpeg;
            return null;
        }

        if (IsGif(actualSignature) || IsBitmap(actualSignature))
        {
            return ImageInspectionStatus.UnsupportedFormat;
        }

        return ImageInspectionStatus.InvalidContent;
    }

    private static bool DecoderMatchesFormat(
        BitmapDecoder decoder,
        ImageActualFormat actualFormat)
    {
        return actualFormat switch
        {
            ImageActualFormat.Jpeg => decoder is JpegBitmapDecoder,
            ImageActualFormat.Png => decoder is PngBitmapDecoder,
            _ => false,
        };
    }

    private static bool IsGif(ReadOnlySpan<byte> signature)
    {
        return signature.StartsWith("GIF87a"u8)
            || signature.StartsWith("GIF89a"u8);
    }

    private static bool IsBitmap(ReadOnlySpan<byte> signature)
    {
        return signature.Length >= 2
            && signature[0] == (byte)'B'
            && signature[1] == (byte)'M';
    }

    private static void ForceCompletePixelDecode(
        BitmapSource pixelSource,
        CancellationToken cancellationToken)
    {
        if (!ImageReadLimits.TryGetBgra32BufferLayout(
            pixelSource.PixelWidth,
            pixelSource.PixelHeight,
            out int stride,
            out _))
        {
            throw new InvalidOperationException(
                "The decoded image buffer layout is invalid.");
        }

        int rowsPerChunk = Math.Max(
            1,
            Math.Min(
                pixelSource.PixelHeight,
                ImageReadLimits.DecodeChunkBytes / stride));
        byte[] buffer = new byte[checked(stride * rowsPerChunk)];

        for (int row = 0; row < pixelSource.PixelHeight; row += rowsPerChunk)
        {
            cancellationToken.ThrowIfCancellationRequested();
            int rowCount = Math.Min(rowsPerChunk, pixelSource.PixelHeight - row);
            pixelSource.CopyPixels(
                new Int32Rect(0, row, pixelSource.PixelWidth, rowCount),
                buffer,
                stride,
                offset: 0);
        }

        cancellationToken.ThrowIfCancellationRequested();
    }

    private static ImagePreviewData CreatePreviewData(
        BitmapSource pixelSource,
        int maximumPixelWidth,
        int maximumPixelHeight,
        CancellationToken cancellationToken)
    {
        double scale = Math.Min(
            1d,
            Math.Min(
                maximumPixelWidth / (double)pixelSource.PixelWidth,
                maximumPixelHeight / (double)pixelSource.PixelHeight));

        BitmapSource previewSource = pixelSource;
        if (scale < 1d)
        {
            var transformed = new TransformedBitmap(
                pixelSource,
                new ScaleTransform(scale, scale));
            transformed.Freeze();
            previewSource = transformed;
        }

        if (previewSource.PixelWidth > maximumPixelWidth
            || previewSource.PixelHeight > maximumPixelHeight
            || !ImageReadLimits.TryGetBgra32BufferLayout(
                previewSource.PixelWidth,
                previewSource.PixelHeight,
                out int stride,
                out int bufferLength))
        {
            throw new InvalidOperationException(
                "The preview dimensions exceed the validated buffer bounds.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        byte[] pixels = new byte[bufferLength];
        previewSource.CopyPixels(pixels, stride, offset: 0);
        cancellationToken.ThrowIfCancellationRequested();

        return new ImagePreviewData(
            previewSource.PixelWidth,
            previewSource.PixelHeight,
            stride,
            ImagePreviewPixelFormat.Bgra32,
            pixels);
    }

    private sealed class ImageReadOutcome
    {
        private ImageReadOutcome(
            ImageInspectionStatus status,
            ImageInspectionResult? inspection,
            BitmapSource? pixelSource)
        {
            Status = status;
            Inspection = inspection;
            PixelSource = pixelSource;
        }

        public ImageInspectionStatus Status { get; }

        public ImageInspectionResult? Inspection { get; }

        public BitmapSource? PixelSource { get; }

        public static ImageReadOutcome CreateSuccess(
            ImageInspectionResult inspection,
            BitmapSource pixelSource)
        {
            return new ImageReadOutcome(
                ImageInspectionStatus.Success,
                inspection,
                pixelSource);
        }

        public static ImageReadOutcome CreateFailure(ImageInspectionStatus status)
        {
            return new ImageReadOutcome(status, inspection: null, pixelSource: null);
        }
    }
}
