namespace LiveNfoEditor.Core.Images;

public interface IImageFileSaveService
{
    Task<ImageSaveResult> SaveAsync(
        ImageSaveRequest request,
        CancellationToken cancellationToken);
}
