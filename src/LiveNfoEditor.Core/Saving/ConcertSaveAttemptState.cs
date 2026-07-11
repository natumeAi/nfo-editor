namespace LiveNfoEditor.Core.Saving;

internal sealed class ConcertSaveAttemptState
{
    public SemaphoreSlim Gate { get; } = new(1, 1);

    public ConcertSaveBatchResult? LatestResult { get; set; }
}
