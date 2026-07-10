using LiveNfoEditor.Core.Validation;

namespace LiveNfoEditor.Core.Tests;

public sealed class AiredDateTextParserTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void EmptyTextRepresentsAnUnsetDate(string? value)
    {
        bool parsed = AiredDateTextParser.TryParse(value, out DateOnly? date);

        Assert.True(parsed);
        Assert.Null(date);
    }

    [Theory]
    [InlineData("2025-05-01", 2025, 5, 1)]
    [InlineData("2024-02-29", 2024, 2, 29)]
    [InlineData("0001-01-01", 1, 1, 1)]
    public void ExactValidDatesAreAccepted(
        string value,
        int year,
        int month,
        int day)
    {
        bool parsed = AiredDateTextParser.TryParse(value, out DateOnly? date);

        Assert.True(parsed);
        Assert.Equal(new DateOnly(year, month, day), date);
    }

    [Theory]
    [InlineData("2025-5-01")]
    [InlineData("2025-05-1")]
    [InlineData("2025/05/01")]
    [InlineData(" 2025-05-01")]
    [InlineData("2025-05-01 ")]
    [InlineData("2025-05-01T00:00:00")]
    [InlineData("2025-02-29")]
    [InlineData("2025-13-01")]
    [InlineData("2025-04-31")]
    [InlineData("２０２５-０５-０１")]
    public void NonExactOrInvalidDatesAreRejected(string value)
    {
        bool parsed = AiredDateTextParser.TryParse(value, out DateOnly? date);

        Assert.False(parsed);
        Assert.Null(date);
    }

    [Fact]
    public void FormatAlwaysUsesTheExactInvariantDatePattern()
    {
        string value = AiredDateTextParser.Format(new DateOnly(2025, 5, 1));

        Assert.Equal("2025-05-01", value);
    }
}
