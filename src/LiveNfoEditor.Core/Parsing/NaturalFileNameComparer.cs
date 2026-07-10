namespace LiveNfoEditor.Core.Parsing;

public sealed class NaturalFileNameComparer : IComparer<string>
{
    public static NaturalFileNameComparer Instance { get; } = new();

    private NaturalFileNameComparer()
    {
    }

    public int Compare(string? x, string? y)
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

        int result = CompareNatural(x, y);
        return result != 0 ? result : StringComparer.Ordinal.Compare(x, y);
    }

    private static int CompareNatural(string left, string right)
    {
        int leftIndex = 0;
        int rightIndex = 0;

        while (leftIndex < left.Length && rightIndex < right.Length)
        {
            bool leftIsDigit = IsAsciiDigit(left[leftIndex]);
            bool rightIsDigit = IsAsciiDigit(right[rightIndex]);

            if (leftIsDigit && rightIsDigit)
            {
                int numberResult = CompareNumberRuns(left, ref leftIndex, right, ref rightIndex);
                if (numberResult != 0)
                {
                    return numberResult;
                }

                continue;
            }

            char leftCharacter = char.ToUpperInvariant(left[leftIndex]);
            char rightCharacter = char.ToUpperInvariant(right[rightIndex]);
            int characterResult = leftCharacter.CompareTo(rightCharacter);
            if (characterResult != 0)
            {
                return characterResult;
            }

            leftIndex++;
            rightIndex++;
        }

        if (leftIndex < left.Length)
        {
            return 1;
        }

        return rightIndex < right.Length ? -1 : 0;
    }

    private static int CompareNumberRuns(
        string left,
        ref int leftIndex,
        string right,
        ref int rightIndex)
    {
        int leftEnd = FindNumberRunEnd(left, leftIndex);
        int rightEnd = FindNumberRunEnd(right, rightIndex);
        int leftSignificantStart = SkipLeadingZeroes(left, leftIndex, leftEnd);
        int rightSignificantStart = SkipLeadingZeroes(right, rightIndex, rightEnd);
        int leftSignificantLength = leftEnd - leftSignificantStart;
        int rightSignificantLength = rightEnd - rightSignificantStart;

        if (leftSignificantLength != rightSignificantLength)
        {
            return leftSignificantLength.CompareTo(rightSignificantLength);
        }

        for (int offset = 0; offset < leftSignificantLength; offset++)
        {
            int digitResult = left[leftSignificantStart + offset]
                .CompareTo(right[rightSignificantStart + offset]);
            if (digitResult != 0)
            {
                return digitResult;
            }
        }

        leftIndex = leftEnd;
        rightIndex = rightEnd;
        return 0;
    }

    private static int FindNumberRunEnd(string value, int start)
    {
        int end = start;
        while (end < value.Length && IsAsciiDigit(value[end]))
        {
            end++;
        }

        return end;
    }

    private static int SkipLeadingZeroes(string value, int start, int end)
    {
        int significantStart = start;
        while (significantStart < end && value[significantStart] == '0')
        {
            significantStart++;
        }

        return significantStart;
    }

    private static bool IsAsciiDigit(char value)
    {
        return value is >= '0' and <= '9';
    }
}
