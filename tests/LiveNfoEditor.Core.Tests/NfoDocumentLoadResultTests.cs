using LiveNfoEditor.Core.Nfo;

namespace LiveNfoEditor.Core.Tests;

public sealed class NfoDocumentLoadResultTests
{
    [Fact]
    public void ValidResultSnapshotsWarningsAndCarriesFormat()
    {
        var metadata = new ShowNfoMetadata("Concert", 2025, "Plot");
        var format = new NfoDocumentFormat(
            NfoTextEncoding.Utf8,
            HasByteOrderMark: false,
            NfoNewLineStyle.Lf);
        var warning = new NfoLoadWarning(
            NfoLoadWarningCode.DuplicateManagedElement,
            "title",
            OccurrenceCount: 2);
        var source = new List<NfoLoadWarning> { warning };
        NfoFileSnapshot snapshot = CreateExistingSnapshot();

        NfoDocumentLoadResult<ShowNfoMetadata> result =
            NfoDocumentLoadResult.CreateValid(metadata, format, snapshot, source);
        source.Clear();

        Assert.True(result.IsValid);
        Assert.Equal(NfoDocumentLoadStatus.Valid, result.Status);
        Assert.Same(metadata, result.Metadata);
        Assert.Same(format, result.Format);
        Assert.Same(snapshot, result.Snapshot);
        Assert.Equal(warning, Assert.Single(result.Warnings));
    }

    [Theory]
    [InlineData(NfoDocumentLoadStatus.Missing)]
    [InlineData(NfoDocumentLoadStatus.MalformedXml)]
    [InlineData(NfoDocumentLoadStatus.UnexpectedRootElement)]
    [InlineData(NfoDocumentLoadStatus.NamespaceNotSupported)]
    [InlineData(NfoDocumentLoadStatus.UnsupportedEncoding)]
    [InlineData(NfoDocumentLoadStatus.AccessFailed)]
    [InlineData(NfoDocumentLoadStatus.Canceled)]
    public void FailureResultHasNoDocumentDetails(NfoDocumentLoadStatus status)
    {
        NfoFileSnapshot? snapshot = status switch
        {
            NfoDocumentLoadStatus.Missing => NfoFileSnapshot.Missing,
            NfoDocumentLoadStatus.AccessFailed or NfoDocumentLoadStatus.Canceled => null,
            _ => CreateExistingSnapshot(),
        };
        NfoDocumentLoadResult<ShowNfoMetadata> result =
            NfoDocumentLoadResult.CreateFailure<ShowNfoMetadata>(status, snapshot);

        Assert.False(result.IsValid);
        Assert.Equal(status, result.Status);
        Assert.Null(result.Metadata);
        Assert.Null(result.Format);
        Assert.Same(snapshot, result.Snapshot);
        Assert.Empty(result.Warnings);
    }

    [Fact]
    public void FailureResultRejectsValidStatus()
    {
        Assert.Throws<ArgumentException>(
            () => NfoDocumentLoadResult.CreateFailure<ShowNfoMetadata>(
                NfoDocumentLoadStatus.Valid));
    }

    [Theory]
    [InlineData(NfoDocumentLoadStatus.MalformedXml)]
    [InlineData(NfoDocumentLoadStatus.UnexpectedRootElement)]
    [InlineData(NfoDocumentLoadStatus.NamespaceNotSupported)]
    [InlineData(NfoDocumentLoadStatus.UnsupportedEncoding)]
    public void ParsedFailureRequiresExistingSnapshot(
        NfoDocumentLoadStatus status)
    {
        Assert.Throws<ArgumentException>(
            () => NfoDocumentLoadResult.CreateFailure<ShowNfoMetadata>(status));
        Assert.Throws<ArgumentException>(
            () => NfoDocumentLoadResult.CreateFailure<ShowNfoMetadata>(
                status,
                NfoFileSnapshot.Missing));
    }

    [Theory]
    [InlineData(NfoDocumentLoadStatus.AccessFailed)]
    [InlineData(NfoDocumentLoadStatus.Canceled)]
    public void UnreadFailureRejectsSnapshot(NfoDocumentLoadStatus status)
    {
        Assert.Throws<ArgumentException>(
            () => NfoDocumentLoadResult.CreateFailure<ShowNfoMetadata>(
                status,
                CreateExistingSnapshot()));
    }

    private static NfoFileSnapshot CreateExistingSnapshot()
    {
        return NfoFileSnapshot.CreateExisting(
            length: 3,
            DateTimeOffset.UnixEpoch,
            new string('A', 64));
    }
}
