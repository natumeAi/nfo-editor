namespace LiveNfoEditor.Infrastructure.Portability;

internal sealed class SystemRecentConcertDirectoryAccess :
    IRecentConcertDirectoryAccess
{
    public Task<FileAttributes> GetAttributesAsync(
        string directoryPath,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directoryPath);
        return Task.Run(
            () => File.GetAttributes(directoryPath),
            cancellationToken);
    }
}
