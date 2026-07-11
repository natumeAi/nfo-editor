namespace LiveNfoEditor.Core.Saving;

public interface INfoSaveOrchestrator
{
    Task<NfoSaveBatchResult> SaveAsync(
        NfoSavePlan plan,
        CancellationToken cancellationToken);

    /// <param name="previousResult">
    /// The latest result for <paramref name="originalPlan"/>.
    /// </param>
    Task<NfoSaveBatchResult> RetryAsync(
        NfoSavePlan originalPlan,
        NfoSaveBatchResult previousResult,
        NfoSaveRetryRequest retryRequest,
        CancellationToken cancellationToken);
}
