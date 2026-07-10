namespace LiveNfoEditor.Core.Images;

public interface IImageFileWriteOperations
{
    Task<IImageTemporaryFile> CreateTemporaryFileAsync(
        string temporaryFilePath,
        CancellationToken cancellationToken);

    Task ReplaceFileAsync(
        string temporaryFilePath,
        string targetFilePath,
        CancellationToken cancellationToken);

    Task MoveFileAsync(
        string temporaryFilePath,
        string targetFilePath,
        CancellationToken cancellationToken);

    Task<bool> DeleteManagedFileAsync(
        string managedFilePath,
        CancellationToken cancellationToken);

    Task DeleteTemporaryFileIfExistsAsync(
        string temporaryFilePath,
        CancellationToken cancellationToken);
}
