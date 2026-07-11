namespace LiveNfoEditor.Core.Portability;

public sealed class RecentConcertDirectoryResult
{
    private RecentConcertDirectoryResult(RecentConcertDirectoryStatus status)
    {
        Status = status;
    }

    public RecentConcertDirectoryStatus Status { get; }

    public static RecentConcertDirectoryResult Create(
        RecentConcertDirectoryStatus status)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status));
        }

        return new RecentConcertDirectoryResult(status);
    }
}
