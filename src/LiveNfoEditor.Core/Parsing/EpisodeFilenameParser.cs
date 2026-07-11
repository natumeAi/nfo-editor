using System.Globalization;
using System.Text.RegularExpressions;

namespace LiveNfoEditor.Core.Parsing;

public sealed partial class EpisodeFilenameParser : IFilenameParser
{
    public EpisodeFilenameParseResult Parse(string fileName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);

        string stem = Path.GetFileNameWithoutExtension(fileName);
        int? dayNumber = null;
        int? partNumber = null;

        foreach (Match match in DayPartMarkerRegex().Matches(stem))
        {
            if (TryParseNumber(match.Groups["day"], out int parsedDay))
            {
                dayNumber = parsedDay;
                partNumber = TryParseNumber(match.Groups["dayPart"], out int parsedPart)
                    ? parsedPart
                    : null;
            }
            else if (TryParseNumber(match.Groups["partOnly"], out int parsedPartOnly))
            {
                dayNumber = null;
                partNumber = parsedPartOnly;
            }
        }

        return new EpisodeFilenameParseResult(fileName, dayNumber, partNumber);
    }

    private static bool TryParseNumber(Group group, out int number)
    {
        number = default;
        return group.Success
            && int.TryParse(group.Value, NumberStyles.None, CultureInfo.InvariantCulture, out number);
    }

    [GeneratedRegex(
        @"(?<![A-Z0-9])(?:DAY[\s_-]*(?<day>[0-9]+)(?![A-Z0-9])(?:[\s_-]+PART[\s_-]*(?<dayPart>[0-9]+)(?![A-Z0-9]))?|PART[\s_-]*(?<partOnly>[0-9]+)(?![A-Z0-9]))",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex DayPartMarkerRegex();
}
