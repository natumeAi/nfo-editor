namespace LiveNfoEditor.Core.Saving;

public interface IConcertSaveOrchestrator
{
    Task<ConcertSaveBatchResult> SaveAsync(
        ConcertSavePlan plan,
        CancellationToken cancellationToken);

    /// <param name="previousResult">
    /// The latest result for <paramref name="originalPlan"/>.
    /// </param>
    Task<ConcertSaveBatchResult> RetryAsync(
        ConcertSavePlan originalPlan,
        ConcertSaveBatchResult previousResult,
        ConcertSaveRetryRequest retryRequest,
        CancellationToken cancellationToken);
}
