namespace LiveNfoEditor.Core.Saving;

public sealed class ConcertSaveBatchResult
{
    private readonly NfoSaveBatchResult? nfoResult;

    private ConcertSaveBatchResult(
        Guid planId,
        int attemptNumber,
        ConcertSaveBatchStatus status,
        IReadOnlyList<ConcertSaveItemResult> items,
        IReadOnlyList<ConcertSaveProblem> problems,
        NfoSaveBatchResult? nfoResult)
    {
        PlanId = planId;
        AttemptNumber = attemptNumber;
        Status = status;
        Items = items;
        Problems = problems;
        this.nfoResult = nfoResult;
    }

    public Guid PlanId { get; }

    public int AttemptNumber { get; }

    public ConcertSaveBatchStatus Status { get; }

    public bool IsAllSuccessful => Status == ConcertSaveBatchStatus.Succeeded;

    public IReadOnlyList<ConcertSaveItemResult> Items { get; }

    public IReadOnlyList<ConcertSaveProblem> Problems { get; }

    internal NfoSaveBatchResult? NfoResult => nfoResult;

    internal static ConcertSaveBatchResult Create(
        Guid planId,
        int attemptNumber,
        IEnumerable<ConcertSaveItemResult> items,
        IEnumerable<ConcertSaveProblem>? additionalProblems,
        NfoSaveBatchResult? nfoResult)
    {
        if (planId == Guid.Empty)
        {
            throw new ArgumentException(
                "A concert save result requires a plan identity.",
                nameof(planId));
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(attemptNumber);
        ArgumentNullException.ThrowIfNull(items);

        ConcertSaveItemResult[] itemSnapshot = items.ToArray();
        if (itemSnapshot.Select(static item => item.ItemKey).Distinct().Count()
            != itemSnapshot.Length)
        {
            throw new ArgumentException(
                "A concert save result cannot contain duplicate item keys.",
                nameof(items));
        }

        ConcertSaveProblem[] additionalSnapshot = [.. additionalProblems ?? []];
        if (itemSnapshot.Length > 0
            && itemSnapshot.All(static item =>
                item.Status == ConcertSaveItemExecutionStatus.Succeeded)
            && additionalSnapshot.Length > 0)
        {
            throw new ArgumentException(
                "A fully successful result cannot contain additional problems.",
                nameof(additionalProblems));
        }

        ConcertSaveProblem[] allProblems =
        [
            .. additionalSnapshot,
            .. itemSnapshot.SelectMany(static item => item.Problems),
        ];
        ConcertSaveBatchStatus status = GetStatus(itemSnapshot, allProblems);
        return new ConcertSaveBatchResult(
            planId,
            attemptNumber,
            status,
            Array.AsReadOnly(itemSnapshot),
            Array.AsReadOnly(allProblems),
            nfoResult);
    }

    private static ConcertSaveBatchStatus GetStatus(
        ConcertSaveItemResult[] items,
        ConcertSaveProblem[] problems)
    {
        if (items.Length == 0)
        {
            if (problems.Length == 0)
            {
                return ConcertSaveBatchStatus.NothingToSave;
            }

            return GetProblemStatus(problems);
        }

        if (items.All(static item =>
            item.Status == ConcertSaveItemExecutionStatus.Succeeded))
        {
            return ConcertSaveBatchStatus.Succeeded;
        }

        if (items.Any(static item => item.Status is
            ConcertSaveItemExecutionStatus.Succeeded or
            ConcertSaveItemExecutionStatus.PartiallySucceeded))
        {
            return ConcertSaveBatchStatus.PartiallySucceeded;
        }

        if (items.Any(static item =>
                item.Status == ConcertSaveItemExecutionStatus.Canceled)
            || problems.Any(static problem =>
                problem.Code == ConcertSaveProblemCode.Canceled))
        {
            return ConcertSaveBatchStatus.Canceled;
        }

        if (items.Any(static item =>
                item.Status == ConcertSaveItemExecutionStatus.Conflict)
            || HasConflictProblem(problems))
        {
            return ConcertSaveBatchStatus.Conflict;
        }

        return ConcertSaveBatchStatus.Failed;
    }

    private static ConcertSaveBatchStatus GetProblemStatus(
        ConcertSaveProblem[] problems)
    {
        if (problems.Any(static problem =>
            problem.Code == ConcertSaveProblemCode.Canceled))
        {
            return ConcertSaveBatchStatus.Canceled;
        }

        return HasConflictProblem(problems)
            ? ConcertSaveBatchStatus.Conflict
            : ConcertSaveBatchStatus.Failed;
    }

    private static bool HasConflictProblem(ConcertSaveProblem[] problems)
    {
        return problems.Any(static problem => problem.Code is
            ConcertSaveProblemCode.ExternalTargetCreated or
            ConcertSaveProblemCode.ExternalTargetDeleted or
            ConcertSaveProblemCode.ExternalLengthChanged or
            ConcertSaveProblemCode.ExternalLastWriteTimeChanged or
            ConcertSaveProblemCode.ExternalContentChanged);
    }
}
