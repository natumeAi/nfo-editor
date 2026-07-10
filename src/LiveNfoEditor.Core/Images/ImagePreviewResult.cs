namespace LiveNfoEditor.Core.Images;

public sealed class ImagePreviewResult
{
    private ImagePreviewResult(
        ImageInspectionResult inspection,
        ImagePreviewData? preview)
    {
        Inspection = inspection;
        Preview = preview;
    }

    public ImageInspectionResult Inspection { get; }

    public ImageInspectionStatus Status => Inspection.Status;

    public bool IsSuccess => Status == ImageInspectionStatus.Success;

    public ImagePreviewData? Preview { get; }

    public static ImagePreviewResult CreateSuccess(
        ImageInspectionResult inspection,
        ImagePreviewData preview)
    {
        ArgumentNullException.ThrowIfNull(inspection);
        ArgumentNullException.ThrowIfNull(preview);

        if (!inspection.IsSuccess)
        {
            throw new ArgumentException(
                "A preview requires a successful inspection.",
                nameof(inspection));
        }

        return new ImagePreviewResult(inspection, preview);
    }

    public static ImagePreviewResult CreateFailure(ImageInspectionStatus status)
    {
        return new ImagePreviewResult(
            ImageInspectionResult.CreateFailure(status),
            preview: null);
    }
}
