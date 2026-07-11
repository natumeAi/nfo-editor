using System.Collections.ObjectModel;

namespace LiveNfoEditor.Core.Images;

public sealed class ImageSaveResult
{
    private static readonly IReadOnlyList<ImageSaveRecoveryAction> ConflictActions =
        Array.AsReadOnly(
            new[]
            {
                ImageSaveRecoveryAction.Reload,
                ImageSaveRecoveryAction.CancelSave,
                ImageSaveRecoveryAction.ForceOverwrite,
            });
    private static readonly IReadOnlyList<ImageSaveRecoveryAction> RetryAction =
        Array.AsReadOnly(new[] { ImageSaveRecoveryAction.Retry });

    private ImageSaveResult(
        ImageAssetPurpose? purpose,
        ImageSaveStatus status,
        ImageTemporaryFileStage temporaryFileStage,
        ImageTargetWriteOutcome targetWriteOutcome,
        ImageTemporaryFileCleanupStatus temporaryCleanupStatus,
        ImageFileConflictStatus? conflictStatus,
        IEnumerable<ImageVariantDeleteResult>? variantResults)
    {
        Purpose = purpose;
        Status = status;
        TemporaryFileStage = temporaryFileStage;
        TargetWriteOutcome = targetWriteOutcome;
        TemporaryCleanupStatus = temporaryCleanupStatus;
        ConflictStatus = conflictStatus;
        VariantResults = Array.AsReadOnly(
            variantResults?.ToArray() ?? []);
    }

    public ImageAssetPurpose? Purpose { get; }

    public ImageSaveStatus Status { get; }

    public bool IsSuccess => Status is
        ImageSaveStatus.Saved or
        ImageSaveStatus.Deleted or
        ImageSaveStatus.NoChanges;

    public bool IsPartialSuccess => Status is
        ImageSaveStatus.SavedWithCleanupFailures or
        ImageSaveStatus.DeletedWithFailures;

    public ImageTemporaryFileStage TemporaryFileStage { get; }

    public ImageTargetWriteOutcome TargetWriteOutcome { get; }

    public ImageTemporaryFileCleanupStatus TemporaryCleanupStatus { get; }

    public ImageFileConflictStatus? ConflictStatus { get; }

    public ReadOnlyCollection<ImageVariantDeleteResult> VariantResults { get; }

    public IReadOnlyList<ImageSaveRecoveryAction> RecoveryActions => Status switch
    {
        ImageSaveStatus.Conflict => ConflictActions,
        ImageSaveStatus.AccessFailed or
        ImageSaveStatus.TemporaryFileCreateFailed or
        ImageSaveStatus.TemporaryFileCopyFailed or
        ImageSaveStatus.TemporaryFileFlushFailed or
        ImageSaveStatus.TemporaryFileCloseFailed or
        ImageSaveStatus.ReplaceFailed or
        ImageSaveStatus.MoveFailed or
        ImageSaveStatus.DeleteFailed or
        ImageSaveStatus.SavedWithCleanupFailures or
        ImageSaveStatus.DeletedWithFailures => RetryAction,
        _ => ReadOnlyCollection<ImageSaveRecoveryAction>.Empty,
    };

    public static ImageSaveResult Create(
        ImageSaveStatus status,
        ImageAssetPurpose? purpose = null,
        ImageTemporaryFileStage temporaryFileStage =
            ImageTemporaryFileStage.None,
        ImageTargetWriteOutcome targetWriteOutcome =
            ImageTargetWriteOutcome.NotAttempted,
        ImageTemporaryFileCleanupStatus temporaryCleanupStatus =
            ImageTemporaryFileCleanupStatus.NotRequired,
        ImageFileConflictStatus? conflictStatus = null,
        IEnumerable<ImageVariantDeleteResult>? variantResults = null)
    {
        if (!Enum.IsDefined(status)
            || purpose is not null && !Enum.IsDefined(purpose.Value)
            || !Enum.IsDefined(temporaryFileStage)
            || !Enum.IsDefined(targetWriteOutcome)
            || !Enum.IsDefined(temporaryCleanupStatus))
        {
            throw new ArgumentOutOfRangeException(nameof(status));
        }

        if (status == ImageSaveStatus.Conflict
            && conflictStatus is not (
                ImageFileConflictStatus.TargetCreated or
                ImageFileConflictStatus.TargetDeleted or
                ImageFileConflictStatus.LengthChanged or
                ImageFileConflictStatus.LastWriteTimeChanged or
                ImageFileConflictStatus.ContentChanged))
        {
            throw new ArgumentException(
                "A conflict result requires an external conflict status.",
                nameof(conflictStatus));
        }

        if (status != ImageSaveStatus.Conflict && conflictStatus is not null)
        {
            throw new ArgumentException(
                "Only a conflict result can expose a conflict status.",
                nameof(conflictStatus));
        }

        bool targetCommitted = targetWriteOutcome is
            ImageTargetWriteOutcome.Replaced or
            ImageTargetWriteOutcome.Moved;
        bool committedStatus = status is
            ImageSaveStatus.Saved or
            ImageSaveStatus.SavedWithCleanupFailures;
        if (committedStatus
            && (purpose is null
                || temporaryFileStage != ImageTemporaryFileStage.Closed
                || !targetCommitted
                || temporaryCleanupStatus !=
                    ImageTemporaryFileCleanupStatus.NotRequired))
        {
            throw new ArgumentException(
                "A committed image result requires a purpose, a closed temporary file, and a committed target.",
                nameof(status));
        }

        if (!committedStatus && targetCommitted)
        {
            throw new ArgumentException(
                "Only a committed image result can report a committed target.",
                nameof(targetWriteOutcome));
        }

        bool commitFailed = status is
            ImageSaveStatus.ReplaceFailed or
            ImageSaveStatus.MoveFailed;
        if (commitFailed
            && (temporaryFileStage != ImageTemporaryFileStage.Closed
                || targetWriteOutcome != ImageTargetWriteOutcome.Unknown))
        {
            throw new ArgumentException(
                "A commit failure requires a closed temporary file and an unknown target outcome.",
                nameof(status));
        }

        if (!commitFailed
            && !committedStatus
            && targetWriteOutcome != ImageTargetWriteOutcome.NotAttempted)
        {
            throw new ArgumentException(
                "A result that did not attempt a commit cannot expose a target outcome.",
                nameof(targetWriteOutcome));
        }

        if (temporaryFileStage == ImageTemporaryFileStage.None
            && temporaryCleanupStatus !=
                ImageTemporaryFileCleanupStatus.NotRequired)
        {
            throw new ArgumentException(
                "Temporary cleanup cannot be reported before a temporary file is owned.",
                nameof(temporaryCleanupStatus));
        }

        return new ImageSaveResult(
            purpose,
            status,
            temporaryFileStage,
            targetWriteOutcome,
            temporaryCleanupStatus,
            conflictStatus,
            variantResults);
    }
}
