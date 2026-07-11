using LiveNfoEditor.Core.Nfo;

namespace LiveNfoEditor.Core.Saving;

public sealed class NfoSaveItemResult
{
    private NfoSaveItemResult(
        NfoSaveItemKey itemKey,
        NfoSaveItemExecutionStatus status,
        NfoSaveResult? fileResult,
        IEnumerable<NfoSaveProblem> problems)
    {
        NfoSaveProblem[] problemSnapshot = problems.ToArray();
        if (problemSnapshot.Any(problem => problem.ItemKey != itemKey))
        {
            throw new ArgumentException(
                "An item result can only contain problems for the same item.",
                nameof(problems));
        }

        ItemKey = itemKey;
        Status = status;
        FileResult = fileResult;
        Problems = Array.AsReadOnly(problemSnapshot);
    }

    public NfoSaveItemKey ItemKey { get; }

    public NfoDocumentKind DocumentKind => ItemKey.DocumentKind;

    public NfoSaveItemExecutionStatus Status { get; }

    public NfoSaveResult? FileResult { get; }

    public IReadOnlyList<NfoSaveProblem> Problems { get; }

    public static NfoSaveItemResult CreateSucceeded(
        NfoSaveItemKey itemKey,
        NfoSaveResult fileResult)
    {
        ArgumentNullException.ThrowIfNull(fileResult);
        if (!fileResult.IsSuccess)
        {
            throw new ArgumentException(
                "A succeeded item requires a successful file result.",
                nameof(fileResult));
        }

        return new NfoSaveItemResult(
            itemKey,
            NfoSaveItemExecutionStatus.Succeeded,
            fileResult,
            []);
    }

    public static NfoSaveItemResult CreateFailed(
        NfoSaveItemKey itemKey,
        NfoSaveResult? fileResult,
        IEnumerable<NfoSaveProblem> problems)
    {
        ArgumentNullException.ThrowIfNull(problems);
        NfoSaveProblem[] problemSnapshot = problems.ToArray();
        if (fileResult?.IsSuccess == true || problemSnapshot.Length == 0)
        {
            throw new ArgumentException(
                "A failed item requires a non-success result and a problem.",
                nameof(problems));
        }

        return new NfoSaveItemResult(
            itemKey,
            NfoSaveItemExecutionStatus.Failed,
            fileResult,
            problemSnapshot);
    }

    public static NfoSaveItemResult CreateNotAttempted(
        NfoSaveItemKey itemKey,
        NfoSaveProblem problem)
    {
        ArgumentNullException.ThrowIfNull(problem);
        return new NfoSaveItemResult(
            itemKey,
            NfoSaveItemExecutionStatus.NotAttempted,
            fileResult: null,
            [problem]);
    }
}
