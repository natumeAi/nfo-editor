using System.Text;
using System.Xml;
using LiveNfoEditor.Core.Nfo;
using LiveNfoEditor.Core.Saving;
using LiveNfoEditor.Infrastructure.Nfo;

namespace LiveNfoEditor.Infrastructure.Tests;

[Trait(TestTraits.TestType, TestTraits.Unit)]
public sealed class NfoSaveOrchestratorTests
{
    private const string ConcertRootPath = @"X:\Artificial Concert";
    private const string ShowPath = ConcertRootPath + @"\tvshow.nfo";
    private static readonly NfoFileSnapshot ExistingSnapshot =
        NfoFileSnapshot.CreateExisting(
            length: 64,
            DateTimeOffset.UnixEpoch,
            new string('A', 64));

    [Fact]
    public async Task SaveAsyncWritesShowAndEpisodesOnceInStableOrder()
    {
        var fileService = new RecordingNfoFileSaveService();
        fileService.EnqueueResult(CreateSavedResult());
        fileService.EnqueueResult(CreateSavedResult());
        fileService.EnqueueResult(CreateSavedResult());
        NfoSavePlan plan = CreatePlan(episodeCount: 2);
        var orchestrator = CreateOrchestrator(fileService);
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;

        NfoSaveBatchResult result = await orchestrator.SaveAsync(
            plan,
            cancellationToken);

        Assert.Equal(NfoSaveBatchStatus.Succeeded, result.Status);
        Assert.True(result.IsAllSuccessful);
        Assert.Equal(1, result.AttemptNumber);
        Assert.Equal(plan.PlanId, result.PlanId);
        Assert.Equal(
            [ShowPath, EpisodePath(0), EpisodePath(1)],
            fileService.Calls.Select(static call => call.Request.TargetFilePath));
        Assert.Equal(
            [NfoDocumentKind.Show, NfoDocumentKind.Episode, NfoDocumentKind.Episode],
            fileService.Calls.Select(static call => call.Request.DocumentKind));
        Assert.Equal(
            [
                new NfoSaveItemKey(NfoDocumentKind.Show, 0),
                new NfoSaveItemKey(NfoDocumentKind.Episode, 0),
                new NfoSaveItemKey(NfoDocumentKind.Episode, 1),
            ],
            result.Items.Select(static item => item.ItemKey));
        Assert.All(
            result.Items,
            static item => Assert.Equal(
                NfoSaveItemExecutionStatus.Succeeded,
                item.Status));
        Assert.All(
            fileService.Calls,
            call => Assert.Equal(cancellationToken, call.CancellationToken));
    }

    [Fact]
    public async Task SaveAsyncStopsAfterSecondItemFailureAndReportsPartial()
    {
        var fileService = new RecordingNfoFileSaveService();
        NfoSaveResult saved = CreateSavedResult();
        NfoSaveResult failed = NfoSaveResult.Create(NfoSaveStatus.AccessFailed);
        fileService.EnqueueResult(saved);
        fileService.EnqueueResult(failed);
        NfoSavePlan plan = CreatePlan(episodeCount: 2);

        NfoSaveBatchResult result = await CreateOrchestrator(fileService).SaveAsync(
            plan,
            TestContext.Current.CancellationToken);

        Assert.Equal(NfoSaveBatchStatus.PartiallySucceeded, result.Status);
        Assert.False(result.IsAllSuccessful);
        Assert.Equal(
            [ShowPath, EpisodePath(0)],
            fileService.Calls.Select(static call => call.Request.TargetFilePath));
        Assert.Collection(
            result.Items,
            item =>
            {
                Assert.Equal(NfoSaveItemExecutionStatus.Succeeded, item.Status);
                Assert.Same(saved, item.FileResult);
                Assert.Empty(item.Problems);
            },
            item =>
            {
                Assert.Equal(NfoSaveItemExecutionStatus.Failed, item.Status);
                Assert.Same(failed, item.FileResult);
                Assert.Equal(
                    NfoSaveProblemCode.AccessFailed,
                    Assert.Single(item.Problems).Code);
            },
            item =>
            {
                Assert.Equal(NfoSaveItemExecutionStatus.NotAttempted, item.Status);
                Assert.Null(item.FileResult);
                Assert.Equal(
                    NfoSaveProblemCode.NotAttempted,
                    Assert.Single(item.Problems).Code);
                Assert.Equal(
                    [NfoSaveRecoveryAction.Retry],
                    item.Problems[0].RecoveryActions);
            });
    }

    [Theory]
    [InlineData(
        NfoSaveStatus.Conflict,
        NfoSaveProblemCode.ExternalContentChanged)]
    [InlineData(NfoSaveStatus.Canceled, NfoSaveProblemCode.Canceled)]
    public async Task SaveAsyncPropagatesConflictAndCancellationWithoutLosingSuccess(
        NfoSaveStatus failureStatus,
        NfoSaveProblemCode expectedProblemCode)
    {
        var fileService = new RecordingNfoFileSaveService();
        NfoSaveResult failure = CreateFailureResult(failureStatus);
        fileService.EnqueueResult(CreateSavedResult());
        fileService.EnqueueResult(failure);
        NfoSavePlan plan = CreatePlan(episodeCount: 2);

        NfoSaveBatchResult result = await CreateOrchestrator(fileService).SaveAsync(
            plan,
            TestContext.Current.CancellationToken);

        Assert.Equal(NfoSaveBatchStatus.PartiallySucceeded, result.Status);
        Assert.Equal(NfoSaveItemExecutionStatus.Succeeded, result.Items[0].Status);
        Assert.Equal(NfoSaveItemExecutionStatus.Failed, result.Items[1].Status);
        Assert.Same(failure, result.Items[1].FileResult);
        Assert.Equal(failureStatus, result.Items[1].FileResult!.Status);
        Assert.Equal(
            expectedProblemCode,
            Assert.Single(result.Items[1].Problems).Code);
        Assert.Equal(
            NfoSaveItemExecutionStatus.NotAttempted,
            result.Items[2].Status);
        Assert.Equal(2, fileService.Calls.Count);
    }

    [Fact]
    public async Task RetryAsyncWritesOnlySelectedFailuresAndPassesForceOverride()
    {
        var fileService = new RecordingNfoFileSaveService();
        fileService.EnqueueResult(CreateSavedResult());
        fileService.EnqueueResult(NfoSaveResult.Create(NfoSaveStatus.AccessFailed));
        NfoSavePlan plan = CreatePlan(episodeCount: 2);
        var orchestrator = CreateOrchestrator(fileService);
        NfoSaveBatchResult firstAttempt = await orchestrator.SaveAsync(
            plan,
            TestContext.Current.CancellationToken);
        NfoSaveItemKey failedKey = firstAttempt.Items[1].ItemKey;
        NfoSaveItemKey notAttemptedKey = firstAttempt.Items[2].ItemKey;
        fileService.EnqueueResult(CreateSavedResult());
        fileService.EnqueueResult(CreateSavedResult());
        var retryRequest = new NfoSaveRetryRequest(
            [failedKey, notAttemptedKey],
            new Dictionary<NfoSaveItemKey, NfoSaveConflictResolution>
            {
                [failedKey] = NfoSaveConflictResolution.ForceOverwrite,
            });

        NfoSaveBatchResult retried = await orchestrator.RetryAsync(
            plan,
            firstAttempt,
            retryRequest,
            TestContext.Current.CancellationToken);

        Assert.Equal(NfoSaveBatchStatus.Succeeded, retried.Status);
        Assert.Equal(2, retried.AttemptNumber);
        Assert.Same(firstAttempt.Items[0], retried.Items[0]);
        Assert.All(
            retried.Items,
            static item => Assert.Equal(
                NfoSaveItemExecutionStatus.Succeeded,
                item.Status));
        Assert.Equal(
            [ShowPath, EpisodePath(0), EpisodePath(0), EpisodePath(1)],
            fileService.Calls.Select(static call => call.Request.TargetFilePath));
        Assert.Equal(
            NfoSaveConflictResolution.CheckForConflict,
            fileService.Calls[0].Request.ConflictResolution);
        Assert.Equal(
            NfoSaveConflictResolution.CheckForConflict,
            fileService.Calls[1].Request.ConflictResolution);
        Assert.Equal(
            NfoSaveConflictResolution.ForceOverwrite,
            fileService.Calls[2].Request.ConflictResolution);
        Assert.Equal(
            NfoSaveConflictResolution.CheckForConflict,
            fileService.Calls[3].Request.ConflictResolution);
        Assert.Equal(
            1,
            fileService.Calls.Count(
                static call => call.Request.TargetFilePath == ShowPath));
    }

    [Theory]
    [InlineData(
        BoundaryFailureKind.Io,
        NfoSaveProblemCode.AccessFailed,
        NfoSaveBatchStatus.Failed)]
    [InlineData(
        BoundaryFailureKind.Unauthorized,
        NfoSaveProblemCode.AccessFailed,
        NfoSaveBatchStatus.Failed)]
    [InlineData(
        BoundaryFailureKind.Xml,
        NfoSaveProblemCode.MalformedXml,
        NfoSaveBatchStatus.Failed)]
    [InlineData(
        BoundaryFailureKind.Canceled,
        NfoSaveProblemCode.Canceled,
        NfoSaveBatchStatus.Canceled)]
    public async Task SaveAsyncMapsKnownBoundaryExceptionsWithoutDiagnostics(
        BoundaryFailureKind failureKind,
        NfoSaveProblemCode expectedCode,
        NfoSaveBatchStatus expectedBatchStatus)
    {
        const string sensitivePath = @"\\private-server\secret-share\concert.nfo";
        const string sensitiveBody = "<tvshow><plot>private body</plot></tvshow>";
        const string sensitiveCredential = "credential=private-token";
        string diagnostic =
            $"{sensitivePath}: {sensitiveBody}; {sensitiveCredential}";
        var fileService = new RecordingNfoFileSaveService();
        fileService.EnqueueException(CreateBoundaryException(failureKind, diagnostic));

        NfoSaveBatchResult result = await CreateOrchestrator(fileService).SaveAsync(
            CreatePlan(episodeCount: 0),
            TestContext.Current.CancellationToken);

        Assert.Equal(expectedBatchStatus, result.Status);
        NfoSaveItemResult item = Assert.Single(result.Items);
        Assert.Equal(NfoSaveItemExecutionStatus.Failed, item.Status);
        Assert.Equal(expectedCode, Assert.Single(item.Problems).Code);
        if (failureKind == BoundaryFailureKind.Canceled)
        {
            Assert.Equal(NfoSaveStatus.Canceled, item.FileResult!.Status);
        }
        else
        {
            Assert.Null(item.FileResult);
        }

        AssertNoDiagnosticSurface(result, sensitivePath, sensitiveBody, sensitiveCredential);
    }

    [Fact]
    public async Task CleanupFailureAddsAProblemWithoutHidingPrimaryFailure()
    {
        var fileService = new RecordingNfoFileSaveService();
        NfoSaveResult fileResult = NfoSaveResult.Create(
            NfoSaveStatus.TemporaryFileWriteFailed,
            NfoTargetState.Existing,
            NfoTemporaryFileStage.Created,
            cleanupStatus: NfoTemporaryFileCleanupStatus.Failed);
        fileService.EnqueueResult(fileResult);

        NfoSaveBatchResult result = await CreateOrchestrator(fileService).SaveAsync(
            CreatePlan(episodeCount: 0),
            TestContext.Current.CancellationToken);

        NfoSaveItemResult item = Assert.Single(result.Items);
        Assert.Same(fileResult, item.FileResult);
        Assert.Equal(
            [
                NfoSaveProblemCode.TemporaryFileWriteFailed,
                NfoSaveProblemCode.TemporaryFileCleanupFailed,
            ],
            item.Problems.Select(static problem => problem.Code));
        Assert.Equal(
            item.Problems.Select(static problem => problem.Code),
            result.Problems.Select(static problem => problem.Code));
    }

    [Fact]
    public async Task SaveAsyncDoesNotSwallowProgrammerArgumentException()
    {
        var fileService = new RecordingNfoFileSaveService();
        var programmerError = new ArgumentException(
            "The test double detected an invalid request contract.");
        fileService.EnqueueException(programmerError);

        ArgumentException thrown = await Assert.ThrowsAsync<ArgumentException>(
            () => CreateOrchestrator(fileService).SaveAsync(
                CreatePlan(episodeCount: 0),
                TestContext.Current.CancellationToken));

        Assert.Same(programmerError, thrown);
        Assert.Single(fileService.Calls);
    }

    private static NfoSaveOrchestrator CreateOrchestrator(
        INfoFileSaveService fileSaveService)
    {
        return new NfoSaveOrchestrator(fileSaveService, new NfoSaveProblemMapper());
    }

    private static NfoSavePlan CreatePlan(int episodeCount)
    {
        NfoSaveTargetCandidate show = CreateTarget(
            ShowPath,
            "<tvshow><title>Artificial Concert</title></tvshow>");
        NfoSaveTargetCandidate[] episodes = Enumerable.Range(0, episodeCount)
            .Select(index => CreateTarget(
                EpisodePath(index),
                $"<episodedetails><title>Episode {index + 1}</title>" +
                    $"<season>1</season><episode>{index + 1}</episode>" +
                    "</episodedetails>"))
            .ToArray();
        var service = new NfoSavePlanService(
            new AlwaysValidRequestValidator(),
            new NfoSaveProblemMapper());
        return service.CreatePlan(ConcertRootPath, show, episodes, []);
    }

    private static NfoSaveTargetCandidate CreateTarget(string path, string xml)
    {
        var format = new NfoDocumentFormat(
            NfoTextEncoding.Utf8,
            HasByteOrderMark: false,
            NfoNewLineStyle.None);
        NfoDocumentChangeResult candidate = NfoDocumentChangeResult.CreateSuccess(
            NfoDocumentChangeStatus.Updated,
            Encoding.UTF8.GetBytes(xml),
            format,
            sourceSnapshot: ExistingSnapshot);
        return new NfoSaveTargetCandidate(path, candidate, ExistingSnapshot);
    }

    private static string EpisodePath(int index)
    {
        return $@"{ConcertRootPath}\episode-{index + 1:D2}.nfo";
    }

    private static NfoSaveResult CreateSavedResult()
    {
        return NfoSaveResult.Create(
            NfoSaveStatus.Saved,
            NfoTargetState.Existing,
            NfoTemporaryFileStage.Closed,
            NfoTargetWriteOutcome.Replaced);
    }

    private static NfoSaveResult CreateFailureResult(NfoSaveStatus status)
    {
        return status switch
        {
            NfoSaveStatus.Conflict => NfoSaveResult.Create(
                status,
                NfoTargetState.Existing,
                conflictStatus: NfoFileConflictStatus.ContentChanged),
            NfoSaveStatus.Canceled => NfoSaveResult.Create(status),
            _ => throw new ArgumentOutOfRangeException(nameof(status)),
        };
    }

    private static Exception CreateBoundaryException(
        BoundaryFailureKind kind,
        string message)
    {
        return kind switch
        {
            BoundaryFailureKind.Io => new IOException(message),
            BoundaryFailureKind.Unauthorized => new UnauthorizedAccessException(message),
            BoundaryFailureKind.Xml => new XmlException(message),
            BoundaryFailureKind.Canceled => new OperationCanceledException(message),
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };
    }

    private static void AssertNoDiagnosticSurface(
        NfoSaveBatchResult result,
        params string[] sensitiveValues)
    {
        object[] publicResults =
        [
            result,
            .. result.Items,
            .. result.Problems,
        ];
        foreach (object publicResult in publicResults)
        {
            Assert.DoesNotContain(
                publicResult.GetType().GetProperties(),
                static property => property.PropertyType == typeof(string)
                    || typeof(Exception).IsAssignableFrom(property.PropertyType));
            foreach (string sensitiveValue in sensitiveValues)
            {
                Assert.DoesNotContain(
                    sensitiveValue,
                    publicResult.ToString() ?? string.Empty,
                    StringComparison.Ordinal);
            }
        }
    }

    public enum BoundaryFailureKind
    {
        Io,
        Unauthorized,
        Xml,
        Canceled,
    }

    private sealed class AlwaysValidRequestValidator : INfoSaveRequestValidator
    {
        public NfoSavePreflightResult Validate(NfoSaveRequest request)
        {
            ArgumentNullException.ThrowIfNull(request);
            return new NfoSavePreflightResult(NfoSavePreflightStatus.Valid);
        }
    }

    private sealed class RecordingNfoFileSaveService : INfoFileSaveService
    {
        private readonly Queue<Func<Task<NfoSaveResult>>> outcomes = [];

        public List<SaveCall> Calls { get; } = [];

        public void EnqueueResult(NfoSaveResult result)
        {
            ArgumentNullException.ThrowIfNull(result);
            outcomes.Enqueue(() => Task.FromResult(result));
        }

        public void EnqueueException(Exception exception)
        {
            ArgumentNullException.ThrowIfNull(exception);
            outcomes.Enqueue(() => Task.FromException<NfoSaveResult>(exception));
        }

        public Task<NfoSaveResult> SaveAsync(
            NfoSaveRequest request,
            CancellationToken cancellationToken)
        {
            Calls.Add(new SaveCall(request, cancellationToken));
            if (outcomes.Count == 0)
            {
                throw new InvalidOperationException(
                    "The orchestrator made an unexpected save call.");
            }

            return outcomes.Dequeue()();
        }
    }

    private sealed record SaveCall(
        NfoSaveRequest Request,
        CancellationToken CancellationToken);
}
