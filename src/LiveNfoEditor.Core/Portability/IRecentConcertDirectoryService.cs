namespace LiveNfoEditor.Core.Portability;

public interface IRecentConcertDirectoryService
{
    Task<RecentConcertDirectoryResult> CheckAsync(
        string? directoryPath,
        CancellationToken cancellationToken);
}
