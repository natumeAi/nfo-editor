using System.Security;
using LiveNfoEditor.Core.Portability;

namespace LiveNfoEditor.Infrastructure.Portability;

public sealed class RecentConcertDirectoryService :
    IRecentConcertDirectoryService
{
    private readonly IRecentConcertDirectoryAccess directoryAccess;

    public RecentConcertDirectoryService()
        : this(new SystemRecentConcertDirectoryAccess())
    {
    }

    internal RecentConcertDirectoryService(
        IRecentConcertDirectoryAccess directoryAccess)
    {
        this.directoryAccess = directoryAccess
            ?? throw new ArgumentNullException(nameof(directoryAccess));
    }

    public async Task<RecentConcertDirectoryResult> CheckAsync(
        string? directoryPath,
        CancellationToken cancellationToken)
    {
        if (directoryPath is null)
        {
            return RecentConcertDirectoryResult.Create(
                RecentConcertDirectoryStatus.NotConfigured);
        }

        if (cancellationToken.IsCancellationRequested)
        {
            return RecentConcertDirectoryResult.Create(
                RecentConcertDirectoryStatus.Canceled);
        }

        string normalizedPath;
        try
        {
            if (string.IsNullOrWhiteSpace(directoryPath)
                || !Path.IsPathFullyQualified(directoryPath))
            {
                return RecentConcertDirectoryResult.Create(
                    RecentConcertDirectoryStatus.Inaccessible);
            }

            normalizedPath = Path.GetFullPath(directoryPath);
        }
        catch (Exception exception)
            when (exception is ArgumentException or NotSupportedException)
        {
            return RecentConcertDirectoryResult.Create(
                RecentConcertDirectoryStatus.Inaccessible);
        }

        try
        {
            FileAttributes attributes = await directoryAccess.GetAttributesAsync(
                normalizedPath,
                cancellationToken).ConfigureAwait(false);
            return RecentConcertDirectoryResult.Create(
                (attributes & FileAttributes.Directory) != 0
                    ? RecentConcertDirectoryStatus.Available
                    : RecentConcertDirectoryStatus.Missing);
        }
        catch (OperationCanceledException)
        {
            return RecentConcertDirectoryResult.Create(
                RecentConcertDirectoryStatus.Canceled);
        }
        catch (Exception exception)
            when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return RecentConcertDirectoryResult.Create(
                RecentConcertDirectoryStatus.Missing);
        }
        catch (Exception exception)
            when (exception is UnauthorizedAccessException or
                SecurityException or
                IOException or
                ArgumentException or
                NotSupportedException)
        {
            return RecentConcertDirectoryResult.Create(
                RecentConcertDirectoryStatus.Inaccessible);
        }
    }
}
