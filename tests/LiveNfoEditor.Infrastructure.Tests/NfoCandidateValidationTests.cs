using System.Text;
using LiveNfoEditor.Core.Nfo;
using LiveNfoEditor.Infrastructure.Nfo;

namespace LiveNfoEditor.Infrastructure.Tests;

[Trait(TestTraits.TestType, TestTraits.Unit)]
public sealed class NfoCandidateValidationTests
{
    [Theory]
    [InlineData(
        NfoDocumentKind.Show,
        "<tvshow><title>Concert</title><year>2025</year><plot>Encore</plot></tvshow>")]
    [InlineData(
        NfoDocumentKind.Episode,
        "<episodedetails><title>Concert DAY1 PART1</title><aired>2025-05-01</aired><season>1</season><episode>1</episode></episodedetails>")]
    public void ValidCandidateIsAccepted(NfoDocumentKind documentKind, string xml)
    {
        NfoCandidateValidationStatus status = Validate(documentKind, xml);

        Assert.Equal(NfoCandidateValidationStatus.Valid, status);
    }

    [Theory]
    [InlineData(NfoDocumentKind.Show)]
    [InlineData(NfoDocumentKind.Episode)]
    public void EmptyCandidateIsRejected(NfoDocumentKind documentKind)
    {
        NfoCandidateValidationStatus status = CreateService().ValidateCandidate(
            documentKind,
            ReadOnlyMemory<byte>.Empty);

        Assert.Equal(NfoCandidateValidationStatus.Empty, status);
    }

    [Fact]
    public void MalformedXmlIsRejected()
    {
        NfoCandidateValidationStatus status = Validate(
            NfoDocumentKind.Show,
            "<tvshow><title>Concert</tvshow>");

        Assert.Equal(NfoCandidateValidationStatus.MalformedXml, status);
    }

    [Fact]
    public void DtdIsRejected()
    {
        const string xml =
            "<!DOCTYPE tvshow [<!ENTITY title 'Concert'>]>" +
            "<tvshow><title>&title;</title></tvshow>";

        NfoCandidateValidationStatus status = Validate(NfoDocumentKind.Show, xml);

        Assert.Equal(NfoCandidateValidationStatus.MalformedXml, status);
    }

    [Theory]
    [InlineData(NfoDocumentKind.Show, "<movie><title>Concert</title></movie>")]
    [InlineData(
        NfoDocumentKind.Episode,
        "<tvshow><title>Concert</title><season>1</season><episode>1</episode></tvshow>")]
    public void UnexpectedRootElementIsRejected(
        NfoDocumentKind documentKind,
        string xml)
    {
        NfoCandidateValidationStatus status = Validate(documentKind, xml);

        Assert.Equal(NfoCandidateValidationStatus.UnexpectedRootElement, status);
    }

    [Theory]
    [InlineData(
        NfoDocumentKind.Show,
        "<tvshow xmlns=\"urn:example\"><title>Concert</title></tvshow>")]
    [InlineData(
        NfoDocumentKind.Episode,
        "<episodedetails xmlns=\"urn:example\"><title>Concert</title><season>1</season><episode>1</episode></episodedetails>")]
    public void NamespaceDocumentIsRejected(
        NfoDocumentKind documentKind,
        string xml)
    {
        NfoCandidateValidationStatus status = Validate(documentKind, xml);

        Assert.Equal(NfoCandidateValidationStatus.NamespaceNotSupported, status);
    }

    [Fact]
    public void UnsupportedDeclaredEncodingIsRejected()
    {
        byte[] candidate = Encoding.UTF8.GetBytes(
            "<?xml version=\"1.0\" encoding=\"windows-1252\"?>" +
            "<tvshow><title>Concert</title></tvshow>");

        NfoCandidateValidationStatus status = CreateService().ValidateCandidate(
            NfoDocumentKind.Show,
            candidate);

        Assert.Equal(NfoCandidateValidationStatus.UnsupportedEncoding, status);
    }

    [Theory]
    [InlineData(NfoDocumentKind.Show, "<tvshow><title>   </title></tvshow>")]
    [InlineData(
        NfoDocumentKind.Episode,
        "<episodedetails><title>   </title><season>1</season><episode>1</episode></episodedetails>")]
    public void BlankTitleIsRejected(NfoDocumentKind documentKind, string xml)
    {
        NfoCandidateValidationStatus status = Validate(documentKind, xml);

        Assert.Equal(NfoCandidateValidationStatus.InvalidMetadata, status);
    }

    [Theory]
    [InlineData("999")]
    [InlineData("10000")]
    [InlineData("20A5")]
    public void InvalidYearIsRejected(string year)
    {
        string xml = $"<tvshow><title>Concert</title><year>{year}</year></tvshow>";

        NfoCandidateValidationStatus status = Validate(NfoDocumentKind.Show, xml);

        Assert.Equal(NfoCandidateValidationStatus.InvalidMetadata, status);
    }

    [Theory]
    [InlineData("2025-02-30")]
    [InlineData("2025/05/01")]
    [InlineData("not-a-date")]
    public void InvalidAiredDateIsRejected(string aired)
    {
        string xml =
            "<episodedetails><title>Concert</title>" +
            $"<aired>{aired}</aired><season>1</season><episode>1</episode>" +
            "</episodedetails>";

        NfoCandidateValidationStatus status = Validate(NfoDocumentKind.Episode, xml);

        Assert.Equal(NfoCandidateValidationStatus.InvalidMetadata, status);
    }

    [Theory]
    [InlineData("season", "0")]
    [InlineData("season", "-1")]
    [InlineData("season", "one")]
    [InlineData("episode", "0")]
    [InlineData("episode", "-1")]
    [InlineData("episode", "one")]
    public void InvalidSeasonOrEpisodeIsRejected(string elementName, string value)
    {
        string season = elementName == "season" ? value : "1";
        string episode = elementName == "episode" ? value : "1";
        string xml =
            "<episodedetails><title>Concert</title>" +
            $"<season>{season}</season><episode>{episode}</episode>" +
            "</episodedetails>";

        NfoCandidateValidationStatus status = Validate(NfoDocumentKind.Episode, xml);

        Assert.Equal(NfoCandidateValidationStatus.InvalidMetadata, status);
    }

    [Theory]
    [InlineData(
        NfoDocumentKind.Show,
        "<tvshow><title>Concert</title><title>Encore</title><year>2025</year><year>2024</year></tvshow>")]
    [InlineData(
        NfoDocumentKind.Episode,
        "<episodedetails><title>Concert</title><title>Encore</title><aired>2025-05-01</aired><aired>2025-05-02</aired><season>1</season><season>2</season><episode>1</episode><episode>2</episode></episodedetails>")]
    public void DuplicateManagedElementsRemainValid(
        NfoDocumentKind documentKind,
        string xml)
    {
        NfoCandidateValidationStatus status = Validate(documentKind, xml);

        Assert.Equal(NfoCandidateValidationStatus.Valid, status);
    }

    private static NfoCandidateValidationStatus Validate(
        NfoDocumentKind documentKind,
        string xml)
    {
        return CreateService().ValidateCandidate(
            documentKind,
            Encoding.UTF8.GetBytes(xml));
    }

    private static NfoDocumentService CreateService()
    {
        return new NfoDocumentService(new RejectingNfoFileSystem());
    }

    private sealed class RejectingNfoFileSystem : INfoFileSystem
    {
        public Task<NfoFileContent?> ReadFileAsync(
            string filePath,
            CancellationToken cancellationToken)
        {
            throw new InvalidOperationException(
                "Candidate validation must not read from the file system.");
        }
    }
}
