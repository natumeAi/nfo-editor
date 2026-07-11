using System.Reflection;
using LiveNfoEditor.Core.Portability;

namespace LiveNfoEditor.Core.Tests;

public sealed class SettingsContractTests
{
    [Fact]
    public void DefaultSettingsUseCurrentVersionAndContainNoUserValues()
    {
        ApplicationSettings settings = ApplicationSettings.Default;

        Assert.Equal(ApplicationSettings.CurrentSchemaVersion, settings.SchemaVersion);
        Assert.Null(settings.RecentConcertDirectory);
        Assert.Null(settings.WindowPlacement);
    }

    [Fact]
    public void SettingsModelDoesNotPersistTheme()
    {
        PropertyInfo[] properties = typeof(ApplicationSettings).GetProperties();

        Assert.DoesNotContain(
            properties,
            static property => property.Name.Contains(
                "Theme",
                StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void CreateNormalizesRecentDirectoryAndRetainsNeutralPlacement()
    {
        string directory = Path.Combine(
            Path.GetPathRoot(Environment.SystemDirectory)!,
            "Artificial Concert",
            string.Empty);
        var placement = new WindowPlacement(
            new WindowBounds(40, 50, 1200, 800),
            WindowPlacementState.Maximized);

        ApplicationSettings settings = ApplicationSettings.Create(
            directory,
            placement);

        Assert.Equal(
            Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory)),
            settings.RecentConcertDirectory);
        Assert.Same(placement, settings.WindowPlacement);
    }

    [Theory]
    [InlineData("")]
    [InlineData("relative\\concert")]
    public void CreateRejectsInvalidRecentDirectory(string directory)
    {
        Assert.ThrowsAny<ArgumentException>(
            () => ApplicationSettings.Create(directory, windowPlacement: null));
    }

    [Theory]
    [InlineData(double.NaN, 0, 800, 600)]
    [InlineData(0, double.PositiveInfinity, 800, 600)]
    [InlineData(0, 0, 0, 600)]
    [InlineData(0, 0, 800, -1)]
    public void CreateRejectsInvalidWindowBounds(
        double left,
        double top,
        double width,
        double height)
    {
        var placement = new WindowPlacement(
            new WindowBounds(left, top, width, height),
            WindowPlacementState.Normal);

        Assert.Throws<ArgumentException>(
            () => ApplicationSettings.Create(null, placement));
    }

    [Theory]
    [InlineData(SettingsLoadStatus.Loaded)]
    [InlineData(SettingsLoadStatus.MissingUsingDefaults)]
    [InlineData(SettingsLoadStatus.CanceledUsingDefaults)]
    public void NonFailureLoadResultsRejectFailureCode(SettingsLoadStatus status)
    {
        Assert.Throws<ArgumentException>(
            () => SettingsLoadResult.Create(
                status,
                ApplicationSettings.Default,
                SettingsFailureCode.IoFailure));
    }

    [Theory]
    [InlineData(SettingsLoadStatus.InvalidDataUsingDefaults)]
    [InlineData(SettingsLoadStatus.UnsupportedVersionUsingDefaults)]
    [InlineData(SettingsLoadStatus.ReadFailedUsingDefaults)]
    public void FailureLoadResultsRequireFailureCode(SettingsLoadStatus status)
    {
        Assert.Throws<ArgumentException>(
            () => SettingsLoadResult.Create(
                status,
                ApplicationSettings.Default));
    }

    [Theory]
    [InlineData(SettingsSaveStatus.Persisted)]
    [InlineData(SettingsSaveStatus.Canceled)]
    public void NonFailureSaveResultsRejectFailureDetails(SettingsSaveStatus status)
    {
        Assert.Throws<ArgumentException>(
            () => SettingsSaveResult.Create(
                status,
                SettingsFailureStage.Write,
                SettingsFailureCode.IoFailure));
    }

    [Fact]
    public void InMemorySaveResultRequiresStructuredFailure()
    {
        Assert.Throws<ArgumentException>(
            () => SettingsSaveResult.Create(SettingsSaveStatus.InMemoryOnly));

        SettingsSaveResult result = SettingsSaveResult.Create(
            SettingsSaveStatus.InMemoryOnly,
            SettingsFailureStage.Replace,
            SettingsFailureCode.FileLocked,
            SettingsTemporaryFileCleanupStatus.Succeeded);

        Assert.Equal(SettingsSaveStatus.InMemoryOnly, result.Status);
        Assert.Equal(SettingsFailureStage.Replace, result.FailureStage);
        Assert.Equal(SettingsFailureCode.FileLocked, result.FailureCode);
        Assert.Equal(
            SettingsTemporaryFileCleanupStatus.Succeeded,
            result.CleanupStatus);
    }

    [Fact]
    public void SettingsAndRecentDirectoryResultsExposeNoSensitivePayload()
    {
        Type[] resultTypes =
        [
            typeof(SettingsSaveResult),
            typeof(RecentConcertDirectoryResult),
            typeof(WindowPlacementNormalizationResult),
        ];

        Assert.All(
            resultTypes,
            static type =>
            {
                Assert.Empty(type.GetConstructors());
                Type[] propertyTypes = type.GetProperties()
                    .Select(static property => property.PropertyType)
                    .ToArray();
                Assert.DoesNotContain(typeof(string), propertyTypes);
                Assert.DoesNotContain(typeof(Exception), propertyTypes);
                Assert.DoesNotContain(typeof(byte[]), propertyTypes);
            });
    }

    [Fact]
    public void SettingsContractsDoNotReferenceWpfOrInfrastructure()
    {
        Type[] contractTypes =
        [
            typeof(ApplicationSettings),
            typeof(WindowBounds),
            typeof(WindowPlacement),
            typeof(ISettingsService),
            typeof(IRecentConcertDirectoryService),
            typeof(IWindowPlacementNormalizer),
        ];

        Assert.All(
            contractTypes,
            static type =>
            {
                string[] referencedNamespaces = type.Assembly
                    .GetReferencedAssemblies()
                    .Select(static assembly => assembly.Name ?? string.Empty)
                    .ToArray();
                Assert.DoesNotContain(
                    referencedNamespaces,
                    static name => name.StartsWith(
                        "Presentation",
                        StringComparison.Ordinal));
                Assert.DoesNotContain(
                    referencedNamespaces,
                    static name => name.Contains(
                        "Infrastructure",
                        StringComparison.Ordinal));
            });
    }
}
