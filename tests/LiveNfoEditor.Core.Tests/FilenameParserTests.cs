using LiveNfoEditor.Core.Parsing;

namespace LiveNfoEditor.Core.Tests;

public sealed class FilenameParserTests
{
    private readonly EpisodeFilenameParser parser = new();

    [Theory]
    [InlineData("现场 day1 part1.mkv", 1, 1)]
    [InlineData("现场 DaY 02 PaRt 003.mkv", 2, 3)]
    [InlineData("现场 DAY-0002 PART-0003.mkv", 2, 3)]
    [InlineData("现场 DAY_02 PART_03.mkv", 2, 3)]
    [InlineData("现场-DAY-0002-PART-0003.mkv", 2, 3)]
    [InlineData("现场_DAY_02_PART_03.mkv", 2, 3)]
    public void ParseRecognizesSupportedSeparatorsAndLeadingZeroes(
        string fileName,
        int expectedDay,
        int expectedPart)
    {
        EpisodeFilenameParseResult result = parser.Parse(fileName);

        Assert.Equal(expectedDay, result.DayNumber);
        Assert.Equal(expectedPart, result.PartNumber);
        Assert.Equal(EpisodeFilenameGroupingKind.Day, result.GroupingKind);
    }

    [Theory]
    [InlineData("演唱会 DAY3 PART2.strm", 3, 2)]
    [InlineData("演唱会 DAY04 PART005.STRM", 4, 5)]
    public void ParseRecognizesDayAndPartForStrmExtensions(
        string fileName,
        int expectedDay,
        int expectedPart)
    {
        EpisodeFilenameParseResult result = parser.Parse(fileName);

        Assert.Equal(fileName, result.FileName);
        Assert.Equal(expectedDay, result.DayNumber);
        Assert.Equal(expectedPart, result.PartNumber);
        Assert.Equal(EpisodeFilenameGroupingKind.Day, result.GroupingKind);
    }

    [Fact]
    public void ParseUsesTheLastMarkerGroupNearTheEndOfTheFilename()
    {
        const string fileName = "DAY6 2024 特别篇 DAY1 PART1 回顾 DAY-02 PART_003.mkv";

        EpisodeFilenameParseResult result = parser.Parse(fileName);

        Assert.Equal(2, result.DayNumber);
        Assert.Equal(3, result.PartNumber);
    }

    [Fact]
    public void ParseLetsATrailingDayPartGroupOverrideAnEarlierPartOnlyMarker()
    {
        const string fileName = "巡演 PART9 回顾 DAY2 PART3.mkv";

        EpisodeFilenameParseResult result = parser.Parse(fileName);

        Assert.Equal(2, result.DayNumber);
        Assert.Equal(3, result.PartNumber);
    }

    [Fact]
    public void ParseIgnoresDayInsideAWordInAChineseConcertTitle()
    {
        const string fileName = "五月天 MAYDAY 2025 中文巡演 DAY_02 PART-01.mkv";

        EpisodeFilenameParseResult result = parser.Parse(fileName);

        Assert.Equal(2, result.DayNumber);
        Assert.Equal(1, result.PartNumber);
    }

    [Fact]
    public void ParseDoesNotTreatMaydayFollowedByANumberAsAGroup()
    {
        EpisodeFilenameParseResult result = parser.Parse("MAYDAY2 2025 纪念版.mkv");

        Assert.Null(result.DayNumber);
        Assert.Null(result.PartNumber);
        Assert.Equal(EpisodeFilenameGroupingKind.None, result.GroupingKind);
    }

    [Fact]
    public void ParseKeepsDayWithoutPartGrouped()
    {
        EpisodeFilenameParseResult result = parser.Parse("演唱会 DAY2.mkv");

        Assert.Equal(2, result.DayNumber);
        Assert.Null(result.PartNumber);
        Assert.True(result.IsGrouped);
    }

    [Fact]
    public void ParseKeepsPartWithoutDayUngrouped()
    {
        EpisodeFilenameParseResult result = parser.Parse("演唱会 PART 002.mkv");

        Assert.Null(result.DayNumber);
        Assert.Equal(2, result.PartNumber);
        Assert.False(result.IsGrouped);
        Assert.Equal(EpisodeFilenameGroupingKind.PartOnly, result.GroupingKind);
    }

    [Fact]
    public void ParseKeepsAFileWithoutMarkersUngrouped()
    {
        EpisodeFilenameParseResult result = parser.Parse("演唱会 2025 中文.mkv");

        Assert.Null(result.DayNumber);
        Assert.Null(result.PartNumber);
        Assert.False(result.IsGrouped);
        Assert.Equal(EpisodeFilenameGroupingKind.None, result.GroupingKind);
    }

    [Fact]
    public void ParsingMixedNamesDoesNotDropAnyEpisode()
    {
        string[] fileNames =
        [
            "演唱会 DAY1 PART1.mkv",
            "演唱会 DAY2.mkv",
            "演唱会 PART1.mkv",
            "演唱会 特典.mkv",
        ];

        EpisodeFilenameParseResult[] results = fileNames.Select(parser.Parse).ToArray();

        Assert.Equal(fileNames.Length, results.Length);
        Assert.Equal(fileNames, results.Select(result => result.FileName));
        Assert.Equal(
            [
                EpisodeFilenameGroupingKind.Day,
                EpisodeFilenameGroupingKind.Day,
                EpisodeFilenameGroupingKind.PartOnly,
                EpisodeFilenameGroupingKind.None,
            ],
            results.Select(result => result.GroupingKind));
    }
}
