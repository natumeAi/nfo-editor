using System.Text;
using System.Xml.Linq;
using LiveNfoEditor.Core.Images;
using LiveNfoEditor.Core.Nfo;
using LiveNfoEditor.Core.Saving;
using LiveNfoEditor.Infrastructure.Images;
using LiveNfoEditor.Infrastructure.Nfo;

namespace LiveNfoEditor.Infrastructure.Tests;

[Trait(TestTraits.TestType, TestTraits.Integration)]
public sealed class ConcertSaveIntegrationTests
{
    [Fact]
    public async Task InvalidImagePreflightPreventsEarlierNfoWrite()
    {
        using var directory = new TemporaryImageDirectory();
        string showPath = WriteUtf8(
            directory.GetPath("tvshow.nfo"),
            "<tvshow><title>Old show</title></tvshow>");
        string posterSource = directory.GetPath("selected-poster.bin");
        ArtificialImageFiles.Write(posterSource, ImageActualFormat.Jpeg);
        Services services = CreateServices();
        ImageSessionState imageSession = await CreateImageSessionAsync(
            services.ImageAssetService,
            directory.RootPath,
            posterSource,
            fanartSource: null);
        File.WriteAllText(posterSource, "not an image", Encoding.UTF8);
        ConcertSavePlan plan = await CreatePlanAsync(
            services,
            directory.RootPath,
            showPath,
            imageSession);

        ConcertSaveBatchResult result = await services.Orchestrator.SaveAsync(
            plan,
            TestContext.Current.CancellationToken);

        Assert.False(plan.CanExecute);
        Assert.Equal(ConcertSaveBatchStatus.Failed, result.Status);
        Assert.Contains(
            result.Problems,
            static problem =>
                problem.Code == ConcertSaveProblemCode.InvalidImageRequest
                && problem.ItemKey == new ConcertSaveItemKey(
                    ConcertSaveItemKind.Poster));
        Assert.Equal("Old show", ReadTitle(showPath));
        Assert.False(File.Exists(directory.GetPath("poster.jpg")));
        AssertNoTemporaryOrBackup(directory.RootPath);
    }

    [Fact]
    public async Task NfoAndImagesSaveTogetherWithoutMediaAccess()
    {
        using var directory = new TemporaryImageDirectory();
        string showPath = WriteUtf8(
            directory.GetPath("tvshow.nfo"),
            "<tvshow><title>Old show</title></tvshow>");
        string episodePath = WriteUtf8(
            directory.GetPath("Concert DAY1 PART1.nfo"),
            "<episodedetails><title>Old episode</title>" +
            "<season>1</season><episode>1</episode></episodedetails>");
        string mediaPath = CreateEmpty(
            directory.GetPath("Concert DAY1 PART1.mkv"));
        string streamPath = CreateEmpty(
            directory.GetPath("Concert DAY1 PART2.strm"));
        DateTime mediaTimestamp = File.GetLastWriteTimeUtc(mediaPath);
        DateTime streamTimestamp = File.GetLastWriteTimeUtc(streamPath);
        string posterSource = directory.GetPath("selected-poster.bin");
        string fanartSource = directory.GetPath("selected-fanart.bin");
        ArtificialImageFiles.Write(posterSource, ImageActualFormat.Jpeg);
        ArtificialImageFiles.Write(fanartSource, ImageActualFormat.Png);
        byte[] posterBytes = File.ReadAllBytes(posterSource);
        byte[] fanartBytes = File.ReadAllBytes(fanartSource);
        Services services = CreateServices();
        ImageSessionState imageSession = await CreateImageSessionAsync(
            services.ImageAssetService,
            directory.RootPath,
            posterSource,
            fanartSource);
        ConcertSavePlan plan = await CreatePlanAsync(
            services,
            directory.RootPath,
            showPath,
            imageSession,
            episodePath);

        await using (FileStream mediaLock = OpenExclusive(mediaPath))
        await using (FileStream streamLock = OpenExclusive(streamPath))
        {
            ConcertSaveBatchResult result = await services.Orchestrator.SaveAsync(
                plan,
                TestContext.Current.CancellationToken);

            Assert.Equal(ConcertSaveBatchStatus.Succeeded, result.Status);
            Assert.Equal(
                [
                    ConcertSaveItemKind.ShowNfo,
                    ConcertSaveItemKind.EpisodeNfo,
                    ConcertSaveItemKind.Poster,
                    ConcertSaveItemKind.Fanart,
                ],
                result.Items.Select(static item => item.Kind));
        }

        Assert.Equal("New show", ReadTitle(showPath));
        Assert.Equal("New episode", ReadTitle(episodePath));
        Assert.Equal(posterBytes, File.ReadAllBytes(directory.GetPath("poster.jpg")));
        Assert.Equal(fanartBytes, File.ReadAllBytes(directory.GetPath("fanart.png")));
        Assert.Equal(0, new FileInfo(mediaPath).Length);
        Assert.Equal(0, new FileInfo(streamPath).Length);
        Assert.Equal(mediaTimestamp, File.GetLastWriteTimeUtc(mediaPath));
        Assert.Equal(streamTimestamp, File.GetLastWriteTimeUtc(streamPath));
        AssertNoTemporaryOrBackup(directory.RootPath);
    }

    [Fact]
    public async Task ImageConflictRetrySkipsSuccessfulNfoAndUsesExplicitForce()
    {
        using var directory = new TemporaryImageDirectory();
        string showPath = WriteUtf8(
            directory.GetPath("tvshow.nfo"),
            "<tvshow><title>Old show</title></tvshow>");
        string mediaPath = CreateEmpty(directory.GetPath("opaque.mkv"));
        string streamPath = CreateEmpty(directory.GetPath("opaque.strm"));
        string posterSource = directory.GetPath("selected-poster.bin");
        string fanartSource = directory.GetPath("selected-fanart.bin");
        ArtificialImageFiles.Write(posterSource, ImageActualFormat.Jpeg);
        ArtificialImageFiles.Write(fanartSource, ImageActualFormat.Png);
        byte[] posterBytes = File.ReadAllBytes(posterSource);
        Services services = CreateServices();
        ImageSessionState imageSession = await CreateImageSessionAsync(
            services.ImageAssetService,
            directory.RootPath,
            posterSource,
            fanartSource);
        ConcertSavePlan plan = await CreatePlanAsync(
            services,
            directory.RootPath,
            showPath,
            imageSession);
        ArtificialImageFiles.Write(
            directory.GetPath("poster.jpg"),
            ImageActualFormat.Jpeg,
            pixelWidth: 5,
            pixelHeight: 5);

        ConcertSaveBatchResult first;
        await using (FileStream mediaLock = OpenExclusive(mediaPath))
        await using (FileStream streamLock = OpenExclusive(streamPath))
        {
            first = await services.Orchestrator.SaveAsync(
                plan,
                TestContext.Current.CancellationToken);
        }

        Assert.Equal(ConcertSaveBatchStatus.PartiallySucceeded, first.Status);
        Assert.Equal(
            [
                ConcertSaveItemExecutionStatus.Succeeded,
                ConcertSaveItemExecutionStatus.Conflict,
                ConcertSaveItemExecutionStatus.NotAttempted,
            ],
            first.Items.Select(static item => item.Status));
        Assert.Equal("New show", ReadTitle(showPath));
        Assert.False(File.Exists(directory.GetPath("fanart.png")));

        ConcertSaveItemKey posterKey = new(ConcertSaveItemKind.Poster);
        ConcertSaveItemKey fanartKey = new(ConcertSaveItemKind.Fanart);
        var retry = new ConcertSaveRetryRequest(
            [posterKey, fanartKey],
            [posterKey]);
        await using (FileStream showLock = OpenExclusive(showPath))
        await using (FileStream mediaLock = OpenExclusive(mediaPath))
        await using (FileStream streamLock = OpenExclusive(streamPath))
        {
            ConcertSaveBatchResult retried = await services.Orchestrator.RetryAsync(
                plan,
                first,
                retry,
                TestContext.Current.CancellationToken);

            Assert.Equal(ConcertSaveBatchStatus.Succeeded, retried.Status);
            Assert.Equal(2, retried.AttemptNumber);
        }

        Assert.Equal("New show", ReadTitle(showPath));
        Assert.Equal(posterBytes, File.ReadAllBytes(directory.GetPath("poster.jpg")));
        Assert.True(File.Exists(directory.GetPath("fanart.png")));
        Assert.Equal(0, new FileInfo(mediaPath).Length);
        Assert.Equal(0, new FileInfo(streamPath).Length);
        AssertNoTemporaryOrBackup(directory.RootPath);
    }

    private static Services CreateServices()
    {
        var nfoFileSystem = new SystemNfoFileSystem();
        var nfoDocumentService = new NfoDocumentService(nfoFileSystem);
        var nfoRequestValidator = new NfoSaveRequestValidator(nfoDocumentService);
        var nfoProblemMapper = new NfoSaveProblemMapper();
        var nfoConflictDetector = new NfoFileConflictDetector(
            nfoFileSystem,
            new SystemNfoFileMetadataProvider());
        var nfoFileSaveService = new NfoFileSaveService(
            nfoRequestValidator,
            nfoConflictDetector,
            new SystemNfoFileWriteOperations());
        var nfoPlanService = new NfoSavePlanService(
            nfoRequestValidator,
            nfoProblemMapper);
        var nfoOrchestrator = new NfoSaveOrchestrator(
            nfoFileSaveService,
            nfoProblemMapper);

        var imageReadOperations = new SystemImageFileReadOperations();
        var imageAssetService = new ImageAssetService();
        var imageRequestValidator = new ImageSaveRequestValidator(
            imageAssetService);
        var imageFileSaveService = new ImageFileSaveService(
            imageRequestValidator,
            new ImageFileConflictDetector(imageReadOperations),
            new SystemImageFileWriteOperations());
        var planService = new ConcertSavePlanService(
            nfoPlanService,
            new ImageSavePlanService(),
            imageRequestValidator);
        var orchestrator = new ConcertSaveOrchestrator(
            nfoOrchestrator,
            imageFileSaveService);
        return new Services(
            nfoDocumentService,
            imageAssetService,
            planService,
            orchestrator);
    }

    private static async Task<ConcertSavePlan> CreatePlanAsync(
        Services services,
        string rootPath,
        string showPath,
        ImageSessionState imageSession,
        string? episodePath = null)
    {
        NfoDocumentLoadResult<ShowNfoMetadata> showLoad =
            await services.NfoDocumentService.LoadShowAsync(
                showPath,
                TestContext.Current.CancellationToken);
        NfoDocumentChangeResult showCandidate =
            await services.NfoDocumentService.CreateShowUpdateCandidateAsync(
                showPath,
                new ShowNfoUpdate(
                    NfoFieldEdit.Set("New show"),
                    NfoFieldEdit.Unchanged<int>(),
                    NfoFieldEdit.Unchanged<string>()),
                TestContext.Current.CancellationToken);
        NfoSaveTargetCandidate[] episodes = episodePath is null
            ? []
            : [await CreateEpisodeTargetAsync(services, episodePath)];
        return await services.PlanService.CreatePlanAsync(
            rootPath,
            new NfoSaveTargetCandidate(
                showPath,
                showCandidate,
                showLoad.Snapshot),
            episodes,
            [],
            imageSession,
            cancellationToken: TestContext.Current.CancellationToken);
    }

    private static async Task<NfoSaveTargetCandidate> CreateEpisodeTargetAsync(
        Services services,
        string episodePath)
    {
        NfoDocumentLoadResult<EpisodeNfoMetadata> load =
            await services.NfoDocumentService.LoadEpisodeAsync(
                episodePath,
                TestContext.Current.CancellationToken);
        NfoDocumentChangeResult candidate =
            await services.NfoDocumentService.CreateEpisodeUpdateCandidateAsync(
                episodePath,
                new EpisodeNfoUpdate(
                    NfoFieldEdit.Set("New episode"),
                    NfoFieldEdit.Unchanged<DateOnly>(),
                    NfoFieldEdit.Unchanged<int>(),
                    NfoFieldEdit.Unchanged<int>()),
                TestContext.Current.CancellationToken);
        return new NfoSaveTargetCandidate(episodePath, candidate, load.Snapshot);
    }

    private static async Task<ImageSessionState> CreateImageSessionAsync(
        IImageAssetService imageAssetService,
        string rootPath,
        string posterSource,
        string? fanartSource)
    {
        ImageEditState poster = await CreateImageEditStateAsync(
            imageAssetService,
            rootPath,
            posterSource,
            ImageAssetPurpose.Poster);
        ImageEditState fanart = fanartSource is null
            ? new ImageEditState(ImageAssetPurpose.Fanart, [])
            : await CreateImageEditStateAsync(
                imageAssetService,
                rootPath,
                fanartSource,
                ImageAssetPurpose.Fanart);
        return new ImageSessionState(poster, fanart);
    }

    private static async Task<ImageEditState> CreateImageEditStateAsync(
        IImageAssetService imageAssetService,
        string rootPath,
        string sourcePath,
        ImageAssetPurpose purpose)
    {
        ImageInspectionResult inspection = await imageAssetService.InspectAsync(
            new ImageReadRequest(
                rootPath,
                sourcePath,
                purpose,
                ImageSourceKind.ExplicitUserSelection),
            TestContext.Current.CancellationToken);
        Assert.True(inspection.IsSuccess);
        return new ImageEditState(
            purpose,
            [],
            ImageEditIntent.Replace(
                new ImageReplacementSource(sourcePath, inspection)));
    }

    private static string WriteUtf8(string path, string content)
    {
        File.WriteAllText(
            path,
            content,
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        return path;
    }

    private static string CreateEmpty(string path)
    {
        using (File.Create(path))
        {
        }

        return path;
    }

    private static FileStream OpenExclusive(string path)
    {
        return new FileStream(
            path,
            FileMode.Open,
            FileAccess.ReadWrite,
            FileShare.None);
    }

    private static string? ReadTitle(string path)
    {
        return XDocument.Load(path).Root?.Element("title")?.Value;
    }

    private static void AssertNoTemporaryOrBackup(string rootPath)
    {
        string[] entries = Directory.GetFileSystemEntries(rootPath);
        Assert.DoesNotContain(
            entries,
            static path => Path.GetFileName(path).StartsWith(
                ".live-nfo-editor-",
                StringComparison.Ordinal));
        Assert.DoesNotContain(
            entries,
            static path => string.Equals(
                Path.GetExtension(path),
                ".bak",
                StringComparison.OrdinalIgnoreCase));
    }

    private sealed record Services(
        NfoDocumentService NfoDocumentService,
        IImageAssetService ImageAssetService,
        ConcertSavePlanService PlanService,
        ConcertSaveOrchestrator Orchestrator);
}
