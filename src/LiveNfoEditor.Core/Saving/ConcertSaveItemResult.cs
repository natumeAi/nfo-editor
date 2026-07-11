namespace LiveNfoEditor.Core.Saving;

public sealed class ConcertSaveItemResult
{
    private ConcertSaveItemResult(
        ConcertSaveItemKey itemKey,
        ConcertSaveItemExecutionStatus status,
        IEnumerable<ConcertSaveProblem> problems)
    {
        ConcertSaveProblem[] problemSnapshot = problems.ToArray();
        if (problemSnapshot.Any(problem => problem.ItemKey != itemKey))
        {
            throw new ArgumentException(
                "An item result can only contain problems for the same item.",
                nameof(problems));
        }

        bool succeeded = status == ConcertSaveItemExecutionStatus.Succeeded;
        if (succeeded == (problemSnapshot.Length > 0))
        {
            throw new ArgumentException(
                "Only an incomplete item result can contain problems.",
                nameof(problems));
        }

        ItemKey = itemKey;
        Status = status;
        Problems = Array.AsReadOnly(problemSnapshot);
    }

    public ConcertSaveItemKey ItemKey { get; }

    public ConcertSaveItemKind Kind => ItemKey.Kind;

    public ConcertSaveItemExecutionStatus Status { get; }

    public IReadOnlyList<ConcertSaveProblem> Problems { get; }

    public static ConcertSaveItemResult CreateSucceeded(
        ConcertSaveItemKey itemKey)
    {
        return new ConcertSaveItemResult(
            itemKey,
            ConcertSaveItemExecutionStatus.Succeeded,
            []);
    }

    public static ConcertSaveItemResult CreateIncomplete(
        ConcertSaveItemKey itemKey,
        ConcertSaveItemExecutionStatus status,
        IEnumerable<ConcertSaveProblem> problems)
    {
        ArgumentNullException.ThrowIfNull(problems);
        if (!Enum.IsDefined(status)
            || status == ConcertSaveItemExecutionStatus.Succeeded)
        {
            throw new ArgumentOutOfRangeException(nameof(status));
        }

        return new ConcertSaveItemResult(itemKey, status, problems);
    }
}
