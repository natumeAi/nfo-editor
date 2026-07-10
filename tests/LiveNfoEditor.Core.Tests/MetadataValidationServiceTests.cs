using LiveNfoEditor.Core.Models;
using LiveNfoEditor.Core.Parsing;
using LiveNfoEditor.Core.Validation;

namespace LiveNfoEditor.Core.Tests;

public sealed class MetadataValidationServiceTests
{
    private readonly EpisodeFilenameParser parser = new();
    private readonly MetadataValidationService service = new();

    [Fact]
    public void ValidMetadataProducesNoIssues()
    {
        var show = new ShowMetadata("演唱会")
        {
            Year = 2025,
        };
        EpisodeMetadata episode = CreateEpisode("演唱会 DAY1.mkv", "第一日");
        var session = new ConcertEditSession(@"X:\演唱会", show, [episode]);

        IReadOnlyList<ValidationIssue> issues = service.Validate(session);

        Assert.Empty(issues);
    }

    [Theory]
    [InlineData(true, "", ValidationIssueCode.ShowTitleRequired)]
    [InlineData(true, " ", ValidationIssueCode.ShowTitleRequired)]
    [InlineData(true, "\t", ValidationIssueCode.ShowTitleRequired)]
    [InlineData(false, "", ValidationIssueCode.EpisodeTitleRequired)]
    [InlineData(false, " ", ValidationIssueCode.EpisodeTitleRequired)]
    [InlineData(false, "\t", ValidationIssueCode.EpisodeTitleRequired)]
    public void RequiredTitlesMustContainNonWhitespaceCharacters(
        bool validateShowTitle,
        string title,
        ValidationIssueCode expectedCode)
    {
        EpisodeMetadata episode = CreateEpisode(
            "演唱会 DAY1.mkv",
            validateShowTitle ? "第一日" : title);
        var session = new ConcertEditSession(
            @"X:\演唱会",
            new ShowMetadata(validateShowTitle ? title : "演唱会"),
            [episode]);

        ValidationIssue issue = Assert.Single(service.Validate(session));

        Assert.Equal(expectedCode, issue.Code);
        Assert.Equal(ValidationIssueSeverity.Error, issue.Severity);
        if (validateShowTitle)
        {
            Assert.Null(issue.TargetFileName);
            Assert.Null(issue.TargetDayNumber);
        }
        else
        {
            Assert.Equal(episode.VideoFileName, issue.TargetFileName);
        }
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData(1000, true)]
    [InlineData(2025, true)]
    [InlineData(9999, true)]
    [InlineData(-1, false)]
    [InlineData(0, false)]
    [InlineData(999, false)]
    [InlineData(10000, false)]
    public void OptionalYearMustBeExactlyFourDigits(int? year, bool expectedValid)
    {
        ConcertEditSession session = CreateSessionWithYear(year);

        IReadOnlyList<ValidationIssue> issues = service.Validate(session);
        if (expectedValid)
        {
            Assert.DoesNotContain(
                issues,
                issue => issue.Code == ValidationIssueCode.InvalidShowYear);
        }
        else
        {
            ValidationIssue issue = Assert.Single(issues);
            Assert.Equal(ValidationIssueCode.InvalidShowYear, issue.Code);
            Assert.Equal(ValidationIssueSeverity.Error, issue.Severity);
        }
    }

    [Fact]
    public void MixedDayWarningIsRecomputedAfterEditingAndResetting()
    {
        EpisodeMetadata first = CreateEpisode(
            "演唱会 DAY1 PART1.mkv",
            "第一部分",
            new DateOnly(2025, 5, 1));
        EpisodeMetadata second = CreateEpisode(
            "演唱会 DAY1 PART2.mkv",
            "第二部分",
            new DateOnly(2025, 5, 2));
        ConcertEditSession session = new(
            @"X:\演唱会",
            new ShowMetadata("演唱会"),
            [first, second]);
        DayGroup group = Assert.Single(session.DayGroups);

        ValidationIssue mixedIssue = Assert.Single(service.Validate(session));
        Assert.Equal(ValidationIssueCode.MixedDayDates, mixedIssue.Code);
        Assert.Equal(ValidationIssueSeverity.Warning, mixedIssue.Severity);
        Assert.Equal(1, mixedIssue.TargetDayNumber);
        Assert.Null(mixedIssue.TargetFileName);

        group.SetAiredDate(new DateOnly(2025, 6, 1));
        Assert.Empty(service.Validate(session));

        group.ResetAiredDate();
        Assert.Equal(
            ValidationIssueCode.MixedDayDates,
            Assert.Single(service.Validate(session)).Code);
    }

    [Fact]
    public void ValidationReflectsMetadataEditsMadeAfterTheSessionWasCreated()
    {
        ShowMetadata show = new("演唱会") { Year = 2025 };
        EpisodeMetadata episode = CreateEpisode("演唱会 DAY1.mkv", "第一日");
        var session = new ConcertEditSession(@"X:\演唱会", show, [episode]);
        Assert.Empty(service.Validate(session));

        show.Title = " ";
        show.Year = 999;
        episode.Title = "";

        Assert.Equal(3, service.Validate(session).Count);
    }

    private ConcertEditSession CreateSessionWithYear(int? year)
    {
        var show = new ShowMetadata("演唱会")
        {
            Year = year,
        };

        return new ConcertEditSession(
            @"X:\演唱会",
            show,
            [CreateEpisode("演唱会 DAY1.mkv", "第一日")]);
    }

    private EpisodeMetadata CreateEpisode(
        string fileName,
        string title,
        DateOnly? airedDate = null)
    {
        return new EpisodeMetadata(parser.Parse(fileName), title, airedDate);
    }
}
