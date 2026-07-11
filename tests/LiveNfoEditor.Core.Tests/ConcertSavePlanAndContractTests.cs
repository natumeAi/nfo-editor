using System.Reflection;
using System.Text;
using LiveNfoEditor.Core.Images;
using LiveNfoEditor.Core.Models;
using LiveNfoEditor.Core.Nfo;
using LiveNfoEditor.Core.Saving;

namespace LiveNfoEditor.Core.Tests;

public sealed class ConcertSavePlanAndContractTests
{
    private const string ConcertRootPath = @"X:\Artificial Concert";
    private static readonly NfoFileSnapshot NfoSnapshot =
        NfoFileSnapshot.CreateExisting(
            length: 64,
            DateTimeOffset.UnixEpoch,
            new string('A', 64));
    private static readonly ImageFileSnapshot ImageSnapshot =
        ImageFileSnapshot.CreateExisting(
            length: 128,
            DateTimeOffset.UnixEpoch,
            new string('B', 64));

    [Fact]
    public async Task CreatePlanAsyncPreflightsEveryChangedItemInStableOrder()
    {
        var preflightOrder = new List<string>();
        var nfoValidator = new RecordingNfoSaveRequestValidator(
            request =>
            {
                preflightOrder.Add($"nfo:{request.DocumentKind}");
                return ValidNfoPreflight;
            });
        var imageValidator = new RecordingImageSaveRequestValidator(
            (request, _) =>
            {
                preflightOrder.Add($"image:{request.Purpose}");
                return Task.FromResult(ValidImagePreflight);
            });
        ConcertSavePlanService service = CreateService(
            nfoValidator,
            imageValidator);

        ConcertSavePlan plan = await service.CreatePlanAsync(
            ConcertRootPath,
            CreateNfoTarget("tvshow.nfo", NfoDocumentChangeStatus.Updated),
            [
                CreateNfoTarget("episode-01.nfo", NfoDocumentChangeStatus.Updated),
                CreateNfoTarget("episode-02.nfo", NfoDocumentChangeStatus.Updated),
            ],
            [],
            CreateDeleteImageSession(includePoster: true, includeFanart: true),
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.True(plan.CanExecute);
        Assert.Empty(plan.Problems);
        Assert.Equal(
            [
                "nfo:Show",
                "nfo:Episode",
                "nfo:Episode",
                "image:Poster",
                "image:Fanart",
            ],
            preflightOrder);
        Assert.Equal(
            [
                new ConcertSaveItemKey(ConcertSaveItemKind.ShowNfo),
                new ConcertSaveItemKey(ConcertSaveItemKind.EpisodeNfo, 0),
                new ConcertSaveItemKey(ConcertSaveItemKind.EpisodeNfo, 1),
                new ConcertSaveItemKey(ConcertSaveItemKind.Poster),
                new ConcertSaveItemKey(ConcertSaveItemKind.Fanart),
            ],
            plan.Items);
    }

    [Fact]
    public async Task CreatePlanAsyncIncludesOnlyChangedItemsAndKeepsSourceIndexes()
    {
        var nfoValidator = new RecordingNfoSaveRequestValidator();
        var imageValidator = new RecordingImageSaveRequestValidator();
        var imageSession = new ImageSessionState(
            new ImageEditState(
                ImageAssetPurpose.Poster,
                [CreateImageAsset(ImageAssetPurpose.Poster)]),
            new ImageEditState(
                ImageAssetPurpose.Fanart,
                [CreateImageAsset(ImageAssetPurpose.Fanart)],
                ImageEditIntent.Delete()));

        ConcertSavePlan plan = await CreateService(
            nfoValidator,
            imageValidator).CreatePlanAsync(
                ConcertRootPath,
                CreateNfoTarget("tvshow.nfo", NfoDocumentChangeStatus.Unchanged),
                [
                    CreateNfoTarget(
                        "episode-01.nfo",
                        NfoDocumentChangeStatus.Unchanged),
                    CreateNfoTarget(
                        "episode-02.nfo",
                        NfoDocumentChangeStatus.Updated),
                ],
                [],
                imageSession,
                cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(
            [
                new ConcertSaveItemKey(ConcertSaveItemKind.EpisodeNfo, 1),
                new ConcertSaveItemKey(ConcertSaveItemKind.Fanart),
            ],
            plan.Items);
        Assert.Equal(
            [NfoDocumentKind.Episode],
            nfoValidator.Calls.Select(static request => request.DocumentKind));
        Assert.Equal(
            [ImageAssetPurpose.Fanart],
            imageValidator.Calls.Select(static request => request.Purpose));
    }

    [Fact]
    public async Task LaterImagePreflightFailureBlocksTheCompletePlan()
    {
        var nfoValidator = new RecordingNfoSaveRequestValidator();
        var imageValidator = new RecordingImageSaveRequestValidator(
            (request, _) => Task.FromResult(
                new ImageSavePreflightResult(
                    request.Purpose == ImageAssetPurpose.Fanart
                        ? ImageSavePreflightStatus.InvalidRequest
                        : ImageSavePreflightStatus.Valid)));

        ConcertSavePlan plan = await CreateService(
            nfoValidator,
            imageValidator).CreatePlanAsync(
                ConcertRootPath,
                CreateNfoTarget("tvshow.nfo", NfoDocumentChangeStatus.Updated),
                [
                    CreateNfoTarget(
                        "episode-01.nfo",
                        NfoDocumentChangeStatus.Updated),
                ],
                [],
                CreateDeleteImageSession(includePoster: true, includeFanart: true),
                cancellationToken: TestContext.Current.CancellationToken);

        Assert.False(plan.CanExecute);
        Assert.Equal(2, nfoValidator.Calls.Count);
        Assert.Equal(
            [ImageAssetPurpose.Poster, ImageAssetPurpose.Fanart],
            imageValidator.Calls.Select(static request => request.Purpose));
        Assert.Equal(4, plan.Items.Count);
        ConcertSaveProblem problem = Assert.Single(plan.Problems);
        Assert.Equal(ConcertSaveProblemCode.InvalidImageRequest, problem.Code);
        Assert.Equal(ConcertSaveProblemScope.Item, problem.Scope);
        Assert.Equal(
            new ConcertSaveItemKey(ConcertSaveItemKind.Fanart),
            problem.ItemKey);
        Assert.Equal(
            [
                ConcertSaveRecoveryAction.Reload,
                ConcertSaveRecoveryAction.SelectFolder,
            ],
            problem.RecoveryActions);
    }

    [Fact]
    public async Task NoChangesProduceAnExecutableEmptyPlanAndResult()
    {
        var nfoValidator = new RecordingNfoSaveRequestValidator();
        var imageValidator = new RecordingImageSaveRequestValidator();
        ConcertSavePlan plan = await CreateService(
            nfoValidator,
            imageValidator).CreatePlanAsync(
                ConcertRootPath,
                CreateNfoTarget("tvshow.nfo", NfoDocumentChangeStatus.Unchanged),
                [
                    CreateNfoTarget(
                        "episode-01.nfo",
                        NfoDocumentChangeStatus.Unchanged),
                ],
                [],
                ImageSessionState.Empty,
                cancellationToken: TestContext.Current.CancellationToken);

        var nfoOrchestrator = new EmptyNfoSaveOrchestrator();
        var imageSaveService = new RejectingImageFileSaveService();
        ConcertSaveBatchResult result = await new ConcertSaveOrchestrator(
            nfoOrchestrator,
            imageSaveService).SaveAsync(
                plan,
                TestContext.Current.CancellationToken);

        Assert.True(plan.CanExecute);
        Assert.Empty(plan.Items);
        Assert.Empty(plan.Problems);
        Assert.Empty(nfoValidator.Calls);
        Assert.Empty(imageValidator.Calls);
        Assert.Equal(ConcertSaveBatchStatus.NothingToSave, result.Status);
        Assert.Equal(plan.PlanId, result.PlanId);
        Assert.Equal(1, result.AttemptNumber);
        Assert.Empty(result.Items);
        Assert.Empty(result.Problems);
        Assert.Equal(1, nfoOrchestrator.SaveCallCount);
        Assert.Equal(0, imageSaveService.SaveCallCount);
    }

    [Fact]
    public async Task NfoProblemsMapToUnifiedItemAndBatchProblems()
    {
        var nfoValidator = new RecordingNfoSaveRequestValidator(
            request => request.Candidate.IsSuccess
                ? ValidNfoPreflight
                : new NfoSavePreflightResult(
                    NfoSavePreflightStatus.InvalidCandidate));
        var imageValidator = new RecordingImageSaveRequestValidator();
        var malformedEpisode = new NfoSaveTargetCandidate(
            Path.Combine(ConcertRootPath, "episode-01.nfo"),
            NfoDocumentChangeResult.CreateFailure(
                NfoDocumentChangeStatus.MalformedXml),
            NfoSnapshot);
        var domainIssue = new ValidationIssue(
            ValidationIssueCode.EpisodeNumberConflict,
            ValidationIssueSeverity.Error,
            "episode-01.mkv");

        ConcertSavePlan plan = await CreateService(
            nfoValidator,
            imageValidator).CreatePlanAsync(
                ConcertRootPath,
                CreateNfoTarget("tvshow.nfo", NfoDocumentChangeStatus.Unchanged),
                [malformedEpisode],
                [domainIssue],
                ImageSessionState.Empty,
                cancellationToken: TestContext.Current.CancellationToken);

        Assert.False(plan.CanExecute);
        Assert.Empty(plan.Items);
        Assert.Collection(
            plan.Problems,
            problem =>
            {
                Assert.Equal(ConcertSaveProblemCode.MalformedXml, problem.Code);
                Assert.Equal(ConcertSaveProblemScope.Item, problem.Scope);
                Assert.Equal(
                    new ConcertSaveItemKey(ConcertSaveItemKind.EpisodeNfo, 0),
                    problem.ItemKey);
                Assert.Equal(
                    [
                        ConcertSaveRecoveryAction.Reload,
                        ConcertSaveRecoveryAction.Rebuild,
                    ],
                    problem.RecoveryActions);
            },
            problem =>
            {
                Assert.Equal(
                    ConcertSaveProblemCode.DomainValidationFailed,
                    problem.Code);
                Assert.Equal(ConcertSaveProblemScope.Batch, problem.Scope);
                Assert.Null(problem.ItemKey);
                Assert.Equal(
                    [ConcertSaveRecoveryAction.ReviewMetadata],
                    problem.RecoveryActions);
            });
    }

    [Fact]
    public async Task CanceledImagePreflightIsMappedAndLaterItemsAreStillPreflighted()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var imageValidator = new RecordingImageSaveRequestValidator(
            (request, _) => request.Purpose == ImageAssetPurpose.Poster
                ? Task.FromException<ImageSavePreflightResult>(
                    new OperationCanceledException())
                : Task.FromResult(ValidImagePreflight));

        ConcertSavePlan plan = await CreateService(
            new RecordingNfoSaveRequestValidator(),
            imageValidator).CreatePlanAsync(
                ConcertRootPath,
                CreateNfoTarget("tvshow.nfo", NfoDocumentChangeStatus.Unchanged),
                [],
                [],
                CreateDeleteImageSession(includePoster: true, includeFanart: true),
                cancellationToken: cancellation.Token);

        Assert.False(plan.CanExecute);
        Assert.Equal(
            [ImageAssetPurpose.Poster, ImageAssetPurpose.Fanart],
            imageValidator.Calls.Select(static request => request.Purpose));
        Assert.All(
            imageValidator.CancellationTokens,
            token => Assert.Equal(cancellation.Token, token));
        ConcertSaveProblem problem = Assert.Single(plan.Problems);
        Assert.Equal(ConcertSaveProblemCode.Canceled, problem.Code);
        Assert.Equal(
            new ConcertSaveItemKey(ConcertSaveItemKind.Poster),
            problem.ItemKey);
        Assert.Empty(problem.RecoveryActions);

        var nfoOrchestrator = new EmptyNfoSaveOrchestrator();
        var imageSaveService = new RejectingImageFileSaveService();
        ConcertSaveBatchResult result = await new ConcertSaveOrchestrator(
            nfoOrchestrator,
            imageSaveService).SaveAsync(plan, cancellation.Token);
        Assert.Equal(ConcertSaveBatchStatus.Canceled, result.Status);
        Assert.Equal(0, nfoOrchestrator.SaveCallCount);
        Assert.Equal(0, imageSaveService.SaveCallCount);
    }

    [Fact]
    public void UnifiedItemKeysMapStableSourceIdentitiesAndRejectInvalidIndexes()
    {
        Assert.Equal(
            new ConcertSaveItemKey(ConcertSaveItemKind.ShowNfo),
            ConcertSaveItemKey.FromNfo(
                new NfoSaveItemKey(NfoDocumentKind.Show, 0)));
        Assert.Equal(
            new ConcertSaveItemKey(ConcertSaveItemKind.EpisodeNfo, 7),
            ConcertSaveItemKey.FromNfo(
                new NfoSaveItemKey(NfoDocumentKind.Episode, 7)));
        Assert.Equal(
            new ConcertSaveItemKey(ConcertSaveItemKind.Poster),
            ConcertSaveItemKey.FromImage(ImageAssetPurpose.Poster));
        Assert.Equal(
            new ConcertSaveItemKey(ConcertSaveItemKind.Fanart),
            ConcertSaveItemKey.FromImage(ImageAssetPurpose.Fanart));

        Assert.Throws<ArgumentOutOfRangeException>(
            () => new ConcertSaveItemKey(ConcertSaveItemKind.Poster, 1));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new ConcertSaveItemKey(ConcertSaveItemKind.EpisodeNfo, -1));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new ConcertSaveItemKey((ConcertSaveItemKind)int.MaxValue));
    }

    [Fact]
    public void UnifiedProblemItemAndRetryContractsDefensivelyCopyInputs()
    {
        var recoveryActions = new List<ConcertSaveRecoveryAction>
        {
            ConcertSaveRecoveryAction.Retry,
        };
        var itemKey = new ConcertSaveItemKey(ConcertSaveItemKind.Poster);
        var problem = new ConcertSaveProblem(
            ConcertSaveProblemCode.AccessFailed,
            ConcertSaveProblemScope.Item,
            itemKey,
            recoveryActions);
        var problems = new List<ConcertSaveProblem> { problem };
        ConcertSaveItemResult item = ConcertSaveItemResult.CreateIncomplete(
            itemKey,
            ConcertSaveItemExecutionStatus.Failed,
            problems);
        var selected = new List<ConcertSaveItemKey>
        {
            itemKey,
            new(ConcertSaveItemKind.Fanart),
        };
        var forced = new List<ConcertSaveItemKey> { itemKey };
        var retry = new ConcertSaveRetryRequest(selected, forced);

        recoveryActions.Clear();
        problems.Clear();
        selected.Clear();
        forced.Clear();

        Assert.Equal(
            [ConcertSaveRecoveryAction.Retry],
            problem.RecoveryActions);
        Assert.Same(problem, Assert.Single(item.Problems));
        Assert.Equal(
            [
                new ConcertSaveItemKey(ConcertSaveItemKind.Poster),
                new ConcertSaveItemKey(ConcertSaveItemKind.Fanart),
            ],
            retry.ItemKeys);
        Assert.Equal(
            [new ConcertSaveItemKey(ConcertSaveItemKind.Poster)],
            retry.ForceOverwriteItemKeys);
    }

    [Fact]
    public void UnifiedResultContractsRejectContradictoryItemsAndRetries()
    {
        ConcertSaveItemKey poster = new(ConcertSaveItemKind.Poster);
        ConcertSaveItemKey fanart = new(ConcertSaveItemKind.Fanart);
        var posterProblem = new ConcertSaveProblem(
            ConcertSaveProblemCode.AccessFailed,
            ConcertSaveProblemScope.Item,
            poster);
        var fanartProblem = new ConcertSaveProblem(
            ConcertSaveProblemCode.AccessFailed,
            ConcertSaveProblemScope.Item,
            fanart);

        Assert.Throws<ArgumentException>(
            () => ConcertSaveItemResult.CreateIncomplete(
                poster,
                ConcertSaveItemExecutionStatus.Failed,
                []));
        Assert.Throws<ArgumentException>(
            () => ConcertSaveItemResult.CreateIncomplete(
                poster,
                ConcertSaveItemExecutionStatus.Failed,
                [fanartProblem]));
        Assert.Throws<ArgumentException>(() => new ConcertSaveRetryRequest([]));
        Assert.Throws<ArgumentException>(
            () => new ConcertSaveRetryRequest([poster, poster]));
        Assert.Throws<ArgumentException>(
            () => new ConcertSaveRetryRequest([poster], [fanart]));

        ConcertSaveItemResult valid = ConcertSaveItemResult.CreateIncomplete(
            poster,
            ConcertSaveItemExecutionStatus.Failed,
            [posterProblem]);
        Assert.Equal(ConcertSaveItemExecutionStatus.Failed, valid.Status);
    }

    [Fact]
    public void UnifiedResultPublicPropertyGraphExcludesSensitiveAndChildContracts()
    {
        (IReadOnlyList<PropertyInfo> properties, IReadOnlySet<Type> types) =
            GetPublicPropertyGraph(typeof(ConcertSaveBatchResult));
        Type[] forbiddenTypes =
        [
            typeof(string),
            typeof(byte),
            typeof(byte[]),
            typeof(ReadOnlyMemory<byte>),
            typeof(ConcertSavePlan),
            typeof(NfoSavePlan),
            typeof(ImageSavePlan),
            typeof(NfoSaveRequest),
            typeof(ImageSaveRequest),
            typeof(NfoSaveBatchResult),
            typeof(NfoSaveItemResult),
            typeof(NfoSaveResult),
            typeof(ImageSaveResult),
            typeof(NfoDocumentChangeResult),
        ];

        Assert.DoesNotContain(types, forbiddenTypes.Contains);
        Assert.DoesNotContain(
            types,
            static type => typeof(Exception).IsAssignableFrom(type));
        Assert.DoesNotContain(
            types,
            static type => type != typeof(ConcertSaveBatchResult)
                && (type.Name.EndsWith("Plan", StringComparison.Ordinal)
                    || type.Name.EndsWith("Request", StringComparison.Ordinal)));
        Assert.DoesNotContain(
            properties,
            static property =>
                property.Name.Contains("Path", StringComparison.OrdinalIgnoreCase)
                || property.Name.Contains(
                    "Content",
                    StringComparison.OrdinalIgnoreCase)
                || property.Name.Contains(
                    "Candidate",
                    StringComparison.OrdinalIgnoreCase)
                || property.Name.Contains(
                    "Credential",
                    StringComparison.OrdinalIgnoreCase)
                || property.Name.Contains(
                    "Exception",
                    StringComparison.OrdinalIgnoreCase));
    }

    private static NfoSavePreflightResult ValidNfoPreflight { get; } =
        new(NfoSavePreflightStatus.Valid);

    private static ImageSavePreflightResult ValidImagePreflight { get; } =
        new(ImageSavePreflightStatus.Valid);

    private static ConcertSavePlanService CreateService(
        RecordingNfoSaveRequestValidator nfoValidator,
        RecordingImageSaveRequestValidator imageValidator)
    {
        return new ConcertSavePlanService(
            new NfoSavePlanService(nfoValidator, new NfoSaveProblemMapper()),
            new ImageSavePlanService(),
            imageValidator);
    }

    private static NfoSaveTargetCandidate CreateNfoTarget(
        string fileName,
        NfoDocumentChangeStatus status)
    {
        string rootElement = string.Equals(
            fileName,
            "tvshow.nfo",
            StringComparison.OrdinalIgnoreCase)
            ? "tvshow"
            : "episodedetails";
        NfoDocumentChangeResult candidate = NfoDocumentChangeResult.CreateSuccess(
            status,
            Encoding.UTF8.GetBytes(
                $"<{rootElement}><title>Test</title></{rootElement}>"),
            new NfoDocumentFormat(
                NfoTextEncoding.Utf8,
                HasByteOrderMark: false,
                NfoNewLineStyle.None),
            sourceSnapshot: NfoSnapshot);
        return new NfoSaveTargetCandidate(
            Path.Combine(ConcertRootPath, fileName),
            candidate,
            NfoSnapshot);
    }

    private static ImageSessionState CreateDeleteImageSession(
        bool includePoster,
        bool includeFanart)
    {
        return new ImageSessionState(
            new ImageEditState(
                ImageAssetPurpose.Poster,
                includePoster
                    ? [CreateImageAsset(ImageAssetPurpose.Poster)]
                    : [],
                includePoster ? ImageEditIntent.Delete() : null),
            new ImageEditState(
                ImageAssetPurpose.Fanart,
                includeFanart
                    ? [CreateImageAsset(ImageAssetPurpose.Fanart)]
                    : [],
                includeFanart ? ImageEditIntent.Delete() : null));
    }

    private static ImageManagedAsset CreateImageAsset(ImageAssetPurpose purpose)
    {
        string fileName = purpose == ImageAssetPurpose.Poster
            ? "poster.jpg"
            : "fanart.jpg";
        return new ImageManagedAsset(
            fileName,
            purpose,
            ImageSnapshot,
            ImageInspectionResult.CreateSuccess(
                purpose,
                ImageActualFormat.Jpeg,
                pixelWidth: 100,
                pixelHeight: 50));
    }

    private static (
        IReadOnlyList<PropertyInfo> Properties,
        IReadOnlySet<Type> Types) GetPublicPropertyGraph(Type rootType)
    {
        var properties = new List<PropertyInfo>();
        var types = new HashSet<Type> { rootType };
        var visited = new HashSet<Type>();
        var pending = new Stack<Type>();
        pending.Push(rootType);

        while (pending.TryPop(out Type? current))
        {
            if (!visited.Add(current))
            {
                continue;
            }

            foreach (PropertyInfo property in current.GetProperties(
                BindingFlags.Instance | BindingFlags.Public))
            {
                properties.Add(property);
                foreach (Type propertyType in ExpandType(property.PropertyType))
                {
                    types.Add(propertyType);
                    if (propertyType.Namespace == typeof(ConcertSaveBatchResult).Namespace
                        && !propertyType.IsEnum
                        && propertyType != current)
                    {
                        pending.Push(propertyType);
                    }
                }
            }
        }

        return (properties.AsReadOnly(), types);
    }

    private static IEnumerable<Type> ExpandType(Type type)
    {
        yield return type;
        if (type.IsArray)
        {
            foreach (Type nested in ExpandType(type.GetElementType()!))
            {
                yield return nested;
            }
        }

        if (type.IsGenericType)
        {
            foreach (Type argument in type.GetGenericArguments())
            {
                foreach (Type nested in ExpandType(argument))
                {
                    yield return nested;
                }
            }
        }
    }

    private sealed class RecordingNfoSaveRequestValidator : INfoSaveRequestValidator
    {
        private readonly Func<NfoSaveRequest, NfoSavePreflightResult> validate;

        public RecordingNfoSaveRequestValidator(
            Func<NfoSaveRequest, NfoSavePreflightResult>? validate = null)
        {
            this.validate = validate ?? (static _ => ValidNfoPreflight);
        }

        public List<NfoSaveRequest> Calls { get; } = [];

        public NfoSavePreflightResult Validate(NfoSaveRequest request)
        {
            Calls.Add(request);
            return validate(request);
        }
    }

    private sealed class RecordingImageSaveRequestValidator :
        IImageSaveRequestValidator
    {
        private readonly Func<
            ImageSaveRequest,
            CancellationToken,
            Task<ImageSavePreflightResult>> validate;

        public RecordingImageSaveRequestValidator(
            Func<
                ImageSaveRequest,
                CancellationToken,
                Task<ImageSavePreflightResult>>? validate = null)
        {
            this.validate = validate ??
                (static (_, _) => Task.FromResult(ValidImagePreflight));
        }

        public List<ImageSaveRequest> Calls { get; } = [];

        public List<CancellationToken> CancellationTokens { get; } = [];

        public Task<ImageSavePreflightResult> ValidateAsync(
            ImageSaveRequest request,
            CancellationToken cancellationToken)
        {
            Calls.Add(request);
            CancellationTokens.Add(cancellationToken);
            return validate(request, cancellationToken);
        }

        public Task<ImageSavePreflightResult> ValidateContentAsync(
            ImageSaveRequest request,
            string imageFilePath,
            ImageSourceKind sourceKind,
            CancellationToken cancellationToken)
        {
            throw new NotSupportedException(
                "Content validation is outside concert planning tests.");
        }
    }

    private sealed class EmptyNfoSaveOrchestrator : INfoSaveOrchestrator
    {
        public int SaveCallCount { get; private set; }

        public Task<NfoSaveBatchResult> SaveAsync(
            NfoSavePlan plan,
            CancellationToken cancellationToken)
        {
            SaveCallCount++;
            return Task.FromResult(
                NfoSaveBatchResult.Create(plan.PlanId, attemptNumber: 1, []));
        }

        public Task<NfoSaveBatchResult> RetryAsync(
            NfoSavePlan originalPlan,
            NfoSaveBatchResult previousResult,
            NfoSaveRetryRequest retryRequest,
            CancellationToken cancellationToken)
        {
            throw new NotSupportedException("Retry is not used by this test.");
        }
    }

    private sealed class RejectingImageFileSaveService : IImageFileSaveService
    {
        public int SaveCallCount { get; private set; }

        public Task<ImageSaveResult> SaveAsync(
            ImageSaveRequest request,
            CancellationToken cancellationToken)
        {
            SaveCallCount++;
            throw new InvalidOperationException(
                "An empty plan must not execute an image save.");
        }
    }
}
