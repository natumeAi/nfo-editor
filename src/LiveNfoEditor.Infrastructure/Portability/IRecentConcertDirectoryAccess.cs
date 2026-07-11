namespace LiveNfoEditor.Infrastructure.Portability;

internal interface IRecentConcertDirectoryAccess
{
    Task<FileAttributes> GetAttributesAsync(
        string directoryPath,
        CancellationToken cancellationToken);
}
