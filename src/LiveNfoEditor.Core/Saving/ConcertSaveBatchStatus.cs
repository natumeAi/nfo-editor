namespace LiveNfoEditor.Core.Saving;

public enum ConcertSaveBatchStatus
{
    NothingToSave,
    Succeeded,
    PartiallySucceeded,
    Failed,
    Conflict,
    Canceled,
}
