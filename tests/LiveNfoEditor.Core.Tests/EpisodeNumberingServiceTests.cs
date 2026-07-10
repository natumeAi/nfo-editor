using LiveNfoEditor.Core.Models;
using LiveNfoEditor.Core.Numbering;
using LiveNfoEditor.Core.Parsing;

namespace LiveNfoEditor.Core.Tests;

public sealed class EpisodeNumberingServiceTests
{
    private readonly EpisodeFilenameParser parser = new();
    private readonly EpisodeNumberingService service = new();

    [Fact]
    public void AssignMissingNumbersPreservesEveryExistingPositiveNumber()
    {
        EpisodeMetadata first = CreateEpisode("演唱会 DAY1.mkv", 2, 7);
        EpisodeMetadata second = CreateEpisode("演唱会 DAY2.mkv", 1, 4);
        ConcertEditSession session = CreateSession(first, second);

        EpisodeNumberingResult result = service.AssignMissingNumbers(session);

        Assert.Equal(2, first.SeasonNumber);
        Assert.Equal(7, first.EpisodeNumber);
        Assert.Equal(1, second.SeasonNumber);
        Assert.Equal(4, second.EpisodeNumber);
        Assert.False(result.HasChanges);
        Assert.False(result.HasErrors);
        Assert.Empty(result.ValidationIssues);
    }

    [Fact]
    public void AssignMissingNumbersDoesNotCorrectExistingNumbersInReverseFileOrder()
    {
        EpisodeMetadata first = CreateEpisode("演唱会 DAY1.mkv", 1, 10);
        EpisodeMetadata second = CreateEpisode("演唱会 DAY2.mkv", 1, 1);
        ConcertEditSession session = CreateSession(second, first);

        EpisodeNumberingResult result = service.AssignMissingNumbers(session);

        Assert.Equal(10, first.EpisodeNumber);
        Assert.Equal(1, second.EpisodeNumber);
        Assert.False(result.HasChanges);
        Assert.Empty(result.ValidationIssues);
    }

    [Fact]
    public void NonPositiveNumbersAreTreatedAsMissingInsteadOfBeingPreserved()
    {
        EpisodeMetadata episode = CreateEpisode("演唱会 DAY1.mkv", 0, -1);
        ConcertEditSession session = CreateSession(episode);

        EpisodeNumberingResult result = service.AssignMissingNumbers(session);

        Assert.Equal(1, episode.SeasonNumber);
        Assert.Equal(1, episode.EpisodeNumber);
        Assert.Same(episode, Assert.Single(result.ChangedEpisodes));
        Assert.Empty(result.ValidationIssues);
    }

    [Fact]
    public void AssignMissingSeasonDefaultsToOneAndKeepsTheEpisodeNumber()
    {
        EpisodeMetadata episode = CreateEpisode("演唱会 DAY1.mkv", null, 5);
        ConcertEditSession session = CreateSession(episode);

        EpisodeNumberingResult result = service.AssignMissingNumbers(session);

        Assert.Equal(1, episode.SeasonNumber);
        Assert.Equal(5, episode.EpisodeNumber);
        Assert.Same(episode, Assert.Single(result.ChangedEpisodes));
        Assert.Empty(result.ValidationIssues);
    }

    [Fact]
    public void DefaultedSeasonReportsAConflictInsteadOfChangingTheEpisodeNumber()
    {
        EpisodeMetadata existing = CreateEpisode("演唱会 DAY1.mkv", 1, 2);
        EpisodeMetadata missingSeason = CreateEpisode("演唱会 DAY2.mkv", null, 2);
        ConcertEditSession session = CreateSession(existing, missingSeason);

        EpisodeNumberingResult result = service.AssignMissingNumbers(session);

        Assert.Equal(1, existing.SeasonNumber);
        Assert.Equal(2, existing.EpisodeNumber);
        Assert.Equal(1, missingSeason.SeasonNumber);
        Assert.Equal(2, missingSeason.EpisodeNumber);
        Assert.True(result.HasErrors);
        Assert.Equal(
            [existing.VideoFileName, missingSeason.VideoFileName],
            result.ValidationIssues.Select(issue => issue.TargetFileName));
        Assert.All(
            result.ValidationIssues,
            issue => AssertIssue(
                issue,
                ValidationIssueCode.EpisodeNumberConflict,
                ValidationIssueSeverity.Error));
    }

    [Fact]
    public void AssignMissingEpisodeUsesTheGapWithinItsSeason()
    {
        EpisodeMetadata first = CreateEpisode("演唱会 DAY1 PART1.mkv", 1, 1);
        EpisodeMetadata missing = CreateEpisode("演唱会 DAY1 PART2.mkv", 1, null);
        EpisodeMetadata third = CreateEpisode("演唱会 DAY1 PART3.mkv", 1, 3);
        EpisodeMetadata anotherSeason = CreateEpisode("演唱会 DAY2.mkv", 2, 2);
        ConcertEditSession session = CreateSession(third, anotherSeason, missing, first);

        EpisodeNumberingResult result = service.AssignMissingNumbers(session);

        Assert.Equal(2, missing.EpisodeNumber);
        Assert.Equal(2, anotherSeason.EpisodeNumber);
        Assert.Same(missing, Assert.Single(result.ChangedEpisodes));
        Assert.Empty(result.ValidationIssues);
    }

    [Fact]
    public void AssignAllMissingNumbersUsesUnifiedDayAndPartOrderForMkvAndStrm()
    {
        EpisodeMetadata dayTwoPartTwo = CreateEpisode("演唱会 DAY2 PART2.strm");
        EpisodeMetadata dayOnePartTwo = CreateEpisode("演唱会 DAY1 PART2.mkv");
        EpisodeMetadata dayTwoPartOne = CreateEpisode("演唱会 DAY2 PART1.mkv");
        EpisodeMetadata dayOnePartOne = CreateEpisode("演唱会 DAY1 PART1.STRM");
        ConcertEditSession session = CreateSession(
            dayTwoPartTwo,
            dayOnePartTwo,
            dayTwoPartOne,
            dayOnePartOne);

        EpisodeNumberingResult result = service.AssignMissingNumbers(session);

        Assert.Equal(
            [
                dayOnePartOne.VideoFileName,
                dayOnePartTwo.VideoFileName,
                dayTwoPartOne.VideoFileName,
                dayTwoPartTwo.VideoFileName,
            ],
            session.Episodes.Select(episode => episode.VideoFileName));
        Assert.All(session.Episodes, episode => Assert.Equal(1, episode.SeasonNumber));
        Assert.Equal([1, 2, 3, 4], session.Episodes.Select(episode => episode.EpisodeNumber));
        Assert.Equal(session.Episodes, result.ChangedEpisodes);
        Assert.Empty(result.ValidationIssues);
    }

    [Fact]
    public void FindNumberConflictsUsesTheSeasonAndEpisodeTuple()
    {
        EpisodeMetadata firstConflict = CreateEpisode("演唱会 DAY1.mkv", 1, 1);
        EpisodeMetadata secondConflict = CreateEpisode("演唱会 DAY2.mkv", 1, 1);
        EpisodeMetadata sameEpisodeOtherSeason = CreateEpisode("演唱会 DAY3.mkv", 2, 1);
        ConcertEditSession session = CreateSession(
            sameEpisodeOtherSeason,
            secondConflict,
            firstConflict);

        IReadOnlyList<ValidationIssue> issues = service.FindNumberConflicts(session);

        Assert.Equal(
            [firstConflict.VideoFileName, secondConflict.VideoFileName],
            issues.Select(issue => issue.TargetFileName));
        Assert.All(
            issues,
            issue => AssertIssue(
                issue,
                ValidationIssueCode.EpisodeNumberConflict,
                ValidationIssueSeverity.Error));
    }

    [Fact]
    public void AssignMissingEpisodeFallsBackToThisSeasonsMaximumAndWarns()
    {
        EpisodeMetadata first = CreateEpisode("演唱会 DAY1 PART1.mkv", 1, 1);
        EpisodeMetadata missing = CreateEpisode("演唱会 DAY1 PART2.mkv", 1, null);
        EpisodeMetadata second = CreateEpisode("演唱会 DAY1 PART3.mkv", 1, 2);
        EpisodeMetadata otherSeason = CreateEpisode("演唱会 DAY2.mkv", 2, 99);
        ConcertEditSession session = CreateSession(otherSeason, second, missing, first);

        EpisodeNumberingResult result = service.AssignMissingNumbers(session);

        Assert.Equal(3, missing.EpisodeNumber);
        ValidationIssue issue = Assert.Single(result.ValidationIssues);
        Assert.Equal(missing.VideoFileName, issue.TargetFileName);
        AssertIssue(
            issue,
            ValidationIssueCode.EpisodeNumberOrderMismatch,
            ValidationIssueSeverity.Warning);
    }

    [Fact]
    public void FallbackUsesTheLaterMaximumFromTheSameSeason()
    {
        EpisodeMetadata first = CreateEpisode("演唱会 DAY1 PART1.mkv", 1, 1);
        EpisodeMetadata missing = CreateEpisode("演唱会 DAY1 PART2.mkv", 1, null);
        EpisodeMetadata second = CreateEpisode("演唱会 DAY1 PART3.mkv", 1, 2);
        EpisodeMetadata tenth = CreateEpisode("演唱会 DAY1 PART4.mkv", 1, 10);
        ConcertEditSession session = CreateSession(tenth, missing, first, second);

        EpisodeNumberingResult result = service.AssignMissingNumbers(session);

        Assert.Equal(11, missing.EpisodeNumber);
        ValidationIssue issue = Assert.Single(result.ValidationIssues);
        AssertIssue(
            issue,
            ValidationIssueCode.EpisodeNumberOrderMismatch,
            ValidationIssueSeverity.Warning);
    }

    [Fact]
    public void MultipleMissingEpisodesUseTheRemainingGapBeforeFallingBack()
    {
        EpisodeMetadata first = CreateEpisode("演唱会 DAY1 PART1.mkv", 1, 1);
        EpisodeMetadata firstMissing = CreateEpisode("演唱会 DAY1 PART2.mkv", 1, null);
        EpisodeMetadata secondMissing = CreateEpisode("演唱会 DAY1 PART3.mkv", 1, null);
        EpisodeMetadata third = CreateEpisode("演唱会 DAY1 PART4.mkv", 1, 3);
        ConcertEditSession session = CreateSession(
            third,
            secondMissing,
            first,
            firstMissing);

        EpisodeNumberingResult result = service.AssignMissingNumbers(session);

        Assert.Equal(2, firstMissing.EpisodeNumber);
        Assert.Equal(4, secondMissing.EpisodeNumber);
        ValidationIssue issue = Assert.Single(result.ValidationIssues);
        Assert.Equal(secondMissing.VideoFileName, issue.TargetFileName);
        AssertIssue(
            issue,
            ValidationIssueCode.EpisodeNumberOrderMismatch,
            ValidationIssueSeverity.Warning);
    }

    [Fact]
    public void MissingEpisodesBeforeTheFirstAnchorUseTheAvailableLeadingNumbers()
    {
        EpisodeMetadata firstMissing = CreateEpisode("演唱会 DAY1 PART1.mkv", 1, null);
        EpisodeMetadata secondMissing = CreateEpisode("演唱会 DAY1 PART2.mkv", 1, null);
        EpisodeMetadata third = CreateEpisode("演唱会 DAY1 PART3.mkv", 1, 3);
        ConcertEditSession session = CreateSession(third, secondMissing, firstMissing);

        EpisodeNumberingResult result = service.AssignMissingNumbers(session);

        Assert.Equal(1, firstMissing.EpisodeNumber);
        Assert.Equal(2, secondMissing.EpisodeNumber);
        Assert.Empty(result.ValidationIssues);
    }

    [Fact]
    public void MissingEpisodeBetweenReverseAnchorsFallsBackAfterTheMaximum()
    {
        EpisodeMetadata fifth = CreateEpisode("演唱会 DAY1 PART1.mkv", 1, 5);
        EpisodeMetadata missing = CreateEpisode("演唱会 DAY1 PART2.mkv", 1, null);
        EpisodeMetadata third = CreateEpisode("演唱会 DAY1 PART3.mkv", 1, 3);
        ConcertEditSession session = CreateSession(third, missing, fifth);

        EpisodeNumberingResult result = service.AssignMissingNumbers(session);

        Assert.Equal(5, fifth.EpisodeNumber);
        Assert.Equal(6, missing.EpisodeNumber);
        Assert.Equal(3, third.EpisodeNumber);
        ValidationIssue issue = Assert.Single(result.ValidationIssues);
        AssertIssue(
            issue,
            ValidationIssueCode.EpisodeNumberOrderMismatch,
            ValidationIssueSeverity.Warning);
    }

    [Fact]
    public void MissingEpisodeAvoidsOccupiedNumbersWhileExistingConflictsRemainErrors()
    {
        EpisodeMetadata firstConflict = CreateEpisode("演唱会 DAY1 PART1.mkv", 1, 1);
        EpisodeMetadata missing = CreateEpisode("演唱会 DAY1 PART2.mkv", 1, null);
        EpisodeMetadata secondConflict = CreateEpisode("演唱会 DAY1 PART3.mkv", 1, 1);
        ConcertEditSession session = CreateSession(secondConflict, missing, firstConflict);

        EpisodeNumberingResult result = service.AssignMissingNumbers(session);

        Assert.Equal(2, missing.EpisodeNumber);
        Assert.Equal(3, result.ValidationIssues.Count);
        Assert.Contains(
            result.ValidationIssues,
            issue =>
                issue.Code == ValidationIssueCode.EpisodeNumberOrderMismatch &&
                issue.TargetFileName == missing.VideoFileName);
        Assert.Equal(
            2,
            result.ValidationIssues.Count(
                issue => issue.Code == ValidationIssueCode.EpisodeNumberConflict));
        Assert.True(result.HasErrors);
    }

    [Fact]
    public void AssignmentReportsAnErrorInsteadOfOverflowingIntMaxValue()
    {
        EpisodeMetadata maximum = CreateEpisode("演唱会 DAY1 PART1.mkv", 1, int.MaxValue);
        EpisodeMetadata missing = CreateEpisode("演唱会 DAY1 PART2.mkv", 1, null);
        ConcertEditSession session = CreateSession(missing, maximum);

        EpisodeNumberingResult result = service.AssignMissingNumbers(session);

        Assert.Equal(int.MaxValue, maximum.EpisodeNumber);
        Assert.Null(missing.EpisodeNumber);
        ValidationIssue issue = Assert.Single(result.ValidationIssues);
        Assert.Equal(missing.VideoFileName, issue.TargetFileName);
        AssertIssue(
            issue,
            ValidationIssueCode.EpisodeNumberUnavailable,
            ValidationIssueSeverity.Error);
        Assert.True(result.HasErrors);
    }

    [Fact]
    public void MissingEpisodeAfterTheLastAnchorAppendsWithoutAWarning()
    {
        EpisodeMetadata tenth = CreateEpisode("演唱会 DAY1 PART1.mkv", 1, 10);
        EpisodeMetadata missing = CreateEpisode("演唱会 DAY1 PART2.mkv", 1, null);
        ConcertEditSession session = CreateSession(missing, tenth);

        EpisodeNumberingResult result = service.AssignMissingNumbers(session);

        Assert.Equal(11, missing.EpisodeNumber);
        Assert.Empty(result.ValidationIssues);
    }

    private static ConcertEditSession CreateSession(params EpisodeMetadata[] episodes)
    {
        return new ConcertEditSession(@"X:\演唱会", new ShowMetadata("演唱会"), episodes);
    }

    private EpisodeMetadata CreateEpisode(
        string fileName,
        int? seasonNumber = null,
        int? episodeNumber = null)
    {
        return new EpisodeMetadata(parser.Parse(fileName), Path.GetFileNameWithoutExtension(fileName))
        {
            SeasonNumber = seasonNumber,
            EpisodeNumber = episodeNumber,
        };
    }

    private static void AssertIssue(
        ValidationIssue issue,
        ValidationIssueCode expectedCode,
        ValidationIssueSeverity expectedSeverity)
    {
        Assert.Equal(expectedCode, issue.Code);
        Assert.Equal(expectedSeverity, issue.Severity);
    }
}
