using LiveNfoEditor.Core.Portability;

namespace LiveNfoEditor.Core.Tests;

public sealed class RedactedLogPathTests
{
    public static TheoryData<string> UnsafeFileNames => new()
    {
        "",
        "   ",
        ".",
        "..",
        @"folder\episode.nfo",
        @"C:\concert\episode.nfo",
        "bad:name.nfo",
        string.Concat(new string('a', 252), ".nfo"),
    };

    [Theory]
    [InlineData(RedactedLogPathScope.ConcertRoot, null)]
    [InlineData(RedactedLogPathScope.Unc, "episode.nfo")]
    public void CreateContainsOnlyItsRedactedScopeAndValidatedBaseName(
        RedactedLogPathScope scope,
        string? fileName)
    {
        RedactedLogPath path = RedactedLogPath.Create(scope, fileName);

        Assert.Equal(scope, path.Scope);
        Assert.Equal(fileName, path.FileName);
    }

    [Theory]
    [MemberData(nameof(UnsafeFileNames))]
    public void CreateRejectsValuesThatAreNotSafeBaseNames(string fileName)
    {
        Assert.Throws<ArgumentException>(
            () => RedactedLogPath.Create(
                RedactedLogPathScope.LocalAbsolute,
                fileName));
    }

    [Theory]
    [InlineData(RedactedLogPathScope.None)]
    [InlineData((RedactedLogPathScope)999)]
    public void CreateRejectsUndefinedOrEmptyScope(RedactedLogPathScope scope)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => RedactedLogPath.Create(scope));
    }

}
