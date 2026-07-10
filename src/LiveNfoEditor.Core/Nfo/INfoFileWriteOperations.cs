namespace LiveNfoEditor.Core.Nfo;

public interface INfoFileWriteOperations
{
    Task<INfoTemporaryFile> CreateTemporaryFileAsync(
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

    Task DeleteFileIfExistsAsync(
        string filePath,
        CancellationToken cancellationToken);
}
