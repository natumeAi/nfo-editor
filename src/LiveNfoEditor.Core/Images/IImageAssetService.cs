namespace LiveNfoEditor.Core.Images;

public interface IImageAssetService
{
    Task<ImageInspectionResult> InspectAsync(
        ImageReadRequest request,
        CancellationToken cancellationToken);

    Task<ImagePreviewResult> CreatePreviewAsync(
        ImageReadRequest request,
        int maximumPixelWidth,
        int maximumPixelHeight,
        CancellationToken cancellationToken);
}
