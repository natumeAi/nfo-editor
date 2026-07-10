namespace LiveNfoEditor.Core.Saving;

public enum NfoSavePlanExclusionReason
{
    NoChanges,
    InvalidCandidate,
    SnapshotUnavailable,
    InvalidPath,
    DuplicateTarget,
}
