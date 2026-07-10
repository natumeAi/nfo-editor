using System.Text;
using LiveNfoEditor.Core.Nfo;
using LiveNfoEditor.Infrastructure.Nfo;

namespace LiveNfoEditor.Infrastructure.Tests;

[Trait(TestTraits.TestType, TestTraits.Unit)]
public sealed class NfoSaveRequestValidatorTests
{
    private static readonly NfoFileSnapshot Snapshot = NfoFileSnapshot.CreateExisting(
        length: 3,
        DateTimeOffset.UnixEpoch,
        new string('A', 64));

    [Fact]
    public void ValidChangedCandidatePassesWithoutFileAccess()
    {
        var validator = CreateValidator();

        NfoSavePreflightResult result = validator.Validate(CreateRequest(
            CreateCandidate("<tvshow><title>Concert</title></tvshow>")));

        Assert.True(result.IsValid);
        Assert.Equal(NfoSavePreflightStatus.Valid, result.Status);
        Assert.Null(result.CandidateValidationStatus);
    }

    [Fact]
    public void UnchangedCandidateIsExcludedWithoutFileAccess()
    {
        NfoDocumentChangeResult candidate = NfoDocumentChangeResult.CreateSuccess(
            NfoDocumentChangeStatus.Unchanged,
            Encoding.UTF8.GetBytes("<tvshow><title>Concert</title></tvshow>"),
            CreateFormat(),
            sourceSnapshot: Snapshot);

        NfoSavePreflightResult result = CreateValidator().Validate(
            CreateRequest(candidate));

        Assert.Equal(NfoSavePreflightStatus.NoChanges, result.Status);
    }

    [Theory]
    [InlineData(@"X:\Outside\tvshow.nfo")]
    [InlineData(@"X:\Concert\entry.mkv")]
    [InlineData(@"X:\Concert\entry.strm")]
    public void InvalidPathIsRejectedBeforeCandidateValidation(string targetPath)
    {
        var request = new NfoSaveRequest(
            @"X:\Concert",
            targetPath,
            NfoDocumentKind.Show,
            CreateCandidate("<tvshow><title>Concert</title></tvshow>"),
            Snapshot);

        NfoSavePreflightResult result = CreateValidator().Validate(request);

        Assert.Equal(NfoSavePreflightStatus.InvalidPath, result.Status);
    }

    [Fact]
    public void MissingCandidateSourceSnapshotIsInvalid()
    {
        NfoDocumentChangeResult candidate = NfoDocumentChangeResult.CreateSuccess(
            NfoDocumentChangeStatus.Updated,
            Encoding.UTF8.GetBytes("<tvshow><title>Concert</title></tvshow>"),
            CreateFormat());

        NfoSavePreflightResult result = CreateValidator().Validate(
            CreateRequest(candidate));

        Assert.Equal(NfoSavePreflightStatus.InvalidCandidate, result.Status);
        Assert.Null(result.CandidateValidationStatus);
    }

    [Theory]
    [InlineData(
        "<tvshow>",
        NfoCandidateValidationStatus.MalformedXml)]
    [InlineData(
        "<episodedetails><title>Wrong</title><season>1</season>" +
        "<episode>1</episode></episodedetails>",
        NfoCandidateValidationStatus.UnexpectedRootElement)]
    [InlineData(
        "<tvshow xmlns=\"urn:test\"><title>Wrong</title></tvshow>",
        NfoCandidateValidationStatus.NamespaceNotSupported)]
    [InlineData(
        "<tvshow><title> </title></tvshow>",
        NfoCandidateValidationStatus.InvalidMetadata)]
    public void InvalidCandidatePreservesStructuredValidationDetail(
        string xml,
        NfoCandidateValidationStatus expectedStatus)
    {
        var request = new NfoSaveRequest(
            @"X:\Concert",
            @"X:\Concert\tvshow.nfo",
            NfoDocumentKind.Show,
            CreateCandidate(xml),
            Snapshot,
            NfoSaveConflictResolution.ForceOverwrite);

        NfoSavePreflightResult result = CreateValidator().Validate(request);

        Assert.Equal(NfoSavePreflightStatus.InvalidCandidate, result.Status);
        Assert.Equal(expectedStatus, result.CandidateValidationStatus);
    }

    private static NfoSaveRequestValidator CreateValidator()
    {
        return new NfoSaveRequestValidator(
            new NfoDocumentService(new RejectingFileSystem()));
    }

    private static NfoSaveRequest CreateRequest(NfoDocumentChangeResult candidate)
    {
        return new NfoSaveRequest(
            @"X:\Concert",
            @"X:\Concert\tvshow.nfo",
            NfoDocumentKind.Show,
            candidate,
            Snapshot);
    }

    private static NfoDocumentChangeResult CreateCandidate(string xml)
    {
        return NfoDocumentChangeResult.CreateSuccess(
            NfoDocumentChangeStatus.Updated,
            Encoding.UTF8.GetBytes(xml),
            CreateFormat(),
            sourceSnapshot: Snapshot);
    }

    private static NfoDocumentFormat CreateFormat()
    {
        return new NfoDocumentFormat(
            NfoTextEncoding.Utf8,
            HasByteOrderMark: false,
            NfoNewLineStyle.None);
    }

    private sealed class RejectingFileSystem : INfoFileSystem
    {
        public Task<NfoFileContent?> ReadFileAsync(
            string filePath,
            CancellationToken cancellationToken)
        {
            throw new InvalidOperationException("Preflight must not access the file system.");
        }
    }
}
