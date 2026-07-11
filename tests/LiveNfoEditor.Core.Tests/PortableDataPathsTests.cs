using LiveNfoEditor.Core.Portability;

namespace LiveNfoEditor.Core.Tests;

public sealed class PortableDataPathsTests
{
    public static TheoryData<string, string, string, string, string> PathCases => new()
    {
        {
            @"C:\Portable\LiveNfoEditor\",
            @"C:\Portable\LiveNfoEditor",
            @"C:\Portable\LiveNfoEditor\Data",
            @"C:\Portable\LiveNfoEditor\Data\settings.json",
            @"C:\Portable\LiveNfoEditor\Data\Logs"
        },
        {
            @"\\sample-server\sample-share\LiveNfoEditor",
            @"\\sample-server\sample-share\LiveNfoEditor",
            @"\\sample-server\sample-share\LiveNfoEditor\Data",
            @"\\sample-server\sample-share\LiveNfoEditor\Data\settings.json",
            @"\\sample-server\sample-share\LiveNfoEditor\Data\Logs"
        },
    };

    [Theory]
    [MemberData(nameof(PathCases))]
    public void CreateDerivesFixedPathsFromApplicationBaseDirectory(
        string applicationBaseDirectory,
        string expectedBaseDirectory,
        string expectedDataDirectory,
        string expectedSettingsFilePath,
        string expectedLogsDirectory)
    {
        PortableDataPaths paths = PortableDataPaths.Create(
            applicationBaseDirectory);

        Assert.Equal(expectedBaseDirectory, paths.ApplicationBaseDirectory);
        Assert.Equal(expectedDataDirectory, paths.DataDirectory);
        Assert.Equal(expectedSettingsFilePath, paths.SettingsFilePath);
        Assert.Equal(expectedLogsDirectory, paths.LogsDirectory);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("LiveNfoEditor")]
    [InlineData(@".\LiveNfoEditor")]
    public void CreateRejectsMissingOrRelativeApplicationBaseDirectory(
        string applicationBaseDirectory)
    {
        Assert.ThrowsAny<ArgumentException>(
            () => PortableDataPaths.Create(applicationBaseDirectory));
    }

    [Fact]
    public void AllDerivedPathsRemainUnderTheApplicationBaseDirectory()
    {
        PortableDataPaths paths = PortableDataPaths.Create(
            @"D:\Apps\LiveNfoEditor");
        string basePrefix = string.Concat(
            paths.ApplicationBaseDirectory,
            Path.DirectorySeparatorChar);

        Assert.StartsWith(
            basePrefix,
            paths.DataDirectory,
            StringComparison.OrdinalIgnoreCase);
        Assert.StartsWith(
            basePrefix,
            paths.SettingsFilePath,
            StringComparison.OrdinalIgnoreCase);
        Assert.StartsWith(
            basePrefix,
            paths.LogsDirectory,
            StringComparison.OrdinalIgnoreCase);
    }
}
