using System.Text;
using System.Xml.Linq;
using LiveNfoEditor.Core.Nfo;
using LiveNfoEditor.Infrastructure.Nfo;

namespace LiveNfoEditor.Infrastructure.Tests;

[Trait(TestTraits.TestType, TestTraits.Integration)]
public sealed class NfoSafeWriteIntegrationTests
{
    [Fact]
    public async Task ExistingTargetIsReplacedWithoutBackupOrMediaAccess()
    {
        using var directory = new TemporaryDirectory();
        string targetPath = directory.WriteUtf8File(
            "tvshow.nfo",
            "<tvshow><title>Old</title></tvshow>");
        string mediaPath = directory.CreateEmptyFile("Concert.mkv");
        string streamPath = directory.CreateEmptyFile("Concert Bonus.strm");
        DateTime mediaWriteTime = File.GetLastWriteTimeUtc(mediaPath);
        DateTime streamWriteTime = File.GetLastWriteTimeUtc(streamPath);
        (NfoDocumentService documentService, NfoFileSaveService saveService, _) =
            CreateServices();
        NfoDocumentLoadResult<ShowNfoMetadata> loaded =
            await documentService.LoadShowAsync(
                targetPath,
                TestContext.Current.CancellationToken);
        var update = new ShowNfoUpdate(
            NfoFieldEdit.Set("New"),
            NfoFieldEdit.Set(2025),
            NfoFieldEdit.Unchanged<string>());
        NfoDocumentChangeResult candidate =
            await documentService.CreateShowUpdateCandidateAsync(
                targetPath,
                update,
                TestContext.Current.CancellationToken);

        await using (var mediaLock = new FileStream(
            mediaPath,
            FileMode.Open,
            FileAccess.ReadWrite,
            FileShare.None))
        await using (var streamLock = new FileStream(
            streamPath,
            FileMode.Open,
            FileAccess.ReadWrite,
            FileShare.None))
        {
            NfoSaveResult result = await saveService.SaveAsync(
                CreateRequest(
                    directory.RootPath,
                    targetPath,
                    NfoDocumentKind.Show,
                    candidate,
                    Assert.IsType<NfoFileSnapshot>(loaded.Snapshot)),
                TestContext.Current.CancellationToken);

            Assert.Equal(NfoSaveStatus.Saved, result.Status);
            Assert.Equal(NfoTargetWriteOutcome.Replaced, result.TargetWriteOutcome);
        }

        XDocument saved = XDocument.Load(targetPath);
        Assert.Equal("New", saved.Root?.Element("title")?.Value);
        Assert.Equal("2025", saved.Root?.Element("year")?.Value);
        Assert.Equal(0, new FileInfo(mediaPath).Length);
        Assert.Equal(0, new FileInfo(streamPath).Length);
        Assert.Equal(mediaWriteTime, File.GetLastWriteTimeUtc(mediaPath));
        Assert.Equal(streamWriteTime, File.GetLastWriteTimeUtc(streamPath));
        AssertNoTemporaryOrBackupFiles(directory.RootPath);
    }

    [Fact]
    public async Task MissingTargetIsMovedIntoPlaceWithoutBackup()
    {
        using var directory = new TemporaryDirectory();
        string targetPath = Path.Combine(directory.RootPath, "tvshow.nfo");
        (NfoDocumentService documentService, NfoFileSaveService saveService, _) =
            CreateServices();
        NfoDocumentLoadResult<ShowNfoMetadata> loaded =
            await documentService.LoadShowAsync(
                targetPath,
                TestContext.Current.CancellationToken);
        NfoDocumentChangeResult candidate = documentService.CreateShowCandidate(
            new ShowNfoMetadata("Created", 2025, "Plot"));

        NfoSaveResult result = await saveService.SaveAsync(
            CreateRequest(
                directory.RootPath,
                targetPath,
                NfoDocumentKind.Show,
                candidate,
                Assert.IsType<NfoFileSnapshot>(loaded.Snapshot)),
            TestContext.Current.CancellationToken);

        Assert.Equal(NfoSaveStatus.Saved, result.Status);
        Assert.Equal(NfoTargetWriteOutcome.Moved, result.TargetWriteOutcome);
        Assert.True(File.Exists(targetPath));
        Assert.Equal("Created", XDocument.Load(targetPath).Root?.Element("title")?.Value);
        AssertNoTemporaryOrBackupFiles(directory.RootPath);
    }

    [Fact]
    public async Task SameLengthAndTimestampExternalReplacementIsDetectedByHash()
    {
        using var directory = new TemporaryDirectory();
        const string original = "<tvshow><title>AAAA</title></tvshow>";
        const string external = "<tvshow><title>BBBB</title></tvshow>";
        string targetPath = directory.WriteUtf8File("tvshow.nfo", original);
        DateTime timestamp = File.GetLastWriteTimeUtc(targetPath);
        (NfoDocumentService documentService, NfoFileSaveService saveService, _) =
            CreateServices();
        NfoDocumentLoadResult<ShowNfoMetadata> loaded =
            await documentService.LoadShowAsync(
                targetPath,
                TestContext.Current.CancellationToken);
        var update = new ShowNfoUpdate(
            NfoFieldEdit.Set("Edited"),
            NfoFieldEdit.Unchanged<int>(),
            NfoFieldEdit.Unchanged<string>());
        NfoDocumentChangeResult candidate =
            await documentService.CreateShowUpdateCandidateAsync(
                targetPath,
                update,
                TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(
            targetPath,
            external,
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
            TestContext.Current.CancellationToken);
        File.SetLastWriteTimeUtc(targetPath, timestamp);

        NfoSaveResult result = await saveService.SaveAsync(
            CreateRequest(
                directory.RootPath,
                targetPath,
                NfoDocumentKind.Show,
                candidate,
                Assert.IsType<NfoFileSnapshot>(loaded.Snapshot)),
            TestContext.Current.CancellationToken);

        Assert.Equal(NfoSaveStatus.Conflict, result.Status);
        Assert.Equal(NfoFileConflictStatus.ContentChanged, result.ConflictStatus);
        Assert.Equal(external, await File.ReadAllTextAsync(
            targetPath,
            TestContext.Current.CancellationToken));
        AssertNoTemporaryOrBackupFiles(directory.RootPath);
    }

    [Fact]
    public async Task DeletedTargetIsReportedAsConflict()
    {
        using var directory = new TemporaryDirectory();
        string targetPath = directory.WriteUtf8File(
            "tvshow.nfo",
            "<tvshow><title>Old</title></tvshow>");
        (NfoDocumentService documentService, NfoFileSaveService saveService, _) =
            CreateServices();
        NfoDocumentLoadResult<ShowNfoMetadata> loaded =
            await documentService.LoadShowAsync(
                targetPath,
                TestContext.Current.CancellationToken);
        NfoDocumentChangeResult candidate =
            await documentService.CreateShowUpdateCandidateAsync(
                targetPath,
                new ShowNfoUpdate(
                    NfoFieldEdit.Set("New"),
                    NfoFieldEdit.Unchanged<int>(),
                    NfoFieldEdit.Unchanged<string>()),
                TestContext.Current.CancellationToken);
        File.Delete(targetPath);

        NfoSaveResult result = await saveService.SaveAsync(
            CreateRequest(
                directory.RootPath,
                targetPath,
                NfoDocumentKind.Show,
                candidate,
                Assert.IsType<NfoFileSnapshot>(loaded.Snapshot)),
            TestContext.Current.CancellationToken);

        Assert.Equal(NfoSaveStatus.Conflict, result.Status);
        Assert.Equal(NfoFileConflictStatus.TargetDeleted, result.ConflictStatus);
        Assert.False(File.Exists(targetPath));
    }

    [Fact]
    public async Task ExclusiveTargetLockIsMappedWithoutTemporaryWrite()
    {
        using var directory = new TemporaryDirectory();
        string targetPath = directory.WriteUtf8File(
            "tvshow.nfo",
            "<tvshow><title>Old</title></tvshow>");
        (NfoDocumentService documentService, NfoFileSaveService saveService, _) =
            CreateServices();
        NfoDocumentLoadResult<ShowNfoMetadata> loaded =
            await documentService.LoadShowAsync(
                targetPath,
                TestContext.Current.CancellationToken);
        NfoDocumentChangeResult candidate =
            await documentService.CreateShowUpdateCandidateAsync(
                targetPath,
                new ShowNfoUpdate(
                    NfoFieldEdit.Set("New"),
                    NfoFieldEdit.Unchanged<int>(),
                    NfoFieldEdit.Unchanged<string>()),
                TestContext.Current.CancellationToken);

        await using var targetLock = new FileStream(
            targetPath,
            FileMode.Open,
            FileAccess.ReadWrite,
            FileShare.None);
        NfoSaveResult result = await saveService.SaveAsync(
            CreateRequest(
                directory.RootPath,
                targetPath,
                NfoDocumentKind.Show,
                candidate,
                Assert.IsType<NfoFileSnapshot>(loaded.Snapshot)),
            TestContext.Current.CancellationToken);

        Assert.Equal(NfoSaveStatus.AccessFailed, result.Status);
        AssertNoTemporaryOrBackupFiles(directory.RootPath);
    }

    [Fact]
    public async Task ReadOnlyTargetReportsReplaceFailureAndCleansTemporaryFile()
    {
        using var directory = new TemporaryDirectory();
        string targetPath = directory.WriteUtf8File(
            "tvshow.nfo",
            "<tvshow><title>Old</title></tvshow>");
        (NfoDocumentService documentService, NfoFileSaveService saveService, _) =
            CreateServices();
        NfoDocumentLoadResult<ShowNfoMetadata> loaded =
            await documentService.LoadShowAsync(
                targetPath,
                TestContext.Current.CancellationToken);
        NfoDocumentChangeResult candidate =
            await documentService.CreateShowUpdateCandidateAsync(
                targetPath,
                new ShowNfoUpdate(
                    NfoFieldEdit.Set("New"),
                    NfoFieldEdit.Unchanged<int>(),
                    NfoFieldEdit.Unchanged<string>()),
                TestContext.Current.CancellationToken);
        File.SetAttributes(targetPath, FileAttributes.ReadOnly);

        try
        {
            NfoSaveResult result = await saveService.SaveAsync(
                CreateRequest(
                    directory.RootPath,
                    targetPath,
                    NfoDocumentKind.Show,
                    candidate,
                    Assert.IsType<NfoFileSnapshot>(loaded.Snapshot)),
                TestContext.Current.CancellationToken);

            Assert.Equal(NfoSaveStatus.ReplaceFailed, result.Status);
            Assert.Equal(NfoTargetWriteOutcome.Unknown, result.TargetWriteOutcome);
            Assert.Equal(NfoTemporaryFileCleanupStatus.Succeeded, result.CleanupStatus);
        }
        finally
        {
            File.SetAttributes(targetPath, FileAttributes.Normal);
        }

        Assert.Equal("Old", XDocument.Load(targetPath).Root?.Element("title")?.Value);
        AssertNoTemporaryOrBackupFiles(directory.RootPath);
    }

    [Fact]
    public async Task MissingDirectoryReportsTemporaryCreateFailure()
    {
        using var directory = new TemporaryDirectory();
        string targetPath = Path.Combine(directory.RootPath, "tvshow.nfo");
        (NfoDocumentService documentService, NfoFileSaveService saveService, _) =
            CreateServices();
        NfoDocumentLoadResult<ShowNfoMetadata> loaded =
            await documentService.LoadShowAsync(
                targetPath,
                TestContext.Current.CancellationToken);
        NfoDocumentChangeResult candidate = documentService.CreateShowCandidate(
            new ShowNfoMetadata("Created", 2025, null));
        Directory.Delete(directory.RootPath);

        NfoSaveResult result = await saveService.SaveAsync(
            CreateRequest(
                directory.RootPath,
                targetPath,
                NfoDocumentKind.Show,
                candidate,
                Assert.IsType<NfoFileSnapshot>(loaded.Snapshot)),
            TestContext.Current.CancellationToken);

        Assert.Equal(NfoSaveStatus.TemporaryFileCreateFailed, result.Status);
        Assert.Equal(NfoTargetState.Missing, result.OriginalTargetState);
        Assert.Equal(NfoTemporaryFileCleanupStatus.NotRequired, result.CleanupStatus);
    }

    [Fact]
    public async Task ExplicitRebuildChangesOnlySelectedMalformedNfo()
    {
        using var directory = new TemporaryDirectory();
        string targetPath = directory.WriteUtf8File("broken.nfo", "<tvshow>");
        string neighborPath = directory.WriteUtf8File(
            "neighbor.nfo",
            "<episodedetails><title>Keep</title><season>1</season>" +
            "<episode>2</episode></episodedetails>");
        byte[] neighborBefore = await File.ReadAllBytesAsync(
            neighborPath,
            TestContext.Current.CancellationToken);
        (NfoDocumentService documentService, _, NfoRebuildService rebuildService) =
            CreateServices();
        NfoDocumentLoadResult<ShowNfoMetadata> loaded =
            await documentService.LoadShowAsync(
                targetPath,
                TestContext.Current.CancellationToken);
        Assert.Equal(NfoDocumentLoadStatus.MalformedXml, loaded.Status);

        NfoSaveResult result = await rebuildService.RebuildShowAsync(
            directory.RootPath,
            targetPath,
            new ShowNfoMetadata("Rebuilt", 2025, "Plot"),
            Assert.IsType<NfoFileSnapshot>(loaded.Snapshot),
            NfoSaveConflictResolution.CheckForConflict,
            TestContext.Current.CancellationToken);

        Assert.Equal(NfoSaveStatus.Saved, result.Status);
        Assert.Equal("Rebuilt", XDocument.Load(targetPath).Root?.Element("title")?.Value);
        Assert.Equal(
            neighborBefore,
            await File.ReadAllBytesAsync(
                neighborPath,
                TestContext.Current.CancellationToken));
        AssertNoTemporaryOrBackupFiles(directory.RootPath);
    }

    [Fact]
    public async Task ExplicitRebuildStillValidatesMetadataBeforeWriting()
    {
        using var directory = new TemporaryDirectory();
        string targetPath = directory.WriteUtf8File("broken.nfo", "<tvshow>");
        byte[] original = await File.ReadAllBytesAsync(
            targetPath,
            TestContext.Current.CancellationToken);
        (NfoDocumentService documentService, _, NfoRebuildService rebuildService) =
            CreateServices();
        NfoDocumentLoadResult<ShowNfoMetadata> loaded =
            await documentService.LoadShowAsync(
                targetPath,
                TestContext.Current.CancellationToken);

        NfoSaveResult result = await rebuildService.RebuildShowAsync(
            directory.RootPath,
            targetPath,
            new ShowNfoMetadata(" ", 2025, null),
            Assert.IsType<NfoFileSnapshot>(loaded.Snapshot),
            NfoSaveConflictResolution.ForceOverwrite,
            TestContext.Current.CancellationToken);

        Assert.Equal(NfoSaveStatus.InvalidCandidate, result.Status);
        Assert.Equal(
            original,
            await File.ReadAllBytesAsync(
                targetPath,
                TestContext.Current.CancellationToken));
        AssertNoTemporaryOrBackupFiles(directory.RootPath);
    }

    private static (
        NfoDocumentService DocumentService,
        NfoFileSaveService SaveService,
        NfoRebuildService RebuildService) CreateServices()
    {
        var fileSystem = new SystemNfoFileSystem();
        var documentService = new NfoDocumentService(fileSystem);
        var detector = new NfoFileConflictDetector(
            fileSystem,
            new SystemNfoFileMetadataProvider());
        var saveService = new NfoFileSaveService(
            new NfoSaveRequestValidator(documentService),
            detector,
            new SystemNfoFileWriteOperations());
        return (
            documentService,
            saveService,
            new NfoRebuildService(documentService, saveService));
    }

    private static NfoSaveRequest CreateRequest(
        string rootPath,
        string targetPath,
        NfoDocumentKind documentKind,
        NfoDocumentChangeResult candidate,
        NfoFileSnapshot expectedSnapshot)
    {
        return new NfoSaveRequest(
            rootPath,
            targetPath,
            documentKind,
            candidate,
            expectedSnapshot);
    }

    private static void AssertNoTemporaryOrBackupFiles(string directoryPath)
    {
        string[] entries = Directory.GetFileSystemEntries(directoryPath);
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

        public string WriteUtf8File(string fileName, string content)
        {
            string path = Path.Combine(RootPath, fileName);
            File.WriteAllText(
                path,
                content,
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            return path;
        }

        public string CreateEmptyFile(string fileName)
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
                foreach (string filePath in Directory.GetFiles(RootPath))
                {
                    File.SetAttributes(filePath, FileAttributes.Normal);
                }

                Directory.Delete(RootPath, recursive: true);
            }
        }
    }
}
