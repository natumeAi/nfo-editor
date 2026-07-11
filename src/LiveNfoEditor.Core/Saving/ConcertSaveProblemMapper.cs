using LiveNfoEditor.Core.Images;
using LiveNfoEditor.Core.Nfo;

namespace LiveNfoEditor.Core.Saving;

internal static class ConcertSaveProblemMapper
{
    public static ConcertSaveProblem MapNfoProblem(NfoSaveProblem problem)
    {
        ArgumentNullException.ThrowIfNull(problem);
        ConcertSaveItemKey? itemKey = problem.ItemKey is { } nfoKey
            ? ConcertSaveItemKey.FromNfo(nfoKey)
            : null;
        return new ConcertSaveProblem(
            MapNfoCode(problem.Code),
            problem.Scope == NfoSaveProblemScope.Item
                ? ConcertSaveProblemScope.Item
                : ConcertSaveProblemScope.Batch,
            itemKey,
            problem.RecoveryActions.Select(MapNfoAction));
    }

    public static ConcertSaveItemResult MapNfoItem(NfoSaveItemResult item)
    {
        ArgumentNullException.ThrowIfNull(item);
        ConcertSaveItemKey itemKey = ConcertSaveItemKey.FromNfo(item.ItemKey);
        if (item.Status == NfoSaveItemExecutionStatus.Succeeded)
        {
            return ConcertSaveItemResult.CreateSucceeded(itemKey);
        }

        ConcertSaveItemExecutionStatus status = item.Status ==
            NfoSaveItemExecutionStatus.NotAttempted
                ? ConcertSaveItemExecutionStatus.NotAttempted
                : item.FileResult?.Status == NfoSaveStatus.Conflict
                    ? ConcertSaveItemExecutionStatus.Conflict
                    : item.FileResult?.Status == NfoSaveStatus.Canceled
                        || item.Problems.Any(static problem =>
                            problem.Code == NfoSaveProblemCode.Canceled)
                            ? ConcertSaveItemExecutionStatus.Canceled
                            : ConcertSaveItemExecutionStatus.Failed;
        return ConcertSaveItemResult.CreateIncomplete(
            itemKey,
            status,
            item.Problems.Select(MapNfoProblem));
    }

    public static ConcertSaveItemResult MapImageResult(
        ConcertSaveItemKey itemKey,
        ImageSaveResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (result.IsSuccess)
        {
            return ConcertSaveItemResult.CreateSucceeded(itemKey);
        }

        ConcertSaveItemExecutionStatus status = result.IsPartialSuccess
            ? ConcertSaveItemExecutionStatus.PartiallySucceeded
            : result.Status == ImageSaveStatus.Conflict
                ? ConcertSaveItemExecutionStatus.Conflict
                : result.Status == ImageSaveStatus.Canceled
                    ? ConcertSaveItemExecutionStatus.Canceled
                    : ConcertSaveItemExecutionStatus.Failed;
        IEnumerable<ConcertSaveRecoveryAction> recoveryActions =
            result.IsPartialSuccess
                ? [ConcertSaveRecoveryAction.Reload]
                : result.RecoveryActions.Select(MapImageAction);
        List<ConcertSaveProblem> problems =
        [
            new ConcertSaveProblem(
                MapImageCode(result),
                ConcertSaveProblemScope.Item,
                itemKey,
                recoveryActions),
        ];
        if (result.TemporaryCleanupStatus ==
            ImageTemporaryFileCleanupStatus.Failed)
        {
            problems.Add(new ConcertSaveProblem(
                ConcertSaveProblemCode.TemporaryFileCleanupFailed,
                ConcertSaveProblemScope.Item,
                itemKey,
                [ConcertSaveRecoveryAction.Retry]));
        }

        return ConcertSaveItemResult.CreateIncomplete(itemKey, status, problems);
    }

    public static ConcertSaveItemResult CreateCanceled(
        ConcertSaveItemKey itemKey)
    {
        return ConcertSaveItemResult.CreateIncomplete(
            itemKey,
            ConcertSaveItemExecutionStatus.Canceled,
            [
                new ConcertSaveProblem(
                    ConcertSaveProblemCode.Canceled,
                    ConcertSaveProblemScope.Item,
                    itemKey),
            ]);
    }

    public static ConcertSaveItemResult CreateNotAttempted(
        ConcertSaveItemKey itemKey,
        bool retryAvailable)
    {
        return ConcertSaveItemResult.CreateIncomplete(
            itemKey,
            ConcertSaveItemExecutionStatus.NotAttempted,
            [
                new ConcertSaveProblem(
                    ConcertSaveProblemCode.NotAttempted,
                    ConcertSaveProblemScope.Item,
                    itemKey,
                    retryAvailable ? [ConcertSaveRecoveryAction.Retry] : []),
            ]);
    }

    private static ConcertSaveProblemCode MapNfoCode(NfoSaveProblemCode code)
    {
        return code switch
        {
            NfoSaveProblemCode.DomainValidationFailed =>
                ConcertSaveProblemCode.DomainValidationFailed,
            NfoSaveProblemCode.DuplicateTarget =>
                ConcertSaveProblemCode.DuplicateTarget,
            NfoSaveProblemCode.CandidateSourceUnavailable =>
                ConcertSaveProblemCode.CandidateSourceUnavailable,
            NfoSaveProblemCode.CandidateMissing =>
                ConcertSaveProblemCode.CandidateMissing,
            NfoSaveProblemCode.MalformedXml => ConcertSaveProblemCode.MalformedXml,
            NfoSaveProblemCode.UnexpectedRootElement =>
                ConcertSaveProblemCode.UnexpectedRootElement,
            NfoSaveProblemCode.NamespaceNotSupported =>
                ConcertSaveProblemCode.NamespaceNotSupported,
            NfoSaveProblemCode.UnsupportedEncoding =>
                ConcertSaveProblemCode.UnsupportedEncoding,
            NfoSaveProblemCode.InvalidMetadata =>
                ConcertSaveProblemCode.InvalidMetadata,
            NfoSaveProblemCode.InvalidPath => ConcertSaveProblemCode.InvalidPath,
            NfoSaveProblemCode.AccessFailed => ConcertSaveProblemCode.AccessFailed,
            NfoSaveProblemCode.Canceled => ConcertSaveProblemCode.Canceled,
            NfoSaveProblemCode.ExternalTargetCreated =>
                ConcertSaveProblemCode.ExternalTargetCreated,
            NfoSaveProblemCode.ExternalTargetDeleted =>
                ConcertSaveProblemCode.ExternalTargetDeleted,
            NfoSaveProblemCode.ExternalLengthChanged =>
                ConcertSaveProblemCode.ExternalLengthChanged,
            NfoSaveProblemCode.ExternalLastWriteTimeChanged =>
                ConcertSaveProblemCode.ExternalLastWriteTimeChanged,
            NfoSaveProblemCode.ExternalContentChanged =>
                ConcertSaveProblemCode.ExternalContentChanged,
            NfoSaveProblemCode.TemporaryFileCreateFailed =>
                ConcertSaveProblemCode.TemporaryFileCreateFailed,
            NfoSaveProblemCode.TemporaryFileWriteFailed =>
                ConcertSaveProblemCode.TemporaryFileWriteFailed,
            NfoSaveProblemCode.TemporaryFileFlushFailed =>
                ConcertSaveProblemCode.TemporaryFileFlushFailed,
            NfoSaveProblemCode.TemporaryFileCloseFailed =>
                ConcertSaveProblemCode.TemporaryFileCloseFailed,
            NfoSaveProblemCode.ReplaceFailed => ConcertSaveProblemCode.ReplaceFailed,
            NfoSaveProblemCode.MoveFailed => ConcertSaveProblemCode.MoveFailed,
            NfoSaveProblemCode.TemporaryFileCleanupFailed =>
                ConcertSaveProblemCode.TemporaryFileCleanupFailed,
            NfoSaveProblemCode.NotAttempted =>
                ConcertSaveProblemCode.NotAttempted,
            _ => throw new ArgumentOutOfRangeException(nameof(code)),
        };
    }

    private static ConcertSaveRecoveryAction MapNfoAction(
        NfoSaveRecoveryAction action)
    {
        return action switch
        {
            NfoSaveRecoveryAction.Reload => ConcertSaveRecoveryAction.Reload,
            NfoSaveRecoveryAction.CancelSave => ConcertSaveRecoveryAction.CancelSave,
            NfoSaveRecoveryAction.ForceOverwrite =>
                ConcertSaveRecoveryAction.ForceOverwrite,
            NfoSaveRecoveryAction.Retry => ConcertSaveRecoveryAction.Retry,
            NfoSaveRecoveryAction.ReviewMetadata =>
                ConcertSaveRecoveryAction.ReviewMetadata,
            NfoSaveRecoveryAction.SelectFolder =>
                ConcertSaveRecoveryAction.SelectFolder,
            NfoSaveRecoveryAction.Rebuild => ConcertSaveRecoveryAction.Rebuild,
            _ => throw new ArgumentOutOfRangeException(nameof(action)),
        };
    }

    private static ConcertSaveProblemCode MapImageCode(ImageSaveResult result)
    {
        return result.Status switch
        {
            ImageSaveStatus.SavedWithCleanupFailures =>
                ConcertSaveProblemCode.ImageVariantCleanupFailed,
            ImageSaveStatus.DeletedWithFailures =>
                ConcertSaveProblemCode.ImageVariantDeleteFailed,
            ImageSaveStatus.Conflict => MapImageConflict(result.ConflictStatus),
            ImageSaveStatus.InvalidRequest =>
                ConcertSaveProblemCode.InvalidImageRequest,
            ImageSaveStatus.AccessFailed => ConcertSaveProblemCode.AccessFailed,
            ImageSaveStatus.TemporaryFileCreateFailed =>
                ConcertSaveProblemCode.TemporaryFileCreateFailed,
            ImageSaveStatus.TemporaryFileCopyFailed =>
                ConcertSaveProblemCode.TemporaryFileCopyFailed,
            ImageSaveStatus.TemporaryFileFlushFailed =>
                ConcertSaveProblemCode.TemporaryFileFlushFailed,
            ImageSaveStatus.TemporaryFileCloseFailed =>
                ConcertSaveProblemCode.TemporaryFileCloseFailed,
            ImageSaveStatus.ReplaceFailed => ConcertSaveProblemCode.ReplaceFailed,
            ImageSaveStatus.MoveFailed => ConcertSaveProblemCode.MoveFailed,
            ImageSaveStatus.DeleteFailed => ConcertSaveProblemCode.DeleteFailed,
            ImageSaveStatus.Canceled => ConcertSaveProblemCode.Canceled,
            _ => throw new ArgumentOutOfRangeException(nameof(result)),
        };
    }

    private static ConcertSaveProblemCode MapImageConflict(
        ImageFileConflictStatus? status)
    {
        return status switch
        {
            ImageFileConflictStatus.TargetCreated =>
                ConcertSaveProblemCode.ExternalTargetCreated,
            ImageFileConflictStatus.TargetDeleted =>
                ConcertSaveProblemCode.ExternalTargetDeleted,
            ImageFileConflictStatus.LengthChanged =>
                ConcertSaveProblemCode.ExternalLengthChanged,
            ImageFileConflictStatus.LastWriteTimeChanged =>
                ConcertSaveProblemCode.ExternalLastWriteTimeChanged,
            ImageFileConflictStatus.ContentChanged =>
                ConcertSaveProblemCode.ExternalContentChanged,
            _ => throw new ArgumentOutOfRangeException(nameof(status)),
        };
    }

    private static ConcertSaveRecoveryAction MapImageAction(
        ImageSaveRecoveryAction action)
    {
        return action switch
        {
            ImageSaveRecoveryAction.Reload => ConcertSaveRecoveryAction.Reload,
            ImageSaveRecoveryAction.CancelSave =>
                ConcertSaveRecoveryAction.CancelSave,
            ImageSaveRecoveryAction.ForceOverwrite =>
                ConcertSaveRecoveryAction.ForceOverwrite,
            ImageSaveRecoveryAction.Retry => ConcertSaveRecoveryAction.Retry,
            _ => throw new ArgumentOutOfRangeException(nameof(action)),
        };
    }
}
