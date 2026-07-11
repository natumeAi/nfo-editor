using LiveNfoEditor.Core.Models;
using LiveNfoEditor.Core.Parsing;

namespace LiveNfoEditor.Core.Tests;

public sealed class DomainModelTests
{
    [Fact]
    public void EditSessionBuildsUnifiedSortedGroupsAcrossMkvAndStrmWithoutDroppingEpisodes()
    {
        var parser = new EpisodeFilenameParser();
        EpisodeMetadata[] episodes =
        [
            CreateEpisode(parser, "演唱会 DAY10 PART1.strm"),
            CreateEpisode(parser, "演唱会 特典10.mkv"),
            CreateEpisode(parser, "演唱会 DAY2 PART10.STRM"),
            CreateEpisode(parser, "演唱会 PART2.strm"),
            CreateEpisode(parser, "演唱会 DAY2.mkv"),
            CreateEpisode(parser, "演唱会 特典2.STRM"),
            CreateEpisode(parser, "演唱会 DAY2 PART2.mkv"),
        ];

        var session = new ConcertEditSession(
            @"X:\演唱会",
            new ShowMetadata("演唱会"),
            episodes);

        Assert.Equal(
            [
                "演唱会 DAY2.mkv",
                "演唱会 DAY2 PART2.mkv",
                "演唱会 DAY2 PART10.STRM",
                "演唱会 DAY10 PART1.strm",
                "演唱会 PART2.strm",
                "演唱会 特典2.STRM",
                "演唱会 特典10.mkv",
            ],
            session.Episodes.Select(episode => episode.VideoFileName));
        Assert.Equal([2, 10], session.DayGroups.Select(group => group.DayNumber));
        Assert.Equal(
            [
                "演唱会 DAY2.mkv",
                "演唱会 DAY2 PART2.mkv",
                "演唱会 DAY2 PART10.STRM",
            ],
            session.DayGroups[0].Episodes.Select(episode => episode.VideoFileName));
        Assert.Equal(
            ["演唱会 PART2.strm", "演唱会 特典2.STRM", "演唱会 特典10.mkv"],
            session.UngroupedEpisodes.Select(episode => episode.VideoFileName));

        Assert.Collection(
            session.ValidationIssues,
            issue => AssertIssue(
                issue,
                ValidationIssueCode.PartWithoutDay,
                "演唱会 PART2.strm"),
            issue => AssertIssue(
                issue,
                ValidationIssueCode.NonConformingFilename,
                "演唱会 特典2.STRM"),
            issue => AssertIssue(
                issue,
                ValidationIssueCode.NonConformingFilename,
                "演唱会 特典10.mkv"));
    }

    [Theory]
    [InlineData("演唱会 DAY1 PART1.mkv", "演唱会 DAY1 PART1")]
    [InlineData("演唱会 DAY1 PART2.strm", "演唱会 DAY1 PART2")]
    [InlineData("演唱会 DAY1 PART3.STRM", "演唱会 DAY1 PART3")]
    public void EpisodeMetadataDefaultTitleUsesTheVideoFilenameStem(
        string fileName,
        string expectedTitle)
    {
        var parser = new EpisodeFilenameParser();

        var episode = new EpisodeMetadata(parser.Parse(fileName));

        Assert.Equal(expectedTitle, episode.Title);
    }

    [Theory]
    [InlineData("演唱会 10 DAY1.mkv", "演唱会 2 DAY01.mkv")]
    [InlineData("演唱会 10 DAY1 PART1.mkv", "演唱会 2 DAY01 PART01.mkv")]
    public void EditSessionWarnsForEveryDuplicateMarkerAndUsesNaturalTieBreaking(
        string fileName10,
        string fileName2)
    {
        var parser = new EpisodeFilenameParser();

        var session = new ConcertEditSession(
            @"X:\演唱会",
            new ShowMetadata("演唱会"),
            [CreateEpisode(parser, fileName10), CreateEpisode(parser, fileName2)]);

        Assert.Equal(
            [fileName2, fileName10],
            Assert.Single(session.DayGroups).Episodes.Select(episode => episode.VideoFileName));
        Assert.Collection(
            session.ValidationIssues,
            issue => AssertIssue(issue, ValidationIssueCode.DuplicateDayPart, fileName2),
            issue => AssertIssue(issue, ValidationIssueCode.DuplicateDayPart, fileName10));
    }

    [Fact]
    public void EditSessionBlocksCaseInsensitiveMkvAndStrmBasenameConflictsForBothFiles()
    {
        var parser = new EpisodeFilenameParser();
        EpisodeMetadata mkv = CreateEpisode(parser, "演唱会 DAY1 PART1.MKV");
        EpisodeMetadata strm = CreateEpisode(parser, "演唱会 day1 part1.strm");

        var session = new ConcertEditSession(
            @"X:\演唱会",
            new ShowMetadata("演唱会"),
            [mkv, strm]);

        ValidationIssue[] conflictIssues = session.ValidationIssues
            .Where(issue => issue.Code == ValidationIssueCode.MediaBasenameConflict)
            .ToArray();

        Assert.Equal(2, conflictIssues.Length);
        Assert.All(
            conflictIssues,
            issue => Assert.Equal(ValidationIssueSeverity.Error, issue.Severity));
        Assert.Contains(conflictIssues, issue => issue.TargetFileName == mkv.VideoFileName);
        Assert.Contains(conflictIssues, issue => issue.TargetFileName == strm.VideoFileName);
    }

    [Fact]
    public void EditSessionCopiesInputCollections()
    {
        var parser = new EpisodeFilenameParser();
        var originalEpisode = CreateEpisode(parser, "演唱会 DAY1.mkv");
        EpisodeMetadata[] episodes = [originalEpisode];
        var originalIssue = new ValidationIssue(
            ValidationIssueCode.DuplicateDayPart,
            ValidationIssueSeverity.Error,
            originalEpisode.VideoFileName);
        ValidationIssue[] issues = [originalIssue];

        var session = new ConcertEditSession(
            @"X:\演唱会",
            new ShowMetadata("演唱会"),
            episodes,
            issues);

        episodes[0] = CreateEpisode(parser, "替换 DAY2.mkv");
        issues[0] = new ValidationIssue(
            ValidationIssueCode.NonConformingFilename,
            ValidationIssueSeverity.Warning);

        Assert.Same(originalEpisode, Assert.Single(session.Episodes));
        Assert.Same(
            originalEpisode,
            Assert.Single(Assert.Single(session.DayGroups).Episodes));
        Assert.Equal(originalIssue, Assert.Single(session.ValidationIssues));
    }

    [Fact]
    public void MetadataKeepsEditableShowAndEpisodeFields()
    {
        var parser = new EpisodeFilenameParser();
        var show = new ShowMetadata("演唱会")
        {
            Year = 2025,
            Plot = "简介",
        };
        var episode = new EpisodeMetadata(
            parser.Parse("演唱会 DAY1.mkv"),
            "第一日",
            new DateOnly(2025, 5, 1))
        {
            SeasonNumber = 1,
            EpisodeNumber = 2,
        };

        var session = new ConcertEditSession(@"X:\演唱会", show, [episode]);

        Assert.Same(show, session.Show);
        Assert.Equal(@"X:\演唱会", session.ConcertDirectory);
        Assert.Equal("演唱会", session.Show.Title);
        Assert.Equal(2025, session.Show.Year);
        Assert.Equal("简介", session.Show.Plot);
        Assert.Equal("演唱会 DAY1.mkv", episode.VideoFileName);
        Assert.Equal("第一日", episode.Title);
        Assert.Equal(1, episode.SeasonNumber);
        Assert.Equal(2, episode.EpisodeNumber);
        Assert.Equal(new DateOnly(2025, 5, 1), episode.AiredDate);
    }

    [Fact]
    public void DayGroupRejectsAnEpisodeFromAnotherDay()
    {
        var parser = new EpisodeFilenameParser();
        var dayTwoEpisode = CreateEpisode(parser, "演唱会 DAY2.mkv");

        Assert.Throws<ArgumentException>(() => new DayGroup(1, [dayTwoEpisode]));
    }

    [Fact]
    public void DayGroupRejectsAnEmptyEpisodeList()
    {
        Assert.Throws<ArgumentException>(() => new DayGroup(1, []));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void EditSessionRejectsABlankConcertDirectory(string concertDirectory)
    {
        Assert.Throws<ArgumentException>(
            () => new ConcertEditSession(
                concertDirectory,
                new ShowMetadata("演唱会"),
                []));
    }

    private static EpisodeMetadata CreateEpisode(
        EpisodeFilenameParser parser,
        string fileName)
    {
        return new EpisodeMetadata(parser.Parse(fileName), Path.GetFileNameWithoutExtension(fileName));
    }

    private static void AssertIssue(
        ValidationIssue issue,
        ValidationIssueCode expectedCode,
        string expectedTargetFileName)
    {
        Assert.Equal(expectedCode, issue.Code);
        Assert.Equal(ValidationIssueSeverity.Warning, issue.Severity);
        Assert.Equal(expectedTargetFileName, issue.TargetFileName);
    }
}
