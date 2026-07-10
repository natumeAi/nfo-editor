namespace LiveNfoEditor.Core.Nfo;

public sealed record NfoFileConflictResult
{
    public NfoFileConflictResult(
        NfoFileConflictStatus status,
        NfoTargetState targetState,
        NfoFileSnapshot? actualSnapshot = null)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status));
        }

        if (!Enum.IsDefined(targetState))
        {
            throw new ArgumentOutOfRangeException(nameof(targetState));
        }

        Status = status;
        TargetState = targetState;
        ActualSnapshot = actualSnapshot;

        bool isValid = status switch
        {
            NfoFileConflictStatus.Unchanged =>
                targetState == NfoTargetState.Missing
                    && actualSnapshot == NfoFileSnapshot.Missing
                || targetState == NfoTargetState.Existing
                    && actualSnapshot?.Exists == true,
            NfoFileConflictStatus.TargetCreated =>
                targetState == NfoTargetState.Existing,
            NfoFileConflictStatus.TargetDeleted =>
                targetState == NfoTargetState.Missing
                    && actualSnapshot == NfoFileSnapshot.Missing,
            NfoFileConflictStatus.LengthChanged or
            NfoFileConflictStatus.LastWriteTimeChanged or
            NfoFileConflictStatus.ContentChanged =>
                targetState == NfoTargetState.Existing
                    && actualSnapshot?.Exists == true,
            NfoFileConflictStatus.AccessFailed or
            NfoFileConflictStatus.Canceled =>
                targetState == NfoTargetState.Unknown
                    && actualSnapshot is null,
            _ => false,
        };
        if (!isValid)
        {
            throw new ArgumentException(
                "The conflict status, target state, and snapshot are inconsistent.",
                nameof(status));
        }
    }

    public NfoFileConflictStatus Status { get; }

    public NfoTargetState TargetState { get; }

    public NfoFileSnapshot? ActualSnapshot { get; }

    public bool HasConflict => Status is
        NfoFileConflictStatus.TargetCreated or
        NfoFileConflictStatus.TargetDeleted or
        NfoFileConflictStatus.LengthChanged or
        NfoFileConflictStatus.LastWriteTimeChanged or
        NfoFileConflictStatus.ContentChanged;
}
