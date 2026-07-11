using System.Text;
using System.Xml.Linq;
using LiveNfoEditor.Core.Nfo;
using LiveNfoEditor.Core.Saving;
using LiveNfoEditor.Infrastructure.Nfo;

namespace LiveNfoEditor.Infrastructure.Tests;

[Trait(TestTraits.TestType, TestTraits.Integration)]
public sealed class NfoSaveOrchestratorIntegrationTests
{
    [Fact]
    public async Task InvalidLaterCandidatePreventsAnyEarlierWrite()
    {
        using var directory = new TemporaryDirectory();
        string showPath = directory.WriteUtf8(
            "tvshow.nfo",
            "<tvshow><title>Old show</title></tvshow>");
        string episodePath = Path.Combine(directory.RootPath, "episode.nfo");
        Services services = CreateServices();
        NfoDocumentLoadResult<ShowNfoMetadata> showLoad =
            await services.DocumentService.LoadShowAsync(
                showPath,
                TestContext.Current.CancellationToken);
        NfoDocumentChangeResult showCandidate =
            await services.DocumentService.CreateShowUpdateCandidateAsync(
                showPath,
                new ShowNfoUpdate(
                    NfoFieldEdit.Set("Must not be written"),
                    NfoFieldEdit.Unchanged<int>(),
                    NfoFieldEdit.Unchanged<string>()),
                TestContext.Current.CancellationToken);
        NfoDocumentChangeResult invalidEpisode = NfoDocumentChangeResult.CreateSuccess(
            NfoDocumentChangeStatus.Created,
            Encoding.UTF8.GetBytes("<tvshow><title>Wrong root</title></tvshow>"),
            new NfoDocumentFormat(
                NfoTextEncoding.Utf8,
                HasByteOrderMark: false,
                NfoNewLineStyle.None),
            sourceSnapshot: NfoFileSnapshot.Missing);
        NfoSavePlan plan = services.PlanService.CreatePlan(
            directory.RootPath,
            new NfoSaveTargetCandidate(
                showPath,
                showCandidate,
                showLoad.Snapshot),
            [
                new NfoSaveTargetCandidate(
                    episodePath,
                    invalidEpisode,
                    NfoFileSnapshot.Missing),
            ],
            []);

        NfoSaveBatchResult result = await services.Orchestrator.SaveAsync(
            plan,
            TestContext.Current.CancellationToken);

        Assert.False(plan.CanExecute);
        Assert.Equal(NfoSaveBatchStatus.Failed, result.Status);
        Assert.Equal(
            NfoSaveItemExecutionStatus.NotAttempted,
            Assert.Single(result.Items).Status);
        Assert.Empty(Assert.Single(result.Items[0].Problems).RecoveryActions);
        Assert.Contains(
            result.Problems,
            problem => problem.Code == NfoSaveProblemCode.UnexpectedRootElement);
        Assert.Equal("Old show", ReadTitle(showPath));
        Assert.False(File.Exists(episodePath));
        AssertNoTemporaryOrBackup(directory.RootPath);
    }

    [Fact]
    public async Task ShowAndMultipleEpisodesSaveSuccessfullyWithoutMediaAccess()
    {
        using var directory = new TemporaryDirectory();
        string showPath = directory.WriteUtf8(
            "tvshow.nfo",
            "<tvshow><title>Old show</title></tvshow>");
        string firstEpisodePath = directory.WriteUtf8(
            "Concert DAY1 PART1.nfo",
            "<episodedetails><title>Old one</title><season>1</season>" +
            "<episode>1</episode></episodedetails>");
        string secondEpisodePath = Path.Combine(
            directory.RootPath,
            "Concert DAY1 PART2.nfo");
        string mediaPath = directory.CreateEmpty("Concert DAY1 PART1.mkv");
        string streamPath = directory.CreateEmpty("Concert DAY1 PART2.strm");
        DateTime mediaTimestamp = File.GetLastWriteTimeUtc(mediaPath);
        DateTime streamTimestamp = File.GetLastWriteTimeUtc(streamPath);
        Services services = CreateServices();
        NfoSavePlan plan = await CreatePlanAsync(
            services,
            directory.RootPath,
            showPath,
            firstEpisodePath,
            secondEpisodePath);

        await using (var mediaLock = OpenExclusive(mediaPath))
        await using (var streamLock = OpenExclusive(streamPath))
        {
            NfoSaveBatchResult result = await services.Orchestrator.SaveAsync(
                plan,
                TestContext.Current.CancellationToken);

            Assert.Equal(NfoSaveBatchStatus.Succeeded, result.Status);
            Assert.Equal(3, result.Items.Count);
            Assert.All(
                result.Items,
                item => Assert.Equal(
                    NfoSaveItemExecutionStatus.Succeeded,
                    item.Status));
        }

        Assert.Equal("New show", ReadTitle(showPath));
        Assert.Equal("New one", ReadTitle(firstEpisodePath));
        Assert.Equal("New two", ReadTitle(secondEpisodePath));
        Assert.Equal(0, new FileInfo(mediaPath).Length);
        Assert.Equal(0, new FileInfo(streamPath).Length);
        Assert.Equal(mediaTimestamp, File.GetLastWriteTimeUtc(mediaPath));
        Assert.Equal(streamTimestamp, File.GetLastWriteTimeUtc(streamPath));
        AssertNoTemporaryOrBackup(directory.RootPath);
    }

    [Fact]
    public async Task PartialFailureRetrySkipsPreviouslySuccessfulShow()
    {
        using var directory = new TemporaryDirectory();
        string showPath = directory.WriteUtf8(
            "tvshow.nfo",
            "<tvshow><title>Old show</title></tvshow>");
        string firstEpisodePath = directory.WriteUtf8(
            "Concert DAY1 PART1.nfo",
            "<episodedetails><title>Old one</title><season>1</season>" +
            "<episode>1</episode></episodedetails>");
        string secondEpisodePath = Path.Combine(
            directory.RootPath,
            "Concert DAY1 PART2.nfo");
        Services services = CreateServices();
        NfoSavePlan plan = await CreatePlanAsync(
            services,
            directory.RootPath,
            showPath,
            firstEpisodePath,
            secondEpisodePath);

        NfoSaveBatchResult firstResult;
        await using (FileStream episodeLock = OpenExclusive(firstEpisodePath))
        {
            firstResult = await services.Orchestrator.SaveAsync(
                plan,
                TestContext.Current.CancellationToken);
        }

        Assert.Equal(NfoSaveBatchStatus.PartiallySucceeded, firstResult.Status);
        Assert.Collection(
            firstResult.Items,
            item => Assert.Equal(NfoSaveItemExecutionStatus.Succeeded, item.Status),
            item =>
            {
                Assert.Equal(NfoSaveItemExecutionStatus.Failed, item.Status);
                Assert.Equal(NfoSaveStatus.AccessFailed, item.FileResult?.Status);
            },
            item => Assert.Equal(NfoSaveItemExecutionStatus.NotAttempted, item.Status));
        Assert.False(File.Exists(secondEpisodePath));

        var retryRequest = new NfoSaveRetryRequest(
            [
                new NfoSaveItemKey(NfoDocumentKind.Episode, 0),
                new NfoSaveItemKey(NfoDocumentKind.Episode, 1),
            ]);
        await using (FileStream showLock = OpenExclusive(showPath))
        {
            NfoSaveBatchResult retryResult = await services.Orchestrator.RetryAsync(
                plan,
                firstResult,
                retryRequest,
                TestContext.Current.CancellationToken);

            Assert.Equal(NfoSaveBatchStatus.Succeeded, retryResult.Status);
            Assert.Equal(2, retryResult.AttemptNumber);
            Assert.Same(firstResult.Items[0], retryResult.Items[0]);
            Assert.All(
                retryResult.Items,
                item => Assert.Equal(
                    NfoSaveItemExecutionStatus.Succeeded,
                    item.Status));
        }

        Assert.Equal("New show", ReadTitle(showPath));
        Assert.Equal("New one", ReadTitle(firstEpisodePath));
        Assert.Equal("New two", ReadTitle(secondEpisodePath));
        AssertNoTemporaryOrBackup(directory.RootPath);
    }

    private static async Task<NfoSavePlan> CreatePlanAsync(
        Services services,
        string rootPath,
        string showPath,
        string firstEpisodePath,
        string secondEpisodePath)
    {
        NfoDocumentLoadResult<ShowNfoMetadata> showLoad =
            await services.DocumentService.LoadShowAsync(
                showPath,
                TestContext.Current.CancellationToken);
        NfoDocumentLoadResult<EpisodeNfoMetadata> firstLoad =
            await services.DocumentService.LoadEpisodeAsync(
                firstEpisodePath,
                TestContext.Current.CancellationToken);
        NfoDocumentLoadResult<EpisodeNfoMetadata> secondLoad =
            await services.DocumentService.LoadEpisodeAsync(
                secondEpisodePath,
                TestContext.Current.CancellationToken);

        NfoDocumentChangeResult showCandidate =
            await services.DocumentService.CreateShowUpdateCandidateAsync(
                showPath,
                new ShowNfoUpdate(
                    NfoFieldEdit.Set("New show"),
                    NfoFieldEdit.Set(2025),
                    NfoFieldEdit.Unchanged<string>()),
                TestContext.Current.CancellationToken);
        NfoDocumentChangeResult firstCandidate =
            await services.DocumentService.CreateEpisodeUpdateCandidateAsync(
                firstEpisodePath,
                new EpisodeNfoUpdate(
                    NfoFieldEdit.Set("New one"),
                    NfoFieldEdit.Unchanged<DateOnly>(),
                    NfoFieldEdit.Unchanged<int>(),
                    NfoFieldEdit.Unchanged<int>()),
                TestContext.Current.CancellationToken);
        NfoDocumentChangeResult secondCandidate =
            services.DocumentService.CreateEpisodeCandidate(
                new EpisodeNfoMetadata(
                    "New two",
                    new DateOnly(2025, 5, 1),
                    SeasonNumber: 1,
                    EpisodeNumber: 2));

        return services.PlanService.CreatePlan(
            rootPath,
            new NfoSaveTargetCandidate(
                showPath,
                showCandidate,
                showLoad.Snapshot),
            [
                new NfoSaveTargetCandidate(
                    firstEpisodePath,
                    firstCandidate,
                    firstLoad.Snapshot),
                new NfoSaveTargetCandidate(
                    secondEpisodePath,
                    secondCandidate,
                    secondLoad.Snapshot),
            ],
            []);
    }

    private static Services CreateServices()
    {
        var fileSystem = new SystemNfoFileSystem();
        var documentService = new NfoDocumentService(fileSystem);
        var requestValidator = new NfoSaveRequestValidator(documentService);
        var mapper = new NfoSaveProblemMapper();
        var conflictDetector = new NfoFileConflictDetector(
            fileSystem,
            new SystemNfoFileMetadataProvider());
        var fileSaveService = new NfoFileSaveService(
            requestValidator,
            conflictDetector,
            new SystemNfoFileWriteOperations());
        return new Services(
            documentService,
            new NfoSavePlanService(requestValidator, mapper),
            new NfoSaveOrchestrator(fileSaveService, mapper));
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
        NfoDocumentService DocumentService,
        NfoSavePlanService PlanService,
        NfoSaveOrchestrator Orchestrator);

    private sealed class TemporaryDirectory : IDisposable
    {
        public TemporaryDirectory()
        {
            RootPath = Path.Combine(
                Path.GetTempPath(),
                "LiveNfoEditor.Tests",
                Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(RootPath);
        }

        public string RootPath { get; }

        public string WriteUtf8(string fileName, string content)
        {
            string path = Path.Combine(RootPath, fileName);
            File.WriteAllText(
                path,
                content,
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            return path;
        }

        public string CreateEmpty(string fileName)
        {
            string path = Path.Combine(RootPath, fileName);
            using (File.Create(path))
            {
            }

            return path;
        }

        public void Dispose()
        {
            if (Directory.Exists(RootPath))
            {
                Directory.Delete(RootPath, recursive: true);
            }
        }
    }
}
