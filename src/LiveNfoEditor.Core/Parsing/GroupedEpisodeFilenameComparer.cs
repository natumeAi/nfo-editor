namespace LiveNfoEditor.Core.Parsing;

public sealed class GroupedEpisodeFilenameComparer : IComparer<EpisodeFilenameParseResult>
{
    public static GroupedEpisodeFilenameComparer Instance { get; } = new();

    private GroupedEpisodeFilenameComparer()
    {
    }

    public int Compare(EpisodeFilenameParseResult? x, EpisodeFilenameParseResult? y)
    {
        if (ReferenceEquals(x, y))
        {
            return 0;
        }

        if (x is null)
        {
            return -1;
        }

        if (y is null)
        {
            return 1;
        }

        if (!x.IsGrouped || !y.IsGrouped)
        {
            throw new ArgumentException("Both filenames must contain a DAY marker.");
        }

        int dayResult = x.DayNumber.GetValueOrDefault().CompareTo(y.DayNumber.GetValueOrDefault());
        if (dayResult != 0)
        {
            return dayResult;
        }

        int partResult = ComparePartNumbers(x.PartNumber, y.PartNumber);
        return partResult != 0
            ? partResult
            : NaturalFileNameComparer.Instance.Compare(x.FileName, y.FileName);
    }

    private static int ComparePartNumbers(int? left, int? right)
    {
        if (left == right)
        {
            return 0;
        }

        if (!left.HasValue)
        {
            return -1;
        }

        return !right.HasValue ? 1 : left.Value.CompareTo(right.Value);
    }
}
