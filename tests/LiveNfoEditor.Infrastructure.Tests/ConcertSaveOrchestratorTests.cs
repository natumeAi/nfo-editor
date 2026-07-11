using System.Text;
using LiveNfoEditor.Core.Images;
using LiveNfoEditor.Core.Models;
using LiveNfoEditor.Core.Nfo;
using LiveNfoEditor.Core.Saving;
using LiveNfoEditor.Infrastructure.Nfo;

namespace LiveNfoEditor.Infrastructure.Tests;

[Trait(TestTraits.TestType, TestTraits.Unit)]
public sealed class ConcertSaveOrchestratorTests
{
    private const string ConcertRootPath = @"X:\Artificial Concert";
    private static readonly NfoFileSnapshot NfoSnapshot =
        NfoFileSnapshot.CreateExisting(
            length: 3,
            DateTimeOffset.UnixEpoch,
            new string('A', 64));

    [Fact]
    public async Task SaveAsyncUsesNfoThenPosterThenFanartStableOrder()
    {
        List<string> calls = [];
        var nfoFileService = new RecordingNfoFileSaveService(calls);
        nfoFileService.Enqueue(CreateSavedNfoResult());
        nfoFileService.Enqueue(CreateSavedNfoResult());
        var imageFileService = new RecordingImageFileSaveService(calls);
        imageFileService.Enqueue(ImageSaveResult.Create(
            ImageSaveStatus.Deleted,
            ImageAssetPurpose.Poster));
        imageFileService.Enqueue(ImageSaveResult.Create(
            ImageSaveStatus.Deleted,
            ImageAssetPurpose.Fanart));
        ConcertSavePlan plan = await CreatePlanAsync(
            episodeCount: 1,
            includePoster: true,
            includeFanart: true);

        ConcertSaveBatchResult result = await CreateOrchestrator(
            nfoFileService,
            imageFileService).SaveAsync(
                plan,
                TestContext.Current.CancellationToken);

        Assert.Equal(ConcertSaveBatchStatus.Succeeded, result.Status);
        Assert.Equal(
            ["nfo:Show:0", "nfo:Episode:0", "image:Poster", "image:Fanart"],
            calls);
        Assert.Equal(
            [
                new ConcertSaveItemKey(ConcertSaveItemKind.ShowNfo),
                new ConcertSaveItemKey(ConcertSaveItemKind.EpisodeNfo, 0),
                new ConcertSaveItemKey(ConcertSaveItemKind.Poster),
                new ConcertSaveItemKey(ConcertSaveItemKind.Fanart),
            ],
            result.Items.Select(static item => item.ItemKey));
        Assert.All(
            result.Items,
            static item => Assert.Equal(
                ConcertSaveItemExecutionStatus.Succeeded,
                item.Status));
    }

    [Fact]
    public async Task NfoFailureStopsRemainingNfoAndAllImages()
    {
        List<string> calls = [];
        var nfoFileService = new RecordingNfoFileSaveService(calls);
        nfoFileService.Enqueue(CreateSavedNfoResult());
        nfoFileService.Enqueue(NfoSaveResult.Create(NfoSaveStatus.AccessFailed));
        var imageFileService = new RecordingImageFileSaveService(calls);
        ConcertSavePlan plan = await CreatePlanAsync(
            episodeCount: 2,
            includePoster: true,
            includeFanart: true);

        ConcertSaveBatchResult result = await CreateOrchestrator(
            nfoFileService,
            imageFileService).SaveAsync(
                plan,
                TestContext.Current.CancellationToken);

        Assert.Equal(ConcertSaveBatchStatus.PartiallySucceeded, result.Status);
        Assert.Equal(["nfo:Show:0", "nfo:Episode:0"], calls);
        Assert.Equal(
            [
                ConcertSaveItemExecutionStatus.Succeeded,
                ConcertSaveItemExecutionStatus.Failed,
                ConcertSaveItemExecutionStatus.NotAttempted,
                ConcertSaveItemExecutionStatus.NotAttempted,
                ConcertSaveItemExecutionStatus.NotAttempted,
            ],
            result.Items.Select(static item => item.Status));
        Assert.Empty(imageFileService.Calls);
    }

    [Theory]
    [InlineData(ImageSaveStatus.AccessFailed, ConcertSaveItemExecutionStatus.Failed)]
    [InlineData(ImageSaveStatus.Canceled, ConcertSaveItemExecutionStatus.Canceled)]
    public async Task PosterFailureStopsFanartAndKeepsNfoSuccess(
        ImageSaveStatus imageStatus,
        ConcertSaveItemExecutionStatus expectedItemStatus)
    {
        var nfoFileService = new RecordingNfoFileSaveService([]);
        nfoFileService.Enqueue(CreateSavedNfoResult());
        var imageFileService = new RecordingImageFileSaveService([]);
        imageFileService.Enqueue(ImageSaveResult.Create(
            imageStatus,
            ImageAssetPurpose.Poster));
        ConcertSavePlan plan = await CreatePlanAsync(
            episodeCount: 0,
            includePoster: true,
            includeFanart: true);
        ConcertSaveOrchestrator orchestrator = CreateOrchestrator(
            nfoFileService,
            imageFileService);

        ConcertSaveBatchResult result = await orchestrator.SaveAsync(
            plan,
            TestContext.Current.CancellationToken);

        Assert.Equal(ConcertSaveBatchStatus.PartiallySucceeded, result.Status);
        Assert.Equal(expectedItemStatus, result.Items[1].Status);
        Assert.Equal(
            ConcertSaveItemExecutionStatus.NotAttempted,
            result.Items[2].Status);
        Assert.Single(imageFileService.Calls);
    }

    [Fact]
    public async Task ImagePartialSuccessStopsFanartAndIsNeverReportedAsSuccess()
    {
        var nfoFileService = new RecordingNfoFileSaveService([]);
        nfoFileService.Enqueue(CreateSavedNfoResult());
        var imageFileService = new RecordingImageFileSaveService([]);
        imageFileService.Enqueue(ImageSaveResult.Create(
            ImageSaveStatus.SavedWithCleanupFailures,
            ImageAssetPurpose.Poster,
            ImageTemporaryFileStage.Closed,
            ImageTargetWriteOutcome.Moved,
            variantResults:
            [
                new ImageVariantDeleteResult(
                    "poster.png",
                    ImageVariantDeleteStatus.Failed),
            ]));
        ConcertSavePlan plan = await CreatePlanAsync(
            episodeCount: 0,
            includePoster: true,
            includeFanart: true);
        ConcertSaveOrchestrator orchestrator = CreateOrchestrator(
            nfoFileService,
            imageFileService);

        ConcertSaveBatchResult result = await orchestrator.SaveAsync(
            plan,
            TestContext.Current.CancellationToken);

        Assert.Equal(ConcertSaveBatchStatus.PartiallySucceeded, result.Status);
        Assert.Equal(
            ConcertSaveItemExecutionStatus.PartiallySucceeded,
            result.Items[1].Status);
        Assert.Equal(
            ConcertSaveProblemCode.ImageVariantCleanupFailed,
            Assert.Single(result.Items[1].Problems).Code);
        Assert.Equal(
            [ConcertSaveRecoveryAction.Reload],
            result.Items[1].Problems[0].RecoveryActions);
        Assert.Equal(
            ConcertSaveItemExecutionStatus.NotAttempted,
            result.Items[2].Status);
        Assert.False(result.IsAllSuccessful);

        int imageCallCount = imageFileService.Calls.Count;
        await Assert.ThrowsAsync<ArgumentException>(() => orchestrator.RetryAsync(
            plan,
            result,
            new ConcertSaveRetryRequest(
                [new ConcertSaveItemKey(ConcertSaveItemKind.Poster)]),
            TestContext.Current.CancellationToken));
        Assert.Equal(imageCallCount, imageFileService.Calls.Count);
    }

    [Theory]
    [InlineData(ImageSaveStatus.Conflict, ConcertSaveBatchStatus.Conflict)]
    [InlineData(ImageSaveStatus.Canceled, ConcertSaveBatchStatus.Canceled)]
    public async Task ImageFailureWithoutPriorWritesUsesSpecificBatchStatus(
        ImageSaveStatus imageStatus,
        ConcertSaveBatchStatus expectedStatus)
    {
        var nfoFileService = new RecordingNfoFileSaveService([]);
        var imageFileService = new RecordingImageFileSaveService([]);
        imageFileService.Enqueue(imageStatus == ImageSaveStatus.Conflict
            ? ImageSaveResult.Create(
                imageStatus,
                ImageAssetPurpose.Poster,
                conflictStatus: ImageFileConflictStatus.ContentChanged)
            : ImageSaveResult.Create(imageStatus, ImageAssetPurpose.Poster));
        ConcertSavePlan plan = await CreatePlanAsync(
            episodeCount: 0,
            includePoster: true,
            includeFanart: false,
            showStatus: NfoDocumentChangeStatus.Unchanged);

        ConcertSaveBatchResult result = await CreateOrchestrator(
            nfoFileService,
            imageFileService).SaveAsync(
                plan,
                TestContext.Current.CancellationToken);

        Assert.Equal(expectedStatus, result.Status);
        Assert.Equal(
            imageStatus == ImageSaveStatus.Conflict
                ? ConcertSaveItemExecutionStatus.Conflict
                : ConcertSaveItemExecutionStatus.Canceled,
            Assert.Single(result.Items).Status);
        Assert.Empty(nfoFileService.Calls);
    }

    [Fact]
    public async Task RetryAsyncExecutesSelectedNfoAndImagesWithoutRewritingSuccess()
    {
        List<string> calls = [];
        var nfoFileService = new RecordingNfoFileSaveService(calls);
        nfoFileService.Enqueue(CreateSavedNfoResult());
        nfoFileService.Enqueue(NfoSaveResult.Create(NfoSaveStatus.AccessFailed));
        var imageFileService = new RecordingImageFileSaveService(calls);
        ConcertSavePlan plan = await CreatePlanAsync(
            episodeCount: 1,
            includePoster: true,
            includeFanart: true);
        ConcertSaveOrchestrator orchestrator = CreateOrchestrator(
            nfoFileService,
            imageFileService);
        ConcertSaveBatchResult first = await orchestrator.SaveAsync(
            plan,
            TestContext.Current.CancellationToken);
        nfoFileService.Enqueue(CreateSavedNfoResult());
        imageFileService.Enqueue(ImageSaveResult.Create(
            ImageSaveStatus.Deleted,
            ImageAssetPurpose.Poster));
        imageFileService.Enqueue(ImageSaveResult.Create(
            ImageSaveStatus.Deleted,
            ImageAssetPurpose.Fanart));
        ConcertSaveItemKey episodeKey = new(
            ConcertSaveItemKind.EpisodeNfo,
            index: 0);
        ConcertSaveItemKey posterKey = new(ConcertSaveItemKind.Poster);
        ConcertSaveItemKey fanartKey = new(ConcertSaveItemKind.Fanart);
        var retry = new ConcertSaveRetryRequest(
            [episodeKey, posterKey, fanartKey],
            [episodeKey, posterKey]);

        ConcertSaveBatchResult result = await orchestrator.RetryAsync(
            plan,
            first,
            retry,
            TestContext.Current.CancellationToken);

        Assert.Equal(ConcertSaveBatchStatus.Succeeded, result.Status);
        Assert.Equal(2, result.AttemptNumber);
        Assert.Equal(
            [
                "nfo:Show:0",
                "nfo:Episode:0",
                "nfo:Episode:0",
                "image:Poster",
                "image:Fanart",
            ],
            calls);
        Assert.Equal(
            NfoSaveConflictResolution.ForceOverwrite,
            nfoFileService.Calls[2].Request.ConflictResolution);
        Assert.Equal(
            ImageSaveConflictResolution.ForceOverwrite,
            imageFileService.Calls[0].Request.ConflictResolution);
        Assert.Equal(
            ImageSaveConflictResolution.CheckForConflict,
            imageFileService.Calls[1].Request.ConflictResolution);
        Assert.Equal(
            1,
            nfoFileService.Calls.Count(static call =>
                call.Request.DocumentKind == NfoDocumentKind.Show));

        int nfoCallCount = nfoFileService.Calls.Count;
        int imageCallCount = imageFileService.Calls.Count;
        await Assert.ThrowsAsync<ArgumentException>(() => orchestrator.RetryAsync(
            plan,
            first,
            retry,
            TestContext.Current.CancellationToken));
        Assert.Equal(nfoCallCount, nfoFileService.Calls.Count);
        Assert.Equal(imageCallCount, imageFileService.Calls.Count);
    }

    [Fact]
    public async Task RetryAsyncCanRunExplicitUnattemptedImagePastUnselectedFailure()
    {
        var nfoFileService = new RecordingNfoFileSaveService([]);
        var imageFileService = new RecordingImageFileSaveService([]);
        imageFileService.Enqueue(ImageSaveResult.Create(
            ImageSaveStatus.AccessFailed,
            ImageAssetPurpose.Poster));
        ConcertSavePlan plan = await CreatePlanAsync(
            episodeCount: 0,
            includePoster: true,
            includeFanart: true,
            showStatus: NfoDocumentChangeStatus.Unchanged);
        ConcertSaveOrchestrator orchestrator = CreateOrchestrator(
            nfoFileService,
            imageFileService);
        ConcertSaveBatchResult first = await orchestrator.SaveAsync(
            plan,
            TestContext.Current.CancellationToken);
        imageFileService.Enqueue(ImageSaveResult.Create(
            ImageSaveStatus.Deleted,
            ImageAssetPurpose.Fanart));

        ConcertSaveBatchResult retried = await orchestrator.RetryAsync(
            plan,
            first,
            new ConcertSaveRetryRequest(
                [new ConcertSaveItemKey(ConcertSaveItemKind.Fanart)]),
            TestContext.Current.CancellationToken);

        Assert.Equal(ConcertSaveBatchStatus.PartiallySucceeded, retried.Status);
        Assert.Equal(2, retried.AttemptNumber);
        Assert.Equal(
            [ImageAssetPurpose.Poster, ImageAssetPurpose.Fanart],
            imageFileService.Calls.Select(static call => call.Request.Purpose));
        Assert.Equal(
            ConcertSaveItemExecutionStatus.Failed,
            retried.Items[0].Status);
        Assert.Equal(
            ConcertSaveItemExecutionStatus.Succeeded,
            retried.Items[1].Status);
    }

    [Fact]
    public async Task RetryAsyncStopsSelectedImageAfterSelectedNfoFailsAgain()
    {
        var nfoFileService = new RecordingNfoFileSaveService([]);
        nfoFileService.Enqueue(NfoSaveResult.Create(NfoSaveStatus.AccessFailed));
        var imageFileService = new RecordingImageFileSaveService([]);
        ConcertSavePlan plan = await CreatePlanAsync(
            episodeCount: 0,
            includePoster: true,
            includeFanart: false);
        ConcertSaveOrchestrator orchestrator = CreateOrchestrator(
            nfoFileService,
            imageFileService);
        ConcertSaveBatchResult first = await orchestrator.SaveAsync(
            plan,
            TestContext.Current.CancellationToken);
        nfoFileService.Enqueue(NfoSaveResult.Create(NfoSaveStatus.AccessFailed));
        ConcertSaveItemKey showKey = new(ConcertSaveItemKind.ShowNfo);
        ConcertSaveItemKey posterKey = new(ConcertSaveItemKind.Poster);

        ConcertSaveBatchResult retried = await orchestrator.RetryAsync(
            plan,
            first,
            new ConcertSaveRetryRequest([showKey, posterKey]),
            TestContext.Current.CancellationToken);

        Assert.Equal(ConcertSaveBatchStatus.Failed, retried.Status);
        Assert.Equal(
            ConcertSaveItemExecutionStatus.Failed,
            retried.Items[0].Status);
        Assert.Equal(
            ConcertSaveItemExecutionStatus.NotAttempted,
            retried.Items[1].Status);
        Assert.Empty(imageFileService.Calls);
    }

    [Fact]
    public async Task RetryDoesNotInheritInitialForceWithoutExplicitSelection()
    {
        var nfoFileService = new RecordingNfoFileSaveService([]);
        nfoFileService.Enqueue(NfoSaveResult.Create(NfoSaveStatus.AccessFailed));
        var imageFileService = new RecordingImageFileSaveService([]);
        ConcertSavePlan plan = await CreatePlanAsync(
            episodeCount: 0,
            includePoster: true,
            includeFanart: false,
            initialForceOverwrite: true);
        ConcertSaveOrchestrator orchestrator = CreateOrchestrator(
            nfoFileService,
            imageFileService);
        ConcertSaveBatchResult first = await orchestrator.SaveAsync(
            plan,
            TestContext.Current.CancellationToken);
        nfoFileService.Enqueue(CreateSavedNfoResult());
        imageFileService.Enqueue(ImageSaveResult.Create(
            ImageSaveStatus.Deleted,
            ImageAssetPurpose.Poster));

        ConcertSaveBatchResult retried = await orchestrator.RetryAsync(
            plan,
            first,
            new ConcertSaveRetryRequest(
                [
                    new ConcertSaveItemKey(ConcertSaveItemKind.ShowNfo),
                    new ConcertSaveItemKey(ConcertSaveItemKind.Poster),
                ]),
            TestContext.Current.CancellationToken);

        Assert.Equal(ConcertSaveBatchStatus.Succeeded, retried.Status);
        Assert.Equal(
            NfoSaveConflictResolution.ForceOverwrite,
            nfoFileService.Calls[0].Request.ConflictResolution);
        Assert.Equal(
            NfoSaveConflictResolution.CheckForConflict,
            nfoFileService.Calls[1].Request.ConflictResolution);
        Assert.Equal(
            ImageSaveConflictResolution.CheckForConflict,
            Assert.Single(imageFileService.Calls).Request.ConflictResolution);
    }

    [Fact]
    public async Task RetryAsyncRejectsSuccessfulItemSelection()
    {
        var nfoFileService = new RecordingNfoFileSaveService([]);
        nfoFileService.Enqueue(CreateSavedNfoResult());
        var imageFileService = new RecordingImageFileSaveService([]);
        ConcertSavePlan plan = await CreatePlanAsync(
            episodeCount: 0,
            includePoster: false,
            includeFanart: false);
        ConcertSaveOrchestrator orchestrator = CreateOrchestrator(
            nfoFileService,
            imageFileService);
        ConcertSaveBatchResult first = await orchestrator.SaveAsync(
            plan,
            TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<ArgumentException>(() => orchestrator.RetryAsync(
            plan,
            first,
            new ConcertSaveRetryRequest(
                [new ConcertSaveItemKey(ConcertSaveItemKind.ShowNfo)]),
            TestContext.Current.CancellationToken));

        Assert.Single(nfoFileService.Calls);
    }

    [Fact]
    public async Task ConcurrentRetriesAcceptLatestResultOnlyOnce()
    {
        var nfoFileService = new RecordingNfoFileSaveService([]);
        var imageFileService = new RecordingImageFileSaveService([]);
        imageFileService.Enqueue(ImageSaveResult.Create(
            ImageSaveStatus.AccessFailed,
            ImageAssetPurpose.Poster));
        ConcertSavePlan plan = await CreatePlanAsync(
            episodeCount: 0,
            includePoster: true,
            includeFanart: false,
            showStatus: NfoDocumentChangeStatus.Unchanged);
        ConcertSaveOrchestrator orchestrator = CreateOrchestrator(
            nfoFileService,
            imageFileService);
        ConcertSaveBatchResult first = await orchestrator.SaveAsync(
            plan,
            TestContext.Current.CancellationToken);
        PendingImageOutcome pending = imageFileService.EnqueuePending();
        var retry = new ConcertSaveRetryRequest(
            [new ConcertSaveItemKey(ConcertSaveItemKind.Poster)]);

        Task<ConcertSaveBatchResult> firstRetry = orchestrator.RetryAsync(
            plan,
            first,
            retry,
            TestContext.Current.CancellationToken);
        await pending.Started.Task.WaitAsync(
            TestContext.Current.CancellationToken);
        Task<Exception?> competingRetry = CaptureExceptionAsync(
            async () => await orchestrator.RetryAsync(
                plan,
                first,
                retry,
                TestContext.Current.CancellationToken));
        Assert.False(competingRetry.IsCompleted);
        pending.Complete(ImageSaveResult.Create(
            ImageSaveStatus.Deleted,
            ImageAssetPurpose.Poster));

        ConcertSaveBatchResult succeeded = await firstRetry;
        Exception? competingError = await competingRetry;
        Assert.Equal(ConcertSaveBatchStatus.Succeeded, succeeded.Status);
        Assert.IsType<ArgumentException>(competingError);
        Assert.Equal(2, imageFileService.Calls.Count);
    }

    [Fact]
    public async Task AttemptWaitingForSamePlanHonorsCancellation()
    {
        var nfoFileService = new RecordingNfoFileSaveService([]);
        var imageFileService = new BlockingImageFileSaveService();
        ConcertSavePlan plan = await CreatePlanAsync(
            episodeCount: 0,
            includePoster: true,
            includeFanart: false,
            showStatus: NfoDocumentChangeStatus.Unchanged);
        ConcertSaveOrchestrator orchestrator = CreateOrchestrator(
            nfoFileService,
            imageFileService);
        Task<ConcertSaveBatchResult> activeAttempt = orchestrator.SaveAsync(
            plan,
            TestContext.Current.CancellationToken);
        await imageFileService.Started.Task.WaitAsync(
            TestContext.Current.CancellationToken);
        using var waitingCancellation = new CancellationTokenSource();
        waitingCancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => orchestrator.SaveAsync(plan, waitingCancellation.Token));

        imageFileService.Complete(ImageSaveResult.Create(
            ImageSaveStatus.Deleted,
            ImageAssetPurpose.Poster));
        ConcertSaveBatchResult result = await activeAttempt;
        Assert.Equal(ConcertSaveBatchStatus.Succeeded, result.Status);
        Assert.Equal(1, imageFileService.CallCount);
    }

    [Fact]
    public async Task OperationCanceledExceptionFromImageBoundaryIsStructured()
    {
        var nfoFileService = new RecordingNfoFileSaveService([]);
        var imageFileService = new RecordingImageFileSaveService([]);
        imageFileService.EnqueueException(new OperationCanceledException(
            "private cancellation diagnostic"));
        ConcertSavePlan plan = await CreatePlanAsync(
            episodeCount: 0,
            includePoster: true,
            includeFanart: false,
            showStatus: NfoDocumentChangeStatus.Unchanged);

        ConcertSaveBatchResult result = await CreateOrchestrator(
            nfoFileService,
            imageFileService).SaveAsync(
                plan,
                TestContext.Current.CancellationToken);

        Assert.Equal(ConcertSaveBatchStatus.Canceled, result.Status);
        ConcertSaveItemResult item = Assert.Single(result.Items);
        Assert.Equal(ConcertSaveItemExecutionStatus.Canceled, item.Status);
        Assert.Equal(
            ConcertSaveProblemCode.Canceled,
            Assert.Single(item.Problems).Code);
    }

    private static ConcertSaveOrchestrator CreateOrchestrator(
        INfoFileSaveService nfoFileService,
        IImageFileSaveService imageFileSaveService)
    {
        var nfoOrchestrator = new NfoSaveOrchestrator(
            nfoFileService,
            new NfoSaveProblemMapper());
        return new ConcertSaveOrchestrator(
            nfoOrchestrator,
            imageFileSaveService);
    }

    private static async Task<Exception?> CaptureExceptionAsync(Func<Task> action)
    {
        try
        {
            await action();
            return null;
        }
        catch (Exception exception)
        {
            return exception;
        }
    }

    private static async Task<ConcertSavePlan> CreatePlanAsync(
        int episodeCount,
        bool includePoster,
        bool includeFanart,
        NfoDocumentChangeStatus showStatus = NfoDocumentChangeStatus.Updated,
        bool initialForceOverwrite = false)
    {
        ImageSaveConflictResolution imageResolution = initialForceOverwrite
            ? ImageSaveConflictResolution.ForceOverwrite
            : ImageSaveConflictResolution.CheckForConflict;
        NfoSaveConflictResolution nfoResolution = initialForceOverwrite
            ? NfoSaveConflictResolution.ForceOverwrite
            : NfoSaveConflictResolution.CheckForConflict;
        ImageSaveRequest[] imageRequests =
        [
            .. includeFanart
                ? [CreateImageDeleteRequest(
                    ImageAssetPurpose.Fanart,
                    imageResolution)]
                : Array.Empty<ImageSaveRequest>(),
            .. includePoster
                ? [CreateImageDeleteRequest(
                    ImageAssetPurpose.Poster,
                    imageResolution)]
                : Array.Empty<ImageSaveRequest>(),
        ];
        var service = new ConcertSavePlanService(
            new NfoSavePlanService(
                new AlwaysValidNfoRequestValidator(),
                new NfoSaveProblemMapper()),
            new StubImageSavePlanService(imageRequests),
            new AlwaysValidImageRequestValidator());
        return await service.CreatePlanAsync(
            ConcertRootPath,
            CreateNfoTarget(
                @"X:\Artificial Concert\tvshow.nfo",
                showStatus,
                nfoResolution),
            Enumerable.Range(0, episodeCount).Select(index => CreateNfoTarget(
                $@"X:\Artificial Concert\episode-{index + 1:D2}.nfo",
                NfoDocumentChangeStatus.Updated,
                nfoResolution)),
            Array.Empty<ValidationIssue>(),
            ImageSessionState.Empty,
            cancellationToken: TestContext.Current.CancellationToken);
    }

    private static NfoSaveTargetCandidate CreateNfoTarget(
        string path,
        NfoDocumentChangeStatus status,
        NfoSaveConflictResolution conflictResolution)
    {
        var format = new NfoDocumentFormat(
            NfoTextEncoding.Utf8,
            HasByteOrderMark: false,
            NfoNewLineStyle.None);
        NfoDocumentChangeResult candidate = NfoDocumentChangeResult.CreateSuccess(
            status,
            Encoding.UTF8.GetBytes("<artificial />"),
            format,
            sourceSnapshot: NfoSnapshot);
        return new NfoSaveTargetCandidate(
            path,
            candidate,
            NfoSnapshot,
            conflictResolution);
    }

    private static ImageSaveRequest CreateImageDeleteRequest(
        ImageAssetPurpose purpose,
        ImageSaveConflictResolution conflictResolution)
    {
        string fileName = purpose == ImageAssetPurpose.Poster
            ? "poster.jpg"
            : "fanart.jpg";
        var asset = new ImageManagedAsset(
            fileName,
            purpose,
            ImageFileSnapshot.CreateExisting(
                length: 4,
                DateTimeOffset.UnixEpoch,
                new string('B', 64)),
            ImageInspectionResult.CreateSuccess(
                purpose,
                ImageActualFormat.Jpeg,
                pixelWidth: 2,
                pixelHeight: 2));
        return new ImageSaveRequest(
            ConcertRootPath,
            purpose,
            ImageSaveOperation.Delete,
            [asset],
            replacementSource: null,
            conflictResolution);
    }

    private static NfoSaveResult CreateSavedNfoResult()
    {
        return NfoSaveResult.Create(
            NfoSaveStatus.Saved,
            NfoTargetState.Existing,
            NfoTemporaryFileStage.Closed,
            NfoTargetWriteOutcome.Replaced);
    }

    private sealed class AlwaysValidNfoRequestValidator : INfoSaveRequestValidator
    {
        public NfoSavePreflightResult Validate(NfoSaveRequest request)
        {
            ArgumentNullException.ThrowIfNull(request);
            return new NfoSavePreflightResult(NfoSavePreflightStatus.Valid);
        }
    }

    private sealed class AlwaysValidImageRequestValidator :
        IImageSaveRequestValidator
    {
        public Task<ImageSavePreflightResult> ValidateAsync(
            ImageSaveRequest request,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);
            return Task.FromResult(new ImageSavePreflightResult(
                ImageSavePreflightStatus.Valid));
        }

        public Task<ImageSavePreflightResult> ValidateContentAsync(
            ImageSaveRequest request,
            string imageFilePath,
            ImageSourceKind sourceKind,
            CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }
    }

    private sealed class StubImageSavePlanService : IImageSavePlanService
    {
        private readonly ImageSaveRequest[] requests;

        public StubImageSavePlanService(IEnumerable<ImageSaveRequest> requests)
        {
            this.requests = requests.ToArray();
        }

        public ImageSavePlan CreatePlan(
            string concertRootPath,
            ImageSessionState session,
            ImageSaveConflictResolution conflictResolution =
                ImageSaveConflictResolution.CheckForConflict)
        {
            return new ImageSavePlan(requests);
        }
    }

    private sealed class RecordingNfoFileSaveService : INfoFileSaveService
    {
        private readonly List<string> sharedCalls;
        private readonly Queue<NfoSaveResult> outcomes = [];

        public RecordingNfoFileSaveService(List<string> sharedCalls)
        {
            this.sharedCalls = sharedCalls;
        }

        public List<NfoSaveCall> Calls { get; } = [];

        public void Enqueue(NfoSaveResult result)
        {
            outcomes.Enqueue(result);
        }

        public Task<NfoSaveResult> SaveAsync(
            NfoSaveRequest request,
            CancellationToken cancellationToken)
        {
            Calls.Add(new NfoSaveCall(request, cancellationToken));
            string kind = request.DocumentKind.ToString();
            int index = request.DocumentKind == NfoDocumentKind.Show
                ? 0
                : int.Parse(
                    Path.GetFileNameWithoutExtension(request.TargetFilePath)
                        .Split('-')[1],
                    System.Globalization.CultureInfo.InvariantCulture) - 1;
            sharedCalls.Add($"nfo:{kind}:{index}");
            return Task.FromResult(outcomes.Dequeue());
        }
    }

    private sealed class RecordingImageFileSaveService : IImageFileSaveService
    {
        private readonly List<string> sharedCalls;
        private readonly Queue<Func<Task<ImageSaveResult>>> outcomes = [];

        public RecordingImageFileSaveService(List<string> sharedCalls)
        {
            this.sharedCalls = sharedCalls;
        }

        public List<ImageSaveCall> Calls { get; } = [];

        public void Enqueue(ImageSaveResult result)
        {
            outcomes.Enqueue(() => Task.FromResult(result));
        }

        public void EnqueueException(Exception exception)
        {
            outcomes.Enqueue(() => Task.FromException<ImageSaveResult>(exception));
        }

        public PendingImageOutcome EnqueuePending()
        {
            var pending = new PendingImageOutcome();
            outcomes.Enqueue(() =>
            {
                pending.Started.TrySetResult();
                return pending.Task;
            });
            return pending;
        }

        public Task<ImageSaveResult> SaveAsync(
            ImageSaveRequest request,
            CancellationToken cancellationToken)
        {
            Calls.Add(new ImageSaveCall(request, cancellationToken));
            sharedCalls.Add($"image:{request.Purpose}");
            return outcomes.Dequeue()();
        }
    }

    private sealed class BlockingImageFileSaveService : IImageFileSaveService
    {
        private readonly TaskCompletionSource<ImageSaveResult> completion = new(
            TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource Started { get; } = new(
            TaskCreationOptions.RunContinuationsAsynchronously);

        public int CallCount { get; private set; }

        public Task<ImageSaveResult> SaveAsync(
            ImageSaveRequest request,
            CancellationToken cancellationToken)
        {
            CallCount++;
            Started.TrySetResult();
            return completion.Task;
        }

        public void Complete(ImageSaveResult result)
        {
            completion.TrySetResult(result);
        }
    }

    private sealed class PendingImageOutcome
    {
        private readonly TaskCompletionSource<ImageSaveResult> completion = new(
            TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource Started { get; } = new(
            TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<ImageSaveResult> Task => completion.Task;

        public void Complete(ImageSaveResult result)
        {
            completion.TrySetResult(result);
        }
    }

    private sealed record NfoSaveCall(
        NfoSaveRequest Request,
        CancellationToken CancellationToken);

    private sealed record ImageSaveCall(
        ImageSaveRequest Request,
        CancellationToken CancellationToken);
}
