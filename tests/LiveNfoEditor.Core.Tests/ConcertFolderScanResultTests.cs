using LiveNfoEditor.Core.Models;
using LiveNfoEditor.Core.Parsing;
using LiveNfoEditor.Core.Scanning;

namespace LiveNfoEditor.Core.Tests;

public sealed class ConcertFolderScanResultTests
{
    [Fact]
    public void SuccessResultSnapshotsFilesInSessionOrder()
    {
        var parser = new EpisodeFilenameParser();
        var episode = new EpisodeMetadata(parser.Parse("Concert DAY1.mkv"));
        var session = new ConcertEditSession(
            @"X:\Concert",
            new ShowMetadata("Concert"),
            [episode]);
        var scannedFile = new ScannedEpisodeFile(
            episode,
            @"X:\Concert\Concert DAY1.mkv",
            @"X:\Concert\Concert DAY1.nfo");
        var source = new List<ScannedEpisodeFile> { scannedFile };

        ConcertFolderScanResult result = ConcertFolderScanResult.CreateSuccess(
            session,
            source);
        source.Clear();

        Assert.True(result.IsSuccess);
        Assert.Equal(ConcertFolderScanStatus.Success, result.Status);
        Assert.Same(session, result.Session);
        Assert.Same(scannedFile, Assert.Single(result.EpisodeFiles));
    }

    [Fact]
    public void SuccessResultRejectsFilesThatDoNotMatchSessionOrder()
    {
        var parser = new EpisodeFilenameParser();
        var dayOne = new EpisodeMetadata(parser.Parse("Concert DAY1.mkv"));
        var dayTwo = new EpisodeMetadata(parser.Parse("Concert DAY2.strm"));
        var session = new ConcertEditSession(
            @"X:\Concert",
            new ShowMetadata("Concert"),
            [dayTwo, dayOne]);
        ScannedEpisodeFile[] reversedFiles =
        [
            new(
                dayTwo,
                @"X:\Concert\Concert DAY2.strm",
                @"X:\Concert\Concert DAY2.nfo"),
            new(
                dayOne,
                @"X:\Concert\Concert DAY1.mkv",
                @"X:\Concert\Concert DAY1.nfo"),
        ];

        Assert.Throws<ArgumentException>(
            () => ConcertFolderScanResult.CreateSuccess(session, reversedFiles));
    }

    [Theory]
    [InlineData(ConcertFolderScanStatus.DirectoryNotFound)]
    [InlineData(ConcertFolderScanStatus.PathIsNotDirectory)]
    [InlineData(ConcertFolderScanStatus.DirectoryAccessFailed)]
    [InlineData(ConcertFolderScanStatus.Canceled)]
    public void FailureResultHasNoSessionOrFileDetails(ConcertFolderScanStatus status)
    {
        ConcertFolderScanResult result = ConcertFolderScanResult.CreateFailure(status);

        Assert.False(result.IsSuccess);
        Assert.Equal(status, result.Status);
        Assert.Null(result.Session);
        Assert.Empty(result.EpisodeFiles);
    }

    [Fact]
    public void FailureResultRejectsSuccessStatus()
    {
        Assert.Throws<ArgumentException>(
            () => ConcertFolderScanResult.CreateFailure(
                ConcertFolderScanStatus.Success));
    }
}
