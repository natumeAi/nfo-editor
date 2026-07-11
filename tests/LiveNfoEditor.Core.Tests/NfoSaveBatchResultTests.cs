using LiveNfoEditor.Core.Nfo;
using LiveNfoEditor.Core.Saving;

namespace LiveNfoEditor.Core.Tests;

public sealed class NfoSaveBatchResultTests
{
    [Fact]
    public void EmptyBatchWithoutProblemsReportsNothingToSave()
    {
        NfoSaveBatchResult result = NfoSaveBatchResult.Create(
            Guid.NewGuid(),
            attemptNumber: 1,
            []);

        Assert.Equal(NfoSaveBatchStatus.NothingToSave, result.Status);
        Assert.False(result.IsAllSuccessful);
        Assert.Empty(result.Items);
        Assert.Empty(result.Problems);
    }

    [Fact]
    public void AllSuccessfulItemsReportSucceeded()
    {
        NfoSaveBatchResult result = NfoSaveBatchResult.Create(
            Guid.NewGuid(),
            attemptNumber: 1,
            [
                Succeeded(ShowKey),
                Succeeded(EpisodeKey(0)),
                Succeeded(EpisodeKey(1)),
            ]);

        Assert.Equal(NfoSaveBatchStatus.Succeeded, result.Status);
        Assert.True(result.IsAllSuccessful);
        Assert.Empty(result.Problems);
    }

    [Fact]
    public void AllSuccessfulItemsRejectContradictoryAdditionalProblems()
    {
        var problem = new NfoSaveProblem(
            NfoSaveProblemCode.DomainValidationFailed,
            NfoSaveProblemScope.Batch);

        Assert.Throws<ArgumentException>(
            () => NfoSaveBatchResult.Create(
                Guid.NewGuid(),
                attemptNumber: 1,
                [Succeeded(ShowKey)],
                [problem]));
    }

    [Theory]
    [InlineData(NfoSaveStatus.AccessFailed)]
    [InlineData(NfoSaveStatus.Conflict)]
    [InlineData(NfoSaveStatus.Canceled)]
    public void AnyPriorSuccessMakesIncompleteBatchPartial(
        NfoSaveStatus failedStatus)
    {
        NfoSaveBatchResult result = NfoSaveBatchResult.Create(
            Guid.NewGuid(),
            attemptNumber: 1,
            [
                Succeeded(ShowKey),
                Failed(EpisodeKey(0), failedStatus),
                NotAttempted(EpisodeKey(1)),
            ]);

        Assert.Equal(NfoSaveBatchStatus.PartiallySucceeded, result.Status);
        Assert.False(result.IsAllSuccessful);
    }

    [Theory]
    [InlineData(NfoSaveStatus.Conflict, NfoSaveBatchStatus.Conflict)]
    [InlineData(NfoSaveStatus.Canceled, NfoSaveBatchStatus.Canceled)]
    public void IncompleteBatchWithoutPriorSuccessReportsTheFailureStatus(
        NfoSaveStatus fileStatus,
        NfoSaveBatchStatus expectedBatchStatus)
    {
        NfoSaveBatchResult result = NfoSaveBatchResult.Create(
            Guid.NewGuid(),
            attemptNumber: 1,
            [
                Failed(ShowKey, fileStatus),
                NotAttempted(EpisodeKey(0)),
            ]);

        Assert.Equal(expectedBatchStatus, result.Status);
    }

    [Fact]
    public void PlanningProblemsWithNoItemsReportFailed()
    {
        var problem = new NfoSaveProblem(
            NfoSaveProblemCode.DomainValidationFailed,
            NfoSaveProblemScope.Batch);

        NfoSaveBatchResult result = NfoSaveBatchResult.Create(
            Guid.NewGuid(),
            attemptNumber: 1,
            [],
            [problem]);

        Assert.Equal(NfoSaveBatchStatus.Failed, result.Status);
        Assert.Same(problem, Assert.Single(result.Problems));
    }

    [Fact]
    public void BatchResultPublicSurfaceDoesNotExposePlanPathsOrCandidateContent()
    {
        Type[] forbiddenTypes =
        [
            typeof(NfoSavePlan),
            typeof(NfoSavePlanItem),
            typeof(NfoSaveRequest),
            typeof(NfoDocumentChangeResult),
            typeof(ReadOnlyMemory<byte>),
            typeof(byte[]),
            typeof(string),
        ];

        Assert.DoesNotContain(
            typeof(NfoSaveBatchResult).GetProperties(),
            property => forbiddenTypes.Contains(property.PropertyType));
        Assert.DoesNotContain(
            typeof(NfoSaveItemResult).GetProperties(),
            property => forbiddenTypes.Contains(property.PropertyType));
        Assert.DoesNotContain(
            typeof(NfoSaveProblem).GetProperties(),
            property => forbiddenTypes.Contains(property.PropertyType));
    }

    [Fact]
    public void RetryRequestSnapshotsSelectionAndOverrides()
    {
        var selected = new List<NfoSaveItemKey> { EpisodeKey(0), EpisodeKey(1) };
        var overrides = new Dictionary<NfoSaveItemKey, NfoSaveConflictResolution>
        {
            [EpisodeKey(0)] = NfoSaveConflictResolution.ForceOverwrite,
        };
        var request = new NfoSaveRetryRequest(selected, overrides);

        selected.Clear();
        overrides.Clear();

        Assert.Equal([EpisodeKey(0), EpisodeKey(1)], request.ItemKeys);
        Assert.Equal(
            NfoSaveConflictResolution.ForceOverwrite,
            request.ConflictResolutionOverrides[EpisodeKey(0)]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RetryRequestRejectsInvalidSelectionOrOverrides(
        bool emptySelection)
    {
        Action create = emptySelection
            ? () => _ = new NfoSaveRetryRequest([])
            : () => _ = new NfoSaveRetryRequest(
                [EpisodeKey(0)],
                new Dictionary<NfoSaveItemKey, NfoSaveConflictResolution>
                {
                    [EpisodeKey(1)] = NfoSaveConflictResolution.ForceOverwrite,
                });

        Assert.Throws<ArgumentException>(create);
    }

    private static NfoSaveItemKey ShowKey { get; } = new(
        NfoDocumentKind.Show,
        index: 0);

    private static NfoSaveItemKey EpisodeKey(int index)
    {
        return new NfoSaveItemKey(NfoDocumentKind.Episode, index);
    }

    private static NfoSaveItemResult Succeeded(NfoSaveItemKey key)
    {
        return NfoSaveItemResult.CreateSucceeded(key, CreateSavedResult());
    }

    private static NfoSaveItemResult Failed(
        NfoSaveItemKey key,
        NfoSaveStatus status)
    {
        NfoSaveResult fileResult = status switch
        {
            NfoSaveStatus.Conflict => NfoSaveResult.Create(
                status,
                NfoTargetState.Existing,
                conflictStatus: NfoFileConflictStatus.ContentChanged),
            _ => NfoSaveResult.Create(status),
        };
        var problem = new NfoSaveProblem(
            status == NfoSaveStatus.Canceled
                ? NfoSaveProblemCode.Canceled
                : status == NfoSaveStatus.Conflict
                    ? NfoSaveProblemCode.ExternalContentChanged
                    : NfoSaveProblemCode.AccessFailed,
            NfoSaveProblemScope.Item,
            key);
        return NfoSaveItemResult.CreateFailed(key, fileResult, [problem]);
    }

    private static NfoSaveItemResult NotAttempted(NfoSaveItemKey key)
    {
        return NfoSaveItemResult.CreateNotAttempted(
            key,
            new NfoSaveProblem(
                NfoSaveProblemCode.NotAttempted,
                NfoSaveProblemScope.Item,
                key));
    }

    private static NfoSaveResult CreateSavedResult()
    {
        return NfoSaveResult.Create(
            NfoSaveStatus.Saved,
            NfoTargetState.Existing,
            NfoTemporaryFileStage.Closed,
            NfoTargetWriteOutcome.Replaced);
    }
}
