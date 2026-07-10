namespace LiveNfoEditor.Core.Saving;

public enum NfoSaveBatchStatus
{
    NothingToSave,
    Succeeded,
    PartiallySucceeded,
    Failed,
    Conflict,
    Canceled,
}
