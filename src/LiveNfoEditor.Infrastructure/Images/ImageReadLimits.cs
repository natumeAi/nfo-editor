using LiveNfoEditor.Core.Images;

namespace LiveNfoEditor.Infrastructure.Images;

internal static class ImageReadLimits
{
    public const long MaximumEncodedFileBytes = 32L * 1024 * 1024;
    public const long MaximumSourcePixelCount = 40_000_000;
    public const int MaximumSourceDimension = 32_768;
    public const int MaximumPreviewDimension = 4_096;
    public const long MaximumPreviewPixelCount =
        (long)MaximumPreviewDimension * MaximumPreviewDimension;
    public const int Bgra32BytesPerPixel = 4;
    public const int DecodeChunkBytes = 1024 * 1024;

    public static ImageInspectionStatus? GetEncodedLengthFailure(long length)
    {
        if (length == 0)
        {
            return ImageInspectionStatus.EmptyFile;
        }

        return length < 0 || length > MaximumEncodedFileBytes
            ? ImageInspectionStatus.EncodedFileTooLarge
            : null;
    }

    public static ImageInspectionStatus? GetSourceDimensionsFailure(
        int pixelWidth,
        int pixelHeight)
    {
        if (pixelWidth <= 0 || pixelHeight <= 0)
        {
            return ImageInspectionStatus.InvalidContent;
        }

        if (pixelWidth > MaximumSourceDimension
            || pixelHeight > MaximumSourceDimension)
        {
            return ImageInspectionStatus.SourceDimensionsExceeded;
        }

        long pixelCount;
        try
        {
            pixelCount = checked((long)pixelWidth * pixelHeight);
        }
        catch (OverflowException)
        {
            return ImageInspectionStatus.PixelCountExceeded;
        }

        return pixelCount > MaximumSourcePixelCount
            ? ImageInspectionStatus.PixelCountExceeded
            : null;
    }

    public static ImageInspectionStatus? GetPreviewDimensionsFailure(
        int maximumPixelWidth,
        int maximumPixelHeight)
    {
        if (maximumPixelWidth <= 0 || maximumPixelHeight <= 0)
        {
            return ImageInspectionStatus.InvalidPreviewDimensions;
        }

        if (maximumPixelWidth > MaximumPreviewDimension
            || maximumPixelHeight > MaximumPreviewDimension)
        {
            return ImageInspectionStatus.PreviewDimensionsExceeded;
        }

        long pixelCount;
        try
        {
            pixelCount = checked((long)maximumPixelWidth * maximumPixelHeight);
        }
        catch (OverflowException)
        {
            return ImageInspectionStatus.PreviewDimensionsExceeded;
        }

        return pixelCount > MaximumPreviewPixelCount
            ? ImageInspectionStatus.PreviewDimensionsExceeded
            : null;
    }

    public static bool TryGetBgra32BufferLayout(
        int pixelWidth,
        int pixelHeight,
        out int stride,
        out int bufferLength)
    {
        stride = 0;
        bufferLength = 0;

        try
        {
            stride = checked(pixelWidth * Bgra32BytesPerPixel);
            bufferLength = checked(stride * pixelHeight);
            return pixelWidth > 0 && pixelHeight > 0;
        }
        catch (OverflowException)
        {
            return false;
        }
    }
}
