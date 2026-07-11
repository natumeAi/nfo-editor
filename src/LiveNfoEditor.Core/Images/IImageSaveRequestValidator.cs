namespace LiveNfoEditor.Core.Images;

public interface IImageSaveRequestValidator
{
    Task<ImageSavePreflightResult> ValidateAsync(
        ImageSaveRequest request,
        CancellationToken cancellationToken);

    Task<ImageSavePreflightResult> ValidateContentAsync(
        ImageSaveRequest request,
        string imageFilePath,
        ImageSourceKind sourceKind,
        CancellationToken cancellationToken);
}
