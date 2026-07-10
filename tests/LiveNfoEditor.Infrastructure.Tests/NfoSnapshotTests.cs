using System.Security.Cryptography;
using System.Text;
using LiveNfoEditor.Core.Nfo;
using LiveNfoEditor.Infrastructure.Nfo;

namespace LiveNfoEditor.Infrastructure.Tests;

[Trait(TestTraits.TestType, TestTraits.Unit)]
public sealed class NfoSnapshotTests
{
    private static readonly DateTimeOffset Timestamp = new(
        2025,
        2,
        3,
        4,
        5,
        6,
        TimeSpan.Zero);

    [Fact]
    public async Task ValidLoadCapturesLengthTimestampAndSha256()
    {
        byte[] bytes = Encoding.UTF8.GetBytes(
            "<tvshow><title>Concert</title></tvshow>");
        var fileSystem = new FixedNfoFileSystem(bytes, Timestamp);

        NfoDocumentLoadResult<ShowNfoMetadata> result =
            await new NfoDocumentService(fileSystem).LoadShowAsync(
                @"X:\Concert\tvshow.nfo",
                TestContext.Current.CancellationToken);

        NfoFileSnapshot snapshot = Assert.IsType<NfoFileSnapshot>(result.Snapshot);
        Assert.True(snapshot.Exists);
        Assert.Equal(bytes.LongLength, snapshot.Length);
        Assert.Equal(Timestamp, snapshot.LastWriteTimeUtc);
        Assert.Equal(Convert.ToHexString(SHA256.HashData(bytes)), snapshot.Sha256Hash);
    }

    [Theory]
    [InlineData("<tvshow>", NfoDocumentLoadStatus.MalformedXml)]
    [InlineData("<movie><title>Concert</title></movie>",
        NfoDocumentLoadStatus.UnexpectedRootElement)]
    [InlineData("<tvshow xmlns=\"urn:test\"><title>Concert</title></tvshow>",
        NfoDocumentLoadStatus.NamespaceNotSupported)]
    public async Task StructuralLoadFailureRetainsExistingSnapshot(
        string xml,
        NfoDocumentLoadStatus expectedStatus)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(xml);
        var fileSystem = new FixedNfoFileSystem(bytes, Timestamp);

        NfoDocumentLoadResult<ShowNfoMetadata> result =
            await new NfoDocumentService(fileSystem).LoadShowAsync(
                @"X:\Concert\tvshow.nfo",
                TestContext.Current.CancellationToken);

        Assert.Equal(expectedStatus, result.Status);
        NfoFileSnapshot snapshot = Assert.IsType<NfoFileSnapshot>(result.Snapshot);
        Assert.True(snapshot.Exists);
        Assert.Equal(Convert.ToHexString(SHA256.HashData(bytes)), snapshot.Sha256Hash);
    }

    [Fact]
    public async Task UnsupportedEncodingFailureRetainsExistingSnapshot()
    {
        byte[] bytes = [0xFF, 0xFE, 0x00, 0x00, 0x3C, 0x00, 0x00, 0x00];
        var fileSystem = new FixedNfoFileSystem(bytes, Timestamp);

        NfoDocumentLoadResult<ShowNfoMetadata> result =
            await new NfoDocumentService(fileSystem).LoadShowAsync(
                @"X:\Concert\tvshow.nfo",
                TestContext.Current.CancellationToken);

        Assert.Equal(NfoDocumentLoadStatus.UnsupportedEncoding, result.Status);
        NfoFileSnapshot snapshot = Assert.IsType<NfoFileSnapshot>(result.Snapshot);
        Assert.True(snapshot.Exists);
        Assert.Equal(bytes.LongLength, snapshot.Length);
    }

    [Fact]
    public async Task MissingLoadCarriesExplicitMissingSnapshot()
    {
        var fileSystem = new FixedNfoFileSystem(content: null, Timestamp);

        NfoDocumentLoadResult<ShowNfoMetadata> result =
            await new NfoDocumentService(fileSystem).LoadShowAsync(
                @"X:\Concert\missing.nfo",
                TestContext.Current.CancellationToken);

        Assert.Equal(NfoDocumentLoadStatus.Missing, result.Status);
        Assert.Same(NfoFileSnapshot.Missing, result.Snapshot);
    }

    [Fact]
    public void NewCandidateRecordsMissingSourceSnapshot()
    {
        var service = new NfoDocumentService(
            new FixedNfoFileSystem(content: null, Timestamp));

        NfoDocumentChangeResult result = service.CreateShowCandidate(
            new ShowNfoMetadata("Concert", 2025, null));

        Assert.Same(NfoFileSnapshot.Missing, result.SourceSnapshot);
    }

    [Fact]
    public async Task UpdateCandidateRecordsSnapshotOfItsActualSource()
    {
        byte[] bytes = Encoding.UTF8.GetBytes(
            "<tvshow><title>Old</title></tvshow>");
        var service = new NfoDocumentService(
            new FixedNfoFileSystem(bytes, Timestamp));
        var update = new ShowNfoUpdate(
            NfoFieldEdit.Set("New"),
            NfoFieldEdit.Unchanged<int>(),
            NfoFieldEdit.Unchanged<string>());

        NfoDocumentChangeResult result =
            await service.CreateShowUpdateCandidateAsync(
                @"X:\Concert\tvshow.nfo",
                update,
                TestContext.Current.CancellationToken);

        NfoFileSnapshot snapshot = Assert.IsType<NfoFileSnapshot>(
            result.SourceSnapshot);
        Assert.Equal(bytes.LongLength, snapshot.Length);
        Assert.Equal(Timestamp, snapshot.LastWriteTimeUtc);
        Assert.Equal(Convert.ToHexString(SHA256.HashData(bytes)), snapshot.Sha256Hash);
    }

    private sealed class FixedNfoFileSystem : INfoFileSystem
    {
        private readonly byte[]? content;
        private readonly DateTimeOffset timestamp;

        public FixedNfoFileSystem(byte[]? content, DateTimeOffset timestamp)
        {
            this.content = content;
            this.timestamp = timestamp;
        }

        public Task<NfoFileContent?> ReadFileAsync(
            string filePath,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            NfoFileContent? result = content is null
                ? null
                : new NfoFileContent(content, timestamp);
            return Task.FromResult(result);
        }
    }
}
