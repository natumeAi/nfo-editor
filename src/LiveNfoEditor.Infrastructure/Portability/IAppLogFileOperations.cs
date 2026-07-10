using LiveNfoEditor.Core.Portability;

namespace LiveNfoEditor.Infrastructure.Portability;

internal interface IAppLogFileOperations
{
    Task EnsureDirectoryAsync(
        AppLogStorageMode storageMode,
        CancellationToken cancellationToken);

    Task<long?> GetLengthAsync(
        AppLogStorageMode storageMode,
        int archiveIndex,
        CancellationToken cancellationToken);

    Task<IAppLogFile> OpenFileAsync(
        AppLogStorageMode storageMode,
        int archiveIndex,
        AppLogFileOpenMode openMode,
        CancellationToken cancellationToken);

    Task MoveFileAsync(
        AppLogStorageMode storageMode,
        int sourceArchiveIndex,
        int destinationArchiveIndex,
        CancellationToken cancellationToken);

    Task DeleteFileIfExistsAsync(
        AppLogStorageMode storageMode,
        int archiveIndex,
        CancellationToken cancellationToken);
}
