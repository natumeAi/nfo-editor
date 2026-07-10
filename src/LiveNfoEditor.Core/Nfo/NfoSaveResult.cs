using System.Collections.ObjectModel;

namespace LiveNfoEditor.Core.Nfo;

public sealed class NfoSaveResult
{
    private static readonly IReadOnlyList<NfoSaveRecoveryAction> ConflictActions =
        Array.AsReadOnly(
            new[]
            {
                NfoSaveRecoveryAction.Reload,
                NfoSaveRecoveryAction.CancelSave,
                NfoSaveRecoveryAction.ForceOverwrite,
            });

    private static readonly IReadOnlyList<NfoSaveRecoveryAction> RetryAction =
        Array.AsReadOnly(new[] { NfoSaveRecoveryAction.Retry });

    private NfoSaveResult(
        NfoSaveStatus status,
        NfoTargetState originalTargetState,
        NfoTemporaryFileStage temporaryFileStage,
        NfoTargetWriteOutcome targetWriteOutcome,
        NfoTemporaryFileCleanupStatus cleanupStatus,
        NfoFileConflictStatus? conflictStatus)
    {
        Status = status;
        OriginalTargetState = originalTargetState;
        TemporaryFileStage = temporaryFileStage;
        TargetWriteOutcome = targetWriteOutcome;
        CleanupStatus = cleanupStatus;
        ConflictStatus = conflictStatus;
    }

    public NfoSaveStatus Status { get; }

    public bool IsSuccess => Status is NfoSaveStatus.Saved or NfoSaveStatus.NoChanges;

    public NfoTargetState OriginalTargetState { get; }

    public NfoTemporaryFileStage TemporaryFileStage { get; }

    public NfoTargetWriteOutcome TargetWriteOutcome { get; }

    public NfoTemporaryFileCleanupStatus CleanupStatus { get; }

    public NfoFileConflictStatus? ConflictStatus { get; }

    public IReadOnlyList<NfoSaveRecoveryAction> RecoveryActions => Status switch
    {
        NfoSaveStatus.Conflict => ConflictActions,
        NfoSaveStatus.AccessFailed or
        NfoSaveStatus.TemporaryFileCreateFailed or
        NfoSaveStatus.TemporaryFileWriteFailed or
        NfoSaveStatus.TemporaryFileFlushFailed or
        NfoSaveStatus.TemporaryFileCloseFailed or
        NfoSaveStatus.ReplaceFailed or
        NfoSaveStatus.MoveFailed => RetryAction,
        _ => ReadOnlyCollection<NfoSaveRecoveryAction>.Empty,
    };

    public static NfoSaveResult Create(
        NfoSaveStatus status,
        NfoTargetState originalTargetState = NfoTargetState.Unknown,
        NfoTemporaryFileStage temporaryFileStage = NfoTemporaryFileStage.None,
        NfoTargetWriteOutcome targetWriteOutcome =
            NfoTargetWriteOutcome.NotAttempted,
        NfoTemporaryFileCleanupStatus cleanupStatus =
            NfoTemporaryFileCleanupStatus.NotRequired,
        NfoFileConflictStatus? conflictStatus = null)
    {
        if (!Enum.IsDefined(status)
            || !Enum.IsDefined(originalTargetState)
            || !Enum.IsDefined(temporaryFileStage)
            || !Enum.IsDefined(targetWriteOutcome)
            || !Enum.IsDefined(cleanupStatus))
        {
            throw new ArgumentOutOfRangeException(nameof(status));
        }

        if (status == NfoSaveStatus.Conflict
            && conflictStatus is not (
                NfoFileConflictStatus.TargetCreated or
                NfoFileConflictStatus.TargetDeleted or
                NfoFileConflictStatus.LengthChanged or
                NfoFileConflictStatus.LastWriteTimeChanged or
                NfoFileConflictStatus.ContentChanged))
        {
            throw new ArgumentException(
                "A conflict save result requires an external conflict status.",
                nameof(conflictStatus));
        }

        if (status != NfoSaveStatus.Conflict && conflictStatus is not null)
        {
            throw new ArgumentException(
                "Only a conflict save result can expose a conflict status.",
                nameof(conflictStatus));
        }

        bool hasCommittedTarget = targetWriteOutcome is
            NfoTargetWriteOutcome.Replaced or NfoTargetWriteOutcome.Moved;
        if (status == NfoSaveStatus.Saved
            && (temporaryFileStage != NfoTemporaryFileStage.Closed
                || !hasCommittedTarget
                || cleanupStatus != NfoTemporaryFileCleanupStatus.NotRequired))
        {
            throw new ArgumentException(
                "A saved result requires a closed temporary file and a committed target.",
                nameof(status));
        }

        if (status != NfoSaveStatus.Saved && hasCommittedTarget)
        {
            throw new ArgumentException(
                "Only a saved result can report a committed target.",
                nameof(targetWriteOutcome));
        }

        bool isCommitFailure = status is
            NfoSaveStatus.ReplaceFailed or NfoSaveStatus.MoveFailed;
        if (isCommitFailure
            && (temporaryFileStage != NfoTemporaryFileStage.Closed
                || targetWriteOutcome != NfoTargetWriteOutcome.Unknown))
        {
            throw new ArgumentException(
                "A commit failure requires a closed temporary file and unknown target outcome.",
                nameof(status));
        }

        if (!isCommitFailure
            && status != NfoSaveStatus.Saved
            && targetWriteOutcome != NfoTargetWriteOutcome.NotAttempted)
        {
            throw new ArgumentException(
                "A result that did not commit cannot report a target write outcome.",
                nameof(targetWriteOutcome));
        }

        if (temporaryFileStage == NfoTemporaryFileStage.None
            && cleanupStatus != NfoTemporaryFileCleanupStatus.NotRequired)
        {
            throw new ArgumentException(
                "Cleanup cannot be reported before a temporary file is owned.",
                nameof(cleanupStatus));
        }

        return new NfoSaveResult(
            status,
            originalTargetState,
            temporaryFileStage,
            targetWriteOutcome,
            cleanupStatus,
            conflictStatus);
    }
}
