namespace LiveNfoEditor.Core.Parsing;

public sealed record EpisodeFilenameParseResult
{
    public EpisodeFilenameParseResult(string fileName, int? dayNumber, int? partNumber)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);

        FileName = fileName;
        DayNumber = dayNumber;
        PartNumber = partNumber;
    }

    public string FileName { get; }

    public int? DayNumber { get; }

    public int? PartNumber { get; }

    public bool IsGrouped => DayNumber.HasValue;

    public EpisodeFilenameGroupingKind GroupingKind => DayNumber.HasValue
        ? EpisodeFilenameGroupingKind.Day
        : PartNumber.HasValue
            ? EpisodeFilenameGroupingKind.PartOnly
            : EpisodeFilenameGroupingKind.None;
}
