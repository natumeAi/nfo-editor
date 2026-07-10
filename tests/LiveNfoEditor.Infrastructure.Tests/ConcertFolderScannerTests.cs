using LiveNfoEditor.Core.Models;
using LiveNfoEditor.Core.Parsing;
using LiveNfoEditor.Core.Scanning;
using LiveNfoEditor.Infrastructure.FileSystem;

namespace LiveNfoEditor.Infrastructure.Tests;

public sealed class ConcertFolderScannerTests
{
    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Integration)]
    public async Task ScanAsyncRecognizesSupportedExtensionsAtTheCurrentLevelOnly()
    {
        using var directory = new TemporaryDirectory();
        string[] supportedFileNames =
        [
            "Concert DAY1 PART1.mkv",
            "Concert DAY1 PART2.MKV",
            "Concert DAY1 PART3.MkV",
            "Concert DAY1 PART4.strm",
            "Concert DAY1 PART5.STRM",
            "Concert DAY1 PART6.StRm",
        ];
        string[] ignoredFileNames =
        [
            "Concert DAY1 PART7.mp4",
            "Concert DAY1 PART8.ts",
            "Concert DAY1 PART9.m2ts",
            "Concert DAY1 PART10.nfo",
            "poster.jpg",
            "fanart.png",
        ];

        foreach (string fileName in supportedFileNames.Concat(ignoredFileNames))
        {
            directory.CreateEmptyFile(fileName);
        }

        directory.CreateEmptyFile(Path.Combine("DAY2", "Nested DAY2 PART1.mkv"));
        directory.CreateEmptyFile(Path.Combine("DAY2", "Nested DAY2 PART2.strm"));

        ConcertFolderScanResult result = await CreateScanner().ScanAsync(
            directory.RootPath,
            CancellationToken.None);

        ConcertEditSession session = AssertSuccess(result);
        Assert.Equal(
            supportedFileNames,
            session.Episodes.Select(static episode => episode.VideoFileName));
        Assert.Equal(
            supportedFileNames,
            result.EpisodeFiles.Select(static file => file.Episode.VideoFileName));
    }

    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Integration)]
    public async Task ScanAsyncUsesExistingParsingAndUnifiedSortingAcrossFormats()
    {
        using var directory = new TemporaryDirectory();
        string[] creationOrder =
        [
            "Concert DAY10 PART1.strm",
            "Concert Extra10.MKV",
            "Concert DAY2 PART10.STRM",
            "Concert DAY2.mkv",
            "Concert Extra2.strm",
            "Concert DAY2 PART2.MkV",
        ];

        foreach (string fileName in creationOrder)
        {
            directory.CreateEmptyFile(fileName);
        }

        ConcertFolderScanResult result = await CreateScanner().ScanAsync(
            directory.RootPath,
            CancellationToken.None);

        ConcertEditSession session = AssertSuccess(result);
        Assert.Equal(directory.FolderName, session.Show.Title);
        Assert.Equal(
            [
                "Concert DAY2.mkv",
                "Concert DAY2 PART2.MkV",
                "Concert DAY2 PART10.STRM",
                "Concert DAY10 PART1.strm",
                "Concert Extra2.strm",
                "Concert Extra10.MKV",
            ],
            session.Episodes.Select(static episode => episode.VideoFileName));
        Assert.Equal(
            session.Episodes.Select(static episode => episode.VideoFileName),
            result.EpisodeFiles.Select(static file => file.Episode.VideoFileName));
        Assert.All(
            session.Episodes,
            episode => Assert.Equal(
                Path.GetFileNameWithoutExtension(episode.VideoFileName),
                episode.Title));
        Assert.Equal([2, 10], session.DayGroups.Select(static group => group.DayNumber));
    }

    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Integration)]
    public async Task ScanAsyncKeepsNonConformingNamesAndUsesExistingWarning()
    {
        using var directory = new TemporaryDirectory();
        directory.CreateEmptyFile("Concert Bonus.strm");

        ConcertFolderScanResult result = await CreateScanner().ScanAsync(
            directory.RootPath,
            CancellationToken.None);

        ConcertEditSession session = AssertSuccess(result);
        Assert.Equal("Concert Bonus.strm", Assert.Single(session.Episodes).VideoFileName);
        ValidationIssue issue = Assert.Single(session.ValidationIssues);
        Assert.Equal(ValidationIssueCode.NonConformingFilename, issue.Code);
        Assert.Equal(ValidationIssueSeverity.Warning, issue.Severity);
        Assert.Equal("Concert Bonus.strm", issue.TargetFileName);
    }

    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Integration)]
    public async Task ScanAsyncUsesExistingBlockingMediaBasenameConflict()
    {
        using var directory = new TemporaryDirectory();
        directory.CreateEmptyFile("Concert DAY1 PART1.mkv");
        directory.CreateEmptyFile("Concert DAY1 PART1.STRM");

        ConcertFolderScanResult result = await CreateScanner().ScanAsync(
            directory.RootPath,
            CancellationToken.None);

        ConcertEditSession session = AssertSuccess(result);
        ValidationIssue[] conflicts = session.ValidationIssues
            .Where(static issue => issue.Code == ValidationIssueCode.MediaBasenameConflict)
            .ToArray();
        Assert.Equal(2, conflicts.Length);
        Assert.All(
            conflicts,
            static issue => Assert.Equal(ValidationIssueSeverity.Error, issue.Severity));
        Assert.Equal(2, result.EpisodeFiles.Count);
        Assert.True(
            StringComparer.OrdinalIgnoreCase.Equals(
                result.EpisodeFiles[0].NfoFilePath,
                result.EpisodeFiles[1].NfoFilePath));
    }

    [Theory]
    [Trait(TestTraits.TestType, TestTraits.Integration)]
    [InlineData(".mkv")]
    [InlineData(".STRM")]
    public async Task ScanAsyncDerivesSameBasenameNfoPathInsideRoot(string extension)
    {
        using var directory = new TemporaryDirectory();
        string fileName = $"Concert DAY1 PART1{extension}";
        directory.CreateEmptyFile(fileName);

        ConcertFolderScanResult result = await CreateScanner().ScanAsync(
            directory.RootPath,
            CancellationToken.None);

        ScannedEpisodeFile scannedFile = Assert.Single(result.EpisodeFiles);
        Assert.Equal(
            Path.Combine(directory.RootPath, "Concert DAY1 PART1.nfo"),
            scannedFile.NfoFilePath);
        Assert.Equal(
            directory.RootPath,
            Path.GetDirectoryName(scannedFile.NfoFilePath));
        Assert.Equal(
            Path.Combine(directory.RootPath, fileName),
            scannedFile.MediaFilePath);
    }

    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Integration)]
    public async Task ScanAsyncReturnsSuccessfulEmptyResultForEmptyDirectory()
    {
        using var directory = new TemporaryDirectory();

        ConcertFolderScanResult result = await CreateScanner().ScanAsync(
            directory.RootPath,
            CancellationToken.None);

        ConcertEditSession session = AssertSuccess(result);
        Assert.Equal(directory.FolderName, session.Show.Title);
        Assert.Empty(session.Episodes);
        Assert.Empty(result.EpisodeFiles);
    }

    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Integration)]
    public async Task ScanAsyncReturnsSuccessfulEmptyResultWhenNoMediaIsSupported()
    {
        using var directory = new TemporaryDirectory();
        directory.CreateEmptyFile("Concert.mp4");
        directory.CreateEmptyFile("tvshow.nfo");
        directory.CreateEmptyFile("poster.jpg");

        ConcertFolderScanResult result = await CreateScanner().ScanAsync(
            directory.RootPath,
            CancellationToken.None);

        ConcertEditSession session = AssertSuccess(result);
        Assert.Empty(session.Episodes);
        Assert.Empty(result.EpisodeFiles);
    }

    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Integration)]
    public async Task ScanAsyncReturnsStableSingleEpisodeResult()
    {
        using var directory = new TemporaryDirectory();
        directory.CreateEmptyFile("Solo DAY1.STRM");

        ConcertFolderScanResult result = await CreateScanner().ScanAsync(
            directory.RootPath,
            CancellationToken.None);

        ConcertEditSession session = AssertSuccess(result);
        Assert.Equal("Solo DAY1.STRM", Assert.Single(session.Episodes).VideoFileName);
        Assert.Single(result.EpisodeFiles);
    }

    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Integration)]
    public async Task ScanAsyncReturnsDirectoryNotFoundForMissingDirectory()
    {
        using var directory = new TemporaryDirectory();
        string missingPath = Path.Combine(directory.RootPath, "Missing");

        ConcertFolderScanResult result = await CreateScanner().ScanAsync(
            missingPath,
            CancellationToken.None);

        AssertFailure(result, ConcertFolderScanStatus.DirectoryNotFound);
    }

    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Integration)]
    public async Task ScanAsyncReturnsNotDirectoryForFilePath()
    {
        using var directory = new TemporaryDirectory();
        string filePath = directory.CreateEmptyFile("Concert.mkv");

        ConcertFolderScanResult result = await CreateScanner().ScanAsync(
            filePath,
            CancellationToken.None);

        AssertFailure(result, ConcertFolderScanStatus.PathIsNotDirectory);
    }

    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Unit)]
    public async Task ScanAsyncMapsUnauthorizedProbeWithoutExposingExceptionDetails()
    {
        var fileSystem = new RecordingConcertFolderFileSystem
        {
            PathKindException = new UnauthorizedAccessException(
                @"Access denied to \\private-server\secret-share\Concert."),
        };

        ConcertFolderScanResult result = await CreateScanner(fileSystem).ScanAsync(
            @"X:\Concert",
            CancellationToken.None);

        AssertFailure(result, ConcertFolderScanStatus.DirectoryAccessFailed);
        Assert.Equal(1, fileSystem.PathKindCallCount);
        Assert.Equal(0, fileSystem.EnumerationCallCount);
    }

    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Unit)]
    public async Task ScanAsyncMapsEnumerationIoFailureToAccessFailure()
    {
        var fileSystem = new RecordingConcertFolderFileSystem
        {
            EnumerationException = new IOException(
                @"Connection lost at \\private-server\secret-share\Concert."),
        };

        ConcertFolderScanResult result = await CreateScanner(fileSystem).ScanAsync(
            @"X:\Concert",
            CancellationToken.None);

        AssertFailure(result, ConcertFolderScanStatus.DirectoryAccessFailed);
        Assert.Equal(1, fileSystem.PathKindCallCount);
        Assert.Equal(1, fileSystem.EnumerationCallCount);
    }

    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Unit)]
    public async Task ScanAsyncReturnsCanceledBeforeTouchingFileSystem()
    {
        var fileSystem = new RecordingConcertFolderFileSystem();
        using var cancellationSource = new CancellationTokenSource();
        cancellationSource.Cancel();

        ConcertFolderScanResult result = await CreateScanner(fileSystem).ScanAsync(
            @"X:\Concert",
            cancellationSource.Token);

        AssertFailure(result, ConcertFolderScanStatus.Canceled);
        Assert.Equal(0, fileSystem.PathKindCallCount);
        Assert.Equal(0, fileSystem.EnumerationCallCount);
    }

    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Unit)]
    public async Task ScanAsyncOffloadsSynchronousEnumerationFromTheCallingThread()
    {
        using var fileSystem = new BlockingConcertFolderFileSystem();
        ConcertFolderScanner scanner = CreateScanner(fileSystem);

        Task<ConcertFolderScanResult> scanTask = scanner.ScanAsync(
            @"X:\Concert",
            CancellationToken.None);

        Assert.True(
            fileSystem.EnumerationStarted.Wait(
                TimeSpan.FromSeconds(5),
                TestContext.Current.CancellationToken));
        Assert.False(scanTask.IsCompleted);
        fileSystem.ReleaseEnumeration.Set();

        ConcertFolderScanResult result = await scanTask;
        AssertSuccess(result);
        Assert.False(fileSystem.WaitTimedOut);
    }

    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Unit)]
    public async Task ScanAsyncUsesOnlyObservablePathProbeAndFilenameEnumerationBoundary()
    {
        var fileSystem = new RecordingConcertFolderFileSystem
        {
            FileNames =
            [
                "Concert DAY1 PART1.mkv",
                "Concert DAY1 PART2.strm",
                "poster.jpg",
            ],
        };

        ConcertFolderScanResult result = await CreateScanner(fileSystem).ScanAsync(
            @"X:\Concert",
            CancellationToken.None);

        AssertSuccess(result);
        Assert.Equal(1, fileSystem.PathKindCallCount);
        Assert.Equal(1, fileSystem.EnumerationCallCount);
        Assert.Equal(2, result.EpisodeFiles.Count);
    }

    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Integration)]
    public async Task ScanAsyncSucceedsWhileMediaBodiesAreExclusivelyLocked()
    {
        using var directory = new TemporaryDirectory();
        string mkvPath = directory.CreateEmptyFile("Concert DAY1 PART1.mkv");
        string strmPath = directory.CreateEmptyFile("Concert DAY1 PART2.strm");
        using var mkvLock = new FileStream(
            mkvPath,
            FileMode.Open,
            FileAccess.ReadWrite,
            FileShare.None);
        using var strmLock = new FileStream(
            strmPath,
            FileMode.Open,
            FileAccess.ReadWrite,
            FileShare.None);

        ConcertFolderScanResult result = await CreateScanner().ScanAsync(
            directory.RootPath,
            CancellationToken.None);

        AssertSuccess(result);
        Assert.Equal(2, result.EpisodeFiles.Count);
        Assert.Equal(0, mkvLock.Length);
        Assert.Equal(0, strmLock.Length);
    }

    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Unit)]
    public async Task ScanAsyncRejectsAFileEntryThatWouldEscapeTheRoot()
    {
        var fileSystem = new RecordingConcertFolderFileSystem
        {
            FileNames = [Path.Combine("..", "Outside.mkv")],
        };

        ConcertFolderScanResult result = await CreateScanner(fileSystem).ScanAsync(
            @"X:\Concert",
            CancellationToken.None);

        AssertFailure(result, ConcertFolderScanStatus.DirectoryAccessFailed);
    }

    private static ConcertFolderScanner CreateScanner(
        IConcertFolderFileSystem? fileSystem = null)
    {
        return new ConcertFolderScanner(
            fileSystem ?? new SystemConcertFolderFileSystem(),
            new EpisodeFilenameParser());
    }

    private static ConcertEditSession AssertSuccess(ConcertFolderScanResult result)
    {
        Assert.True(result.IsSuccess);
        Assert.Equal(ConcertFolderScanStatus.Success, result.Status);
        return Assert.IsType<ConcertEditSession>(result.Session);
    }

    private static void AssertFailure(
        ConcertFolderScanResult result,
        ConcertFolderScanStatus expectedStatus)
    {
        Assert.False(result.IsSuccess);
        Assert.Equal(expectedStatus, result.Status);
        Assert.Null(result.Session);
        Assert.Empty(result.EpisodeFiles);
    }

    private sealed class RecordingConcertFolderFileSystem : IConcertFolderFileSystem
    {
        public ConcertFolderPathKind PathKind { get; init; } =
            ConcertFolderPathKind.Directory;

        public Exception? PathKindException { get; init; }

        public Exception? EnumerationException { get; init; }

        public IReadOnlyList<string> FileNames { get; init; } = [];

        public int PathKindCallCount { get; private set; }

        public int EnumerationCallCount { get; private set; }

        public ConcertFolderPathKind GetPathKind(string path)
        {
            PathKindCallCount++;
            if (PathKindException is not null)
            {
                throw PathKindException;
            }

            return PathKind;
        }

        public IEnumerable<string> EnumerateFileNames(
            string directoryPath,
            CancellationToken cancellationToken)
        {
            EnumerationCallCount++;
            if (EnumerationException is not null)
            {
                throw EnumerationException;
            }

            foreach (string fileName in FileNames)
            {
                cancellationToken.ThrowIfCancellationRequested();
                yield return fileName;
            }
        }
    }

    private sealed class BlockingConcertFolderFileSystem :
        IConcertFolderFileSystem,
        IDisposable
    {
        public ManualResetEventSlim EnumerationStarted { get; } = new();

        public ManualResetEventSlim ReleaseEnumeration { get; } = new();

        public bool WaitTimedOut { get; private set; }

        public ConcertFolderPathKind GetPathKind(string path)
        {
            return ConcertFolderPathKind.Directory;
        }

        public IEnumerable<string> EnumerateFileNames(
            string directoryPath,
            CancellationToken cancellationToken)
        {
            EnumerationStarted.Set();
            if (!ReleaseEnumeration.Wait(TimeSpan.FromSeconds(5), cancellationToken))
            {
                WaitTimedOut = true;
            }

            yield break;
        }

        public void Dispose()
        {
            ReleaseEnumeration.Set();
            EnumerationStarted.Dispose();
            ReleaseEnumeration.Dispose();
        }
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

        public string FolderName => new DirectoryInfo(RootPath).Name;

        public string CreateEmptyFile(string relativePath)
        {
            string filePath = Path.Combine(RootPath, relativePath);
            string? parentDirectory = Path.GetDirectoryName(filePath);
            if (parentDirectory is not null)
            {
                Directory.CreateDirectory(parentDirectory);
            }

            using (File.Create(filePath))
            {
            }

            return filePath;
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
