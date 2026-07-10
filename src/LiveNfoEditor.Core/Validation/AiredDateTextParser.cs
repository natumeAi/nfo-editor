using System.Globalization;

namespace LiveNfoEditor.Core.Validation;

public static class AiredDateTextParser
{
    private const string DateFormat = "yyyy-MM-dd";

    public static bool TryParse(string? value, out DateOnly? date)
    {
        if (string.IsNullOrEmpty(value))
        {
            date = null;
            return true;
        }

        if (!HasExactAsciiFormat(value) ||
            !DateOnly.TryParseExact(
                value,
                DateFormat,
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out DateOnly parsedDate))
        {
            date = null;
            return false;
        }

        date = parsedDate;
        return true;
    }

    public static string Format(DateOnly date)
    {
        return date.ToString(DateFormat, CultureInfo.InvariantCulture);
    }

    private static bool HasExactAsciiFormat(string value)
    {
        return value.Length == 10 &&
            value[4] == '-' &&
            value[7] == '-' &&
            IsAsciiDigit(value[0]) &&
            IsAsciiDigit(value[1]) &&
            IsAsciiDigit(value[2]) &&
            IsAsciiDigit(value[3]) &&
            IsAsciiDigit(value[5]) &&
            IsAsciiDigit(value[6]) &&
            IsAsciiDigit(value[8]) &&
            IsAsciiDigit(value[9]);
    }

    private static bool IsAsciiDigit(char value)
    {
        return value is >= '0' and <= '9';
    }
}
