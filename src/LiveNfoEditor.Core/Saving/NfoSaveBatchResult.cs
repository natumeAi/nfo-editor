using LiveNfoEditor.Core.Nfo;

namespace LiveNfoEditor.Core.Saving;

public sealed class NfoSaveBatchResult
{
    private NfoSaveBatchResult(
        Guid planId,
        int attemptNumber,
        NfoSaveBatchStatus status,
        IReadOnlyList<NfoSaveItemResult> items,
        IReadOnlyList<NfoSaveProblem> problems)
    {
        PlanId = planId;
        AttemptNumber = attemptNumber;
        Status = status;
        Items = items;
        Problems = problems;
    }

    public Guid PlanId { get; }

    public int AttemptNumber { get; }

    public NfoSaveBatchStatus Status { get; }

    public bool IsAllSuccessful => Status == NfoSaveBatchStatus.Succeeded;

    public IReadOnlyList<NfoSaveItemResult> Items { get; }

    public IReadOnlyList<NfoSaveProblem> Problems { get; }

    public static NfoSaveBatchResult Create(
        Guid planId,
        int attemptNumber,
        IEnumerable<NfoSaveItemResult> items,
        IEnumerable<NfoSaveProblem>? additionalProblems = null)
    {
        if (planId == Guid.Empty)
        {
            throw new ArgumentException("A batch result requires a plan identity.", nameof(planId));
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(attemptNumber);

        ArgumentNullException.ThrowIfNull(items);
        NfoSaveItemResult[] itemSnapshot = items.ToArray();
        if (itemSnapshot.Select(static item => item.ItemKey).Distinct().Count()
            != itemSnapshot.Length)
        {
            throw new ArgumentException(
                "A batch result cannot contain duplicate item keys.",
                nameof(items));
        }

        NfoSaveProblem[] additionalProblemSnapshot = [.. additionalProblems ?? []];
        if (itemSnapshot.Length > 0
            && itemSnapshot.All(
                static item =>
                    item.Status == NfoSaveItemExecutionStatus.Succeeded)
            && additionalProblemSnapshot.Length > 0)
        {
            throw new ArgumentException(
                "A fully successful batch cannot contain additional problems.",
                nameof(additionalProblems));
        }

        NfoSaveProblem[] allProblems =
        [
            .. additionalProblemSnapshot,
            .. itemSnapshot.SelectMany(static item => item.Problems),
        ];
        NfoSaveBatchStatus status = GetStatus(itemSnapshot, allProblems);
        return new NfoSaveBatchResult(
            planId,
            attemptNumber,
            status,
            Array.AsReadOnly(itemSnapshot),
            Array.AsReadOnly(allProblems));
    }

    private static NfoSaveBatchStatus GetStatus(
        NfoSaveItemResult[] items,
        NfoSaveProblem[] problems)
    {
        if (items.Length == 0)
        {
            return problems.Length == 0
                ? NfoSaveBatchStatus.NothingToSave
                : NfoSaveBatchStatus.Failed;
        }

        int succeededCount = items.Count(
            static item => item.Status == NfoSaveItemExecutionStatus.Succeeded);
        if (succeededCount == items.Length)
        {
            return NfoSaveBatchStatus.Succeeded;
        }

        if (succeededCount > 0)
        {
            return NfoSaveBatchStatus.PartiallySucceeded;
        }

        if (items.Any(
            static item => item.Status == NfoSaveItemExecutionStatus.Failed
                && (item.FileResult?.Status == NfoSaveStatus.Canceled
                    || item.Problems.Any(
                        static problem => problem.Code == NfoSaveProblemCode.Canceled))))
        {
            return NfoSaveBatchStatus.Canceled;
        }

        if (items.Any(
            static item => item.Status == NfoSaveItemExecutionStatus.Failed
                && item.FileResult?.Status == NfoSaveStatus.Conflict))
        {
            return NfoSaveBatchStatus.Conflict;
        }

        return NfoSaveBatchStatus.Failed;
    }
}
