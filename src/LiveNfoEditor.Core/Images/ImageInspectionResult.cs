namespace LiveNfoEditor.Core.Images;

public sealed class ImageInspectionResult
{
    private ImageInspectionResult(
        ImageInspectionStatus status,
        ImageAssetPurpose? purpose,
        ImageActualFormat? actualFormat,
        int? pixelWidth,
        int? pixelHeight,
        string? canonicalFileName)
    {
        Status = status;
        Purpose = purpose;
        ActualFormat = actualFormat;
        PixelWidth = pixelWidth;
        PixelHeight = pixelHeight;
        CanonicalFileName = canonicalFileName;
    }

    public ImageInspectionStatus Status { get; }

    public bool IsSuccess => Status == ImageInspectionStatus.Success;

    public ImageAssetPurpose? Purpose { get; }

    public ImageActualFormat? ActualFormat { get; }

    public int? PixelWidth { get; }

    public int? PixelHeight { get; }

    public string? CanonicalFileName { get; }

    public static ImageInspectionResult CreateSuccess(
        ImageAssetPurpose purpose,
        ImageActualFormat actualFormat,
        int pixelWidth,
        int pixelHeight)
    {
        if (!Enum.IsDefined(purpose))
        {
            throw new ArgumentOutOfRangeException(nameof(purpose));
        }

        if (!Enum.IsDefined(actualFormat))
        {
            throw new ArgumentOutOfRangeException(nameof(actualFormat));
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pixelWidth);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pixelHeight);

        return new ImageInspectionResult(
            ImageInspectionStatus.Success,
            purpose,
            actualFormat,
            pixelWidth,
            pixelHeight,
            GetCanonicalFileName(purpose, actualFormat));
    }

    public static ImageInspectionResult CreateFailure(ImageInspectionStatus status)
    {
        if (!Enum.IsDefined(status) || status == ImageInspectionStatus.Success)
        {
            throw new ArgumentOutOfRangeException(nameof(status));
        }

        return new ImageInspectionResult(
            status,
            purpose: null,
            actualFormat: null,
            pixelWidth: null,
            pixelHeight: null,
            canonicalFileName: null);
    }

    private static string GetCanonicalFileName(
        ImageAssetPurpose purpose,
        ImageActualFormat actualFormat)
    {
        return (purpose, actualFormat) switch
        {
            (ImageAssetPurpose.Poster, ImageActualFormat.Jpeg) => "poster.jpg",
            (ImageAssetPurpose.Poster, ImageActualFormat.Png) => "poster.png",
            (ImageAssetPurpose.Fanart, ImageActualFormat.Jpeg) => "fanart.jpg",
            (ImageAssetPurpose.Fanart, ImageActualFormat.Png) => "fanart.png",
            _ => throw new ArgumentOutOfRangeException(nameof(purpose)),
        };
    }
}
