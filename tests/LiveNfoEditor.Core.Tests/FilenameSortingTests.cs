using LiveNfoEditor.Core.Parsing;

namespace LiveNfoEditor.Core.Tests;

public sealed class FilenameSortingTests
{
    private readonly EpisodeFilenameParser parser = new();

    [Fact]
    public void GroupedFilesSortDayTwoBeforeDayTen()
    {
        string[] sorted = SortGrouped("演唱会 DAY10.mkv", "演唱会 DAY2.mkv");

        Assert.Equal(["演唱会 DAY2.mkv", "演唱会 DAY10.mkv"], sorted);
    }

    [Fact]
    public void GroupedFilesSortNoPartBeforeNumberedParts()
    {
        string[] sorted = SortGrouped(
            "演唱会 DAY2 PART10.mkv",
            "演唱会 DAY2 PART2.mkv",
            "演唱会 DAY2.mkv");

        Assert.Equal(
            ["演唱会 DAY2.mkv", "演唱会 DAY2 PART2.mkv", "演唱会 DAY2 PART10.mkv"],
            sorted);
    }

    [Fact]
    public void DuplicateDayAndPartUseTheFullFilenameAsANaturalTieBreaker()
    {
        string[] sorted = SortGrouped(
            "演唱会 10 DAY1 PART1.mkv",
            "演唱会 2 DAY01 PART01.mkv");

        Assert.Equal(
            ["演唱会 2 DAY01 PART01.mkv", "演唱会 10 DAY1 PART1.mkv"],
            sorted);
    }

    [Fact]
    public void DuplicateDayWithoutPartUsesTheFullFilenameAsANaturalTieBreaker()
    {
        string[] sorted = SortGrouped(
            "演唱会 10 DAY1.mkv",
            "演唱会 2 DAY01.mkv");

        Assert.Equal(["演唱会 2 DAY01.mkv", "演唱会 10 DAY1.mkv"], sorted);
    }

    [Fact]
    public void NaturalFilenameSortingWorksForUngroupedFiles()
    {
        string[] fileNames = ["演唱会 特典10.mkv", "演唱会 特典2.mkv"];

        string[] sorted = fileNames
            .OrderBy(fileName => fileName, NaturalFileNameComparer.Instance)
            .ToArray();

        Assert.Equal(["演唱会 特典2.mkv", "演唱会 特典10.mkv"], sorted);
    }

    [Fact]
    public void IdenticalFilenamesKeepTheirInputOrder()
    {
        EpisodeFilenameParseResult first = parser.Parse("演唱会 DAY1 PART1.mkv");
        EpisodeFilenameParseResult second = parser.Parse("演唱会 DAY1 PART1.mkv");

        EpisodeFilenameParseResult[] sorted = new[] { second, first }
            .OrderBy(result => result, GroupedEpisodeFilenameComparer.Instance)
            .ToArray();

        Assert.Same(second, sorted[0]);
        Assert.Same(first, sorted[1]);
    }

    private string[] SortGrouped(params string[] fileNames)
    {
        return fileNames
            .Select(parser.Parse)
            .OrderBy(result => result, GroupedEpisodeFilenameComparer.Instance)
            .Select(result => result.FileName)
            .ToArray();
    }
}
