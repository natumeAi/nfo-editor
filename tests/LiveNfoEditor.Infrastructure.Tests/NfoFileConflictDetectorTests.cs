using System.Security.Cryptography;
using LiveNfoEditor.Core.Nfo;
using LiveNfoEditor.Infrastructure.Nfo;

namespace LiveNfoEditor.Infrastructure.Tests;

public sealed class NfoFileConflictDetectorTests
{
    private const string NfoPath = @"X:\Concert\tvshow.nfo";

    private static DateTimeOffset OriginalWriteTime { get; } =
        new(2025, 5, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task CheckAsyncReturnsUnchangedWhenMissingTargetRemainsMissing()
    {
        var fileSystem = new RecordingNfoFileSystem
        {
            Content = CreateContent([1, 2, 3], OriginalWriteTime),
        };
        var metadataProvider = new RecordingMetadataProvider();

        NfoFileConflictResult result = await CreateDetector(
            fileSystem,
            metadataProvider).CheckAsync(
                NfoPath,
                NfoFileSnapshot.Missing,
                TestContext.Current.CancellationToken);

        Assert.Equal(NfoFileConflictStatus.Unchanged, result.Status);
        Assert.Equal(NfoTargetState.Missing, result.TargetState);
        Assert.Equal(NfoFileSnapshot.Missing, result.ActualSnapshot);
        Assert.False(result.HasConflict);
        Assert.Equal(1, metadataProvider.CallCount);
        Assert.Equal(0, fileSystem.ReadCallCount);
    }

    [Fact]
    public async Task CheckAsyncDetectsTargetCreatedAfterMissingSnapshot()
    {
        var fileSystem = new RecordingNfoFileSystem
        {
            Content = CreateContent([1, 2, 3], OriginalWriteTime),
        };
        var metadataProvider = new RecordingMetadataProvider
        {
            Metadata = new NfoFileMetadata(3, OriginalWriteTime),
        };

        NfoFileConflictResult result = await CreateDetector(
            fileSystem,
            metadataProvider).CheckAsync(
                NfoPath,
                NfoFileSnapshot.Missing,
                TestContext.Current.CancellationToken);

        Assert.Equal(NfoFileConflictStatus.TargetCreated, result.Status);
        Assert.Equal(NfoTargetState.Existing, result.TargetState);
        Assert.Null(result.ActualSnapshot);
        Assert.True(result.HasConflict);
        Assert.Equal(1, metadataProvider.CallCount);
        Assert.Equal(0, fileSystem.ReadCallCount);
    }

    [Fact]
    public async Task CheckAsyncDetectsTargetDeletedDuringMetadataPrecheck()
    {
        byte[] originalBytes = [1, 2, 3];
        var fileSystem = new RecordingNfoFileSystem
        {
            Content = CreateContent(originalBytes, OriginalWriteTime),
        };
        var metadataProvider = new RecordingMetadataProvider();

        NfoFileConflictResult result = await CreateDetector(
            fileSystem,
            metadataProvider).CheckAsync(
                NfoPath,
                CreateSnapshot(originalBytes, OriginalWriteTime),
                TestContext.Current.CancellationToken);

        AssertDeleted(result);
        Assert.Equal(1, metadataProvider.CallCount);
        Assert.Equal(0, fileSystem.ReadCallCount);
    }

    [Fact]
    public async Task CheckAsyncDetectsDeletionBetweenPrecheckAndContentRead()
    {
        byte[] originalBytes = [1, 2, 3];
        var fileSystem = new RecordingNfoFileSystem();
        var metadataProvider = new RecordingMetadataProvider
        {
            Metadata = new NfoFileMetadata(originalBytes.Length, OriginalWriteTime),
        };

        NfoFileConflictResult result = await CreateDetector(
            fileSystem,
            metadataProvider).CheckAsync(
                NfoPath,
                CreateSnapshot(originalBytes, OriginalWriteTime),
                TestContext.Current.CancellationToken);

        AssertDeleted(result);
        Assert.Equal(1, metadataProvider.CallCount);
        Assert.Equal(1, fileSystem.ReadCallCount);
    }

    [Fact]
    public async Task CheckAsyncDetectsLengthChangeReportedByMetadataAndContent()
    {
        byte[] originalBytes = [1, 2, 3];
        byte[] currentBytes = [1, 2, 3, 4];
        var fileSystem = new RecordingNfoFileSystem
        {
            Content = CreateContent(currentBytes, OriginalWriteTime),
        };
        var metadataProvider = new RecordingMetadataProvider
        {
            Metadata = new NfoFileMetadata(currentBytes.Length, OriginalWriteTime),
        };

        NfoFileConflictResult result = await CreateDetector(
            fileSystem,
            metadataProvider).CheckAsync(
                NfoPath,
                CreateSnapshot(originalBytes, OriginalWriteTime),
                TestContext.Current.CancellationToken);

        AssertChanged(
            result,
            NfoFileConflictStatus.LengthChanged,
            currentBytes,
            OriginalWriteTime);
        Assert.Equal(2, metadataProvider.CallCount);
    }

    [Fact]
    public async Task CheckAsyncDetectsLengthChangeAfterMatchingMetadataPrecheck()
    {
        byte[] originalBytes = [1, 2, 3];
        byte[] currentBytes = [1, 2, 3, 4];
        var fileSystem = new RecordingNfoFileSystem
        {
            Content = CreateContent(currentBytes, OriginalWriteTime),
        };
        var metadataProvider = new RecordingMetadataProvider
        {
            Metadata = new NfoFileMetadata(originalBytes.Length, OriginalWriteTime),
        };

        NfoFileConflictResult result = await CreateDetector(
            fileSystem,
            metadataProvider).CheckAsync(
                NfoPath,
                CreateSnapshot(originalBytes, OriginalWriteTime),
                TestContext.Current.CancellationToken);

        AssertChanged(
            result,
            NfoFileConflictStatus.LengthChanged,
            currentBytes,
            OriginalWriteTime);
        Assert.Equal(2, metadataProvider.CallCount);
    }

    [Fact]
    public async Task CheckAsyncDetectsLastWriteTimeChangeReportedByMetadataAndContent()
    {
        byte[] originalBytes = [1, 2, 3];
        byte[] currentBytes = [3, 2, 1];
        DateTimeOffset currentWriteTime = OriginalWriteTime.AddMinutes(1);
        var fileSystem = new RecordingNfoFileSystem
        {
            Content = CreateContent(currentBytes, currentWriteTime),
        };
        var metadataProvider = new RecordingMetadataProvider
        {
            Metadata = new NfoFileMetadata(currentBytes.Length, currentWriteTime),
        };

        NfoFileConflictResult result = await CreateDetector(
            fileSystem,
            metadataProvider).CheckAsync(
                NfoPath,
                CreateSnapshot(originalBytes, OriginalWriteTime),
                TestContext.Current.CancellationToken);

        AssertChanged(
            result,
            NfoFileConflictStatus.LastWriteTimeChanged,
            currentBytes,
            currentWriteTime);
        Assert.Equal(2, metadataProvider.CallCount);
    }

    [Fact]
    public async Task CheckAsyncDetectsLastWriteTimeChangeAfterMatchingMetadataPrecheck()
    {
        byte[] originalBytes = [1, 2, 3];
        byte[] currentBytes = [3, 2, 1];
        DateTimeOffset currentWriteTime = OriginalWriteTime.AddMinutes(1);
        var fileSystem = new RecordingNfoFileSystem
        {
            Content = CreateContent(currentBytes, currentWriteTime),
        };
        var metadataProvider = new RecordingMetadataProvider
        {
            Metadata = new NfoFileMetadata(originalBytes.Length, OriginalWriteTime),
        };

        NfoFileConflictResult result = await CreateDetector(
            fileSystem,
            metadataProvider).CheckAsync(
                NfoPath,
                CreateSnapshot(originalBytes, OriginalWriteTime),
                TestContext.Current.CancellationToken);

        AssertChanged(
            result,
            NfoFileConflictStatus.LastWriteTimeChanged,
            currentBytes,
            currentWriteTime);
        Assert.Equal(2, metadataProvider.CallCount);
    }

    [Fact]
    public async Task CheckAsyncUsesMetadataPrecheckBeforeReadingAndHashingContent()
    {
        byte[] originalBytes = [1, 2, 3];
        byte[] currentBytes = [3, 2, 1];
        var boundaryCalls = new List<string>();
        var fileSystem = new RecordingNfoFileSystem(boundaryCalls)
        {
            Content = CreateContent(currentBytes, OriginalWriteTime),
        };
        var metadataProvider = new RecordingMetadataProvider(boundaryCalls)
        {
            Metadata = new NfoFileMetadata(currentBytes.Length, OriginalWriteTime),
        };

        NfoFileConflictResult result = await CreateDetector(
            fileSystem,
            metadataProvider).CheckAsync(
                NfoPath,
                CreateSnapshot(originalBytes, OriginalWriteTime),
                TestContext.Current.CancellationToken);

        AssertChanged(
            result,
            NfoFileConflictStatus.ContentChanged,
            currentBytes,
            OriginalWriteTime);
        Assert.Collection(
            boundaryCalls,
            call => Assert.Equal("metadata", call),
            call => Assert.Equal("content", call),
            call => Assert.Equal("metadata", call));
        Assert.Equal([NfoPath, NfoPath], metadataProvider.Paths);
        Assert.Equal([NfoPath], fileSystem.Paths);
    }

    [Fact]
    public async Task CheckAsyncDetectsTimestampChangeEvenWhenHashMatches()
    {
        byte[] unchangedBytes = [1, 2, 3];
        DateTimeOffset currentWriteTime = OriginalWriteTime.AddMinutes(1);
        var fileSystem = new RecordingNfoFileSystem
        {
            Content = CreateContent(unchangedBytes, currentWriteTime),
        };
        var metadataProvider = new RecordingMetadataProvider
        {
            Metadata = new NfoFileMetadata(unchangedBytes.Length, currentWriteTime),
        };

        NfoFileConflictResult result = await CreateDetector(
            fileSystem,
            metadataProvider).CheckAsync(
                NfoPath,
                CreateSnapshot(unchangedBytes, OriginalWriteTime),
                TestContext.Current.CancellationToken);

        Assert.Equal(NfoFileConflictStatus.LastWriteTimeChanged, result.Status);
        Assert.Equal(NfoTargetState.Existing, result.TargetState);
        Assert.Equal(
            CreateSnapshot(unchangedBytes, currentWriteTime),
            result.ActualSnapshot);
        Assert.True(result.HasConflict);
        Assert.Equal(2, metadataProvider.CallCount);
        Assert.Equal(1, fileSystem.ReadCallCount);
    }

    [Fact]
    public async Task CheckAsyncDetectsMetadataChangeDuringContentRead()
    {
        byte[] unchangedBytes = [1, 2, 3];
        DateTimeOffset changedWriteTime = OriginalWriteTime.AddMinutes(1);
        var fileSystem = new RecordingNfoFileSystem
        {
            Content = CreateContent(unchangedBytes, OriginalWriteTime),
        };
        var metadataProvider = new RecordingMetadataProvider
        {
            MetadataSequence =
            [
                new NfoFileMetadata(unchangedBytes.Length, OriginalWriteTime),
                new NfoFileMetadata(unchangedBytes.Length, changedWriteTime),
            ],
        };

        NfoFileConflictResult result = await CreateDetector(
            fileSystem,
            metadataProvider).CheckAsync(
                NfoPath,
                CreateSnapshot(unchangedBytes, OriginalWriteTime),
                TestContext.Current.CancellationToken);

        Assert.Equal(NfoFileConflictStatus.LastWriteTimeChanged, result.Status);
        Assert.Equal(NfoTargetState.Existing, result.TargetState);
        Assert.Equal(
            CreateSnapshot(unchangedBytes, OriginalWriteTime),
            result.ActualSnapshot);
        Assert.True(result.HasConflict);
        Assert.Equal(2, metadataProvider.CallCount);
        Assert.Equal(1, fileSystem.ReadCallCount);
    }

    [Fact]
    public async Task CheckAsyncReturnsCanceledBeforeAccessingAnyBoundary()
    {
        var fileSystem = new RecordingNfoFileSystem
        {
            Content = CreateContent([1, 2, 3], OriginalWriteTime),
        };
        var metadataProvider = new RecordingMetadataProvider
        {
            Metadata = new NfoFileMetadata(3, OriginalWriteTime),
        };
        using var cancellationSource = new CancellationTokenSource();
        cancellationSource.Cancel();

        NfoFileConflictResult result = await CreateDetector(
            fileSystem,
            metadataProvider).CheckAsync(
                NfoPath,
                CreateSnapshot([1, 2, 3], OriginalWriteTime),
                cancellationSource.Token);

        AssertUnavailable(result, NfoFileConflictStatus.Canceled);
        Assert.Equal(0, metadataProvider.CallCount);
        Assert.Equal(0, fileSystem.ReadCallCount);
    }

    [Fact]
    public async Task CheckAsyncMapsCancellationDuringContentRead()
    {
        byte[] originalBytes = [1, 2, 3];
        var fileSystem = new RecordingNfoFileSystem
        {
            ReadException = new OperationCanceledException(),
        };
        var metadataProvider = new RecordingMetadataProvider
        {
            Metadata = new NfoFileMetadata(originalBytes.Length, OriginalWriteTime),
        };

        NfoFileConflictResult result = await CreateDetector(
            fileSystem,
            metadataProvider).CheckAsync(
                NfoPath,
                CreateSnapshot(originalBytes, OriginalWriteTime),
                TestContext.Current.CancellationToken);

        AssertUnavailable(result, NfoFileConflictStatus.Canceled);
        Assert.Equal(1, metadataProvider.CallCount);
        Assert.Equal(1, fileSystem.ReadCallCount);
    }

    [Fact]
    public async Task CheckAsyncMapsMetadataAccessFailureWithoutReadingContent()
    {
        var fileSystem = new RecordingNfoFileSystem
        {
            Content = CreateContent([1, 2, 3], OriginalWriteTime),
        };
        var metadataProvider = new RecordingMetadataProvider
        {
            ReadException = new UnauthorizedAccessException("Artificial denial."),
        };

        NfoFileConflictResult result = await CreateDetector(
            fileSystem,
            metadataProvider).CheckAsync(
                NfoPath,
                NfoFileSnapshot.Missing,
                TestContext.Current.CancellationToken);

        AssertUnavailable(result, NfoFileConflictStatus.AccessFailed);
        Assert.Equal(1, metadataProvider.CallCount);
        Assert.Equal(0, fileSystem.ReadCallCount);
    }

    [Fact]
    public async Task CheckAsyncMapsContentAccessFailure()
    {
        byte[] originalBytes = [1, 2, 3];
        var fileSystem = new RecordingNfoFileSystem
        {
            ReadException = new IOException("Artificial read failure."),
        };
        var metadataProvider = new RecordingMetadataProvider
        {
            Metadata = new NfoFileMetadata(originalBytes.Length, OriginalWriteTime),
        };

        NfoFileConflictResult result = await CreateDetector(
            fileSystem,
            metadataProvider).CheckAsync(
                NfoPath,
                CreateSnapshot(originalBytes, OriginalWriteTime),
                TestContext.Current.CancellationToken);

        AssertUnavailable(result, NfoFileConflictStatus.AccessFailed);
        Assert.Equal(1, metadataProvider.CallCount);
        Assert.Equal(1, fileSystem.ReadCallCount);
    }

    [Theory]
    [InlineData(@"X:\Concert\episode.mkv")]
    [InlineData(@"X:\Concert\episode.STRM")]
    public async Task CheckAsyncRejectsMediaPathsWithoutAccessingAnyBoundary(
        string mediaPath)
    {
        var fileSystem = new RecordingNfoFileSystem
        {
            Content = CreateContent([1, 2, 3], OriginalWriteTime),
        };
        var metadataProvider = new RecordingMetadataProvider
        {
            Metadata = new NfoFileMetadata(3, OriginalWriteTime),
        };

        await Assert.ThrowsAsync<ArgumentException>(
            () => CreateDetector(fileSystem, metadataProvider).CheckAsync(
                mediaPath,
                NfoFileSnapshot.Missing,
                TestContext.Current.CancellationToken));

        Assert.Equal(0, metadataProvider.CallCount);
        Assert.Equal(0, fileSystem.ReadCallCount);
    }

    private static NfoFileConflictDetector CreateDetector(
        INfoFileSystem fileSystem,
        INfoFileMetadataProvider metadataProvider)
    {
        return new NfoFileConflictDetector(fileSystem, metadataProvider);
    }

    private static NfoFileContent CreateContent(
        byte[] content,
        DateTimeOffset lastWriteTimeUtc)
    {
        return new NfoFileContent(content, lastWriteTimeUtc);
    }

    private static NfoFileSnapshot CreateSnapshot(
        byte[] content,
        DateTimeOffset lastWriteTimeUtc)
    {
        return NfoFileSnapshot.CreateExisting(
            content.LongLength,
            lastWriteTimeUtc,
            Convert.ToHexString(SHA256.HashData(content)));
    }

    private static void AssertDeleted(NfoFileConflictResult result)
    {
        Assert.Equal(NfoFileConflictStatus.TargetDeleted, result.Status);
        Assert.Equal(NfoTargetState.Missing, result.TargetState);
        Assert.Equal(NfoFileSnapshot.Missing, result.ActualSnapshot);
        Assert.True(result.HasConflict);
    }

    private static void AssertChanged(
        NfoFileConflictResult result,
        NfoFileConflictStatus expectedStatus,
        byte[] currentContent,
        DateTimeOffset currentWriteTime)
    {
        Assert.Equal(expectedStatus, result.Status);
        Assert.Equal(NfoTargetState.Existing, result.TargetState);
        Assert.Equal(
            CreateSnapshot(currentContent, currentWriteTime),
            result.ActualSnapshot);
        Assert.True(result.HasConflict);
    }

    private static void AssertUnavailable(
        NfoFileConflictResult result,
        NfoFileConflictStatus expectedStatus)
    {
        Assert.Equal(expectedStatus, result.Status);
        Assert.Equal(NfoTargetState.Unknown, result.TargetState);
        Assert.Null(result.ActualSnapshot);
        Assert.False(result.HasConflict);
    }

    private sealed class RecordingNfoFileSystem : INfoFileSystem
    {
        private readonly ICollection<string>? boundaryCalls;

        public RecordingNfoFileSystem(ICollection<string>? boundaryCalls = null)
        {
            this.boundaryCalls = boundaryCalls;
        }

        public NfoFileContent? Content { get; init; }

        public Exception? ReadException { get; init; }

        public int ReadCallCount { get; private set; }

        public List<string> Paths { get; } = [];

        public Task<NfoFileContent?> ReadFileAsync(
            string filePath,
            CancellationToken cancellationToken)
        {
            ReadCallCount++;
            Paths.Add(filePath);
            boundaryCalls?.Add("content");
            if (ReadException is not null)
            {
                throw ReadException;
            }

            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(Content);
        }
    }

    private sealed class RecordingMetadataProvider : INfoFileMetadataProvider
    {
        private readonly ICollection<string>? boundaryCalls;

        public RecordingMetadataProvider(ICollection<string>? boundaryCalls = null)
        {
            this.boundaryCalls = boundaryCalls;
        }

        public NfoFileMetadata? Metadata { get; init; }

        public IReadOnlyList<NfoFileMetadata?>? MetadataSequence { get; init; }

        public Exception? ReadException { get; init; }

        public int CallCount { get; private set; }

        public List<string> Paths { get; } = [];

        public Task<NfoFileMetadata?> GetMetadataAsync(
            string filePath,
            CancellationToken cancellationToken)
        {
            CallCount++;
            Paths.Add(filePath);
            boundaryCalls?.Add("metadata");
            if (ReadException is not null)
            {
                throw ReadException;
            }

            cancellationToken.ThrowIfCancellationRequested();
            NfoFileMetadata? result = MetadataSequence is null
                ? Metadata
                : MetadataSequence[Math.Min(
                    CallCount - 1,
                    MetadataSequence.Count - 1)];
            return Task.FromResult(result);
        }
    }
}
