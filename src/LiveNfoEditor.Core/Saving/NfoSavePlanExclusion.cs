namespace LiveNfoEditor.Core.Saving;

public sealed record NfoSavePlanExclusion(
    NfoSaveItemKey ItemKey,
    NfoSavePlanExclusionReason Reason);
