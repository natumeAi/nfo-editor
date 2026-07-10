using LiveNfoEditor.Core.Portability;
using LiveNfoEditor.Infrastructure.Portability;

namespace LiveNfoEditor.Infrastructure.Tests;

[CollectionDefinition(CurrentDirectoryTestGroup.Name, DisableParallelization = true)]
public sealed class CurrentDirectoryTestGroup
{
    public const string Name = "Process current directory";
}

public sealed class PortableDataPathsTests
{
    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Unit)]
    public void GetPathsDerivesFixedLocationsFromApplicationBaseDirectory()
    {
        string applicationBaseDirectory = Path.Combine(
            Path.GetTempPath(),
            "Live NFO Editor",
            "Application",
            ".");
        var environmentPaths = new RecordingAppEnvironmentPaths(
            applicationBaseDirectory);
        var provider = new ApplicationPathProvider(environmentPaths);

        PortableDataPaths result = provider.GetPaths();

        string expectedBaseDirectory = Path.TrimEndingDirectorySeparator(
            Path.GetFullPath(applicationBaseDirectory));
        string expectedDataDirectory = Path.Combine(
            expectedBaseDirectory,
            "Data");
        Assert.Equal(expectedBaseDirectory, result.ApplicationBaseDirectory);
        Assert.Equal(expectedDataDirectory, result.DataDirectory);
        Assert.Equal(
            Path.Combine(expectedDataDirectory, "settings.json"),
            result.SettingsFilePath);
        Assert.Equal(
            Path.Combine(expectedDataDirectory, "Logs"),
            result.LogsDirectory);
    }

    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Unit)]
    public void GetPathsOnlyReadsApplicationBaseDirectory()
    {
        var environmentPaths = new RecordingAppEnvironmentPaths(
            @"G:\Portable\LiveNfoEditor",
            throwOnUnexpectedAccess: true);
        var provider = new ApplicationPathProvider(environmentPaths);

        _ = provider.GetPaths();

        Assert.Equal(1, environmentPaths.ApplicationBaseDirectoryReads);
        Assert.Equal(0, environmentPaths.TemporaryDirectoryReads);
        Assert.Equal(0, environmentPaths.UserProfileDirectoryReads);
        Assert.Equal(0, environmentPaths.WindowsDirectoryReads);
    }

    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Integration)]
    public void ConstructionDoesNotReadEnvironmentOrTouchTheFileSystem()
    {
        string applicationBaseDirectory = Path.Combine(
            Path.GetTempPath(),
            "LiveNfoEditor-Path-Tests",
            Guid.NewGuid().ToString("N"));
        var environmentPaths = new RecordingAppEnvironmentPaths(
            applicationBaseDirectory,
            throwOnUnexpectedAccess: true);

        var provider = new ApplicationPathProvider(environmentPaths);

        Assert.Equal(0, environmentPaths.TotalReads);
        Assert.False(Directory.Exists(applicationBaseDirectory));

        _ = provider.GetPaths();

        Assert.False(Directory.Exists(applicationBaseDirectory));
    }

    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Integration)]
    public void SystemEnvironmentPathsExposeOnlyTheSpecifiedSystemLocations()
    {
        var environmentPaths = new SystemAppEnvironmentPaths();

        Assert.Equal(
            AppContext.BaseDirectory,
            environmentPaths.ApplicationBaseDirectory);
        Assert.Equal(Path.GetTempPath(), environmentPaths.TemporaryDirectory);
        Assert.Equal(
            Environment.GetFolderPath(
                Environment.SpecialFolder.UserProfile,
                Environment.SpecialFolderOption.DoNotVerify),
            environmentPaths.UserProfileDirectory);
        Assert.Equal(
            Environment.GetFolderPath(
                Environment.SpecialFolder.Windows,
                Environment.SpecialFolderOption.DoNotVerify),
            environmentPaths.WindowsDirectory);
    }

    private sealed class RecordingAppEnvironmentPaths : IAppEnvironmentPaths
    {
        private readonly string applicationBaseDirectory;
        private readonly bool throwOnUnexpectedAccess;

        public RecordingAppEnvironmentPaths(
            string applicationBaseDirectory,
            bool throwOnUnexpectedAccess = false)
        {
            this.applicationBaseDirectory = applicationBaseDirectory;
            this.throwOnUnexpectedAccess = throwOnUnexpectedAccess;
        }

        public int ApplicationBaseDirectoryReads { get; private set; }

        public int TemporaryDirectoryReads { get; private set; }

        public int UserProfileDirectoryReads { get; private set; }

        public int WindowsDirectoryReads { get; private set; }

        public int TotalReads =>
            ApplicationBaseDirectoryReads
            + TemporaryDirectoryReads
            + UserProfileDirectoryReads
            + WindowsDirectoryReads;

        public string ApplicationBaseDirectory
        {
            get
            {
                ApplicationBaseDirectoryReads++;
                return applicationBaseDirectory;
            }
        }

        public string TemporaryDirectory
        {
            get
            {
                TemporaryDirectoryReads++;
                ThrowIfUnexpected();
                return @"T:\SystemTemp";
            }
        }

        public string UserProfileDirectory
        {
            get
            {
                UserProfileDirectoryReads++;
                ThrowIfUnexpected();
                return @"C:\Users\ArtificialUser";
            }
        }

        public string WindowsDirectory
        {
            get
            {
                WindowsDirectoryReads++;
                ThrowIfUnexpected();
                return @"C:\Windows";
            }
        }

        private void ThrowIfUnexpected()
        {
            if (throwOnUnexpectedAccess)
            {
                throw new InvalidOperationException(
                    "An unrelated environment path was accessed.");
            }
        }
    }
}

[Collection(CurrentDirectoryTestGroup.Name)]
[Trait(TestTraits.TestType, TestTraits.Integration)]
public sealed class PortableDataPathsCurrentDirectoryTests
{
    [Fact]
    public void CurrentDirectoryChangesDoNotAffectDerivedPaths()
    {
        string originalCurrentDirectory = Environment.CurrentDirectory;
        string firstCurrentDirectory = CreateTemporaryDirectory();
        string secondCurrentDirectory = CreateTemporaryDirectory();
        string applicationBaseDirectory = Path.Combine(
            Path.GetTempPath(),
            "LiveNfoEditor-Portable",
            "Application");
        var provider = new ApplicationPathProvider(
            new FixedAppEnvironmentPaths(applicationBaseDirectory));

        try
        {
            Environment.CurrentDirectory = firstCurrentDirectory;
            PortableDataPaths first = provider.GetPaths();
            Environment.CurrentDirectory = secondCurrentDirectory;
            PortableDataPaths second = provider.GetPaths();

            Assert.Equal(
                first.ApplicationBaseDirectory,
                second.ApplicationBaseDirectory);
            Assert.Equal(first.DataDirectory, second.DataDirectory);
            Assert.Equal(first.SettingsFilePath, second.SettingsFilePath);
            Assert.Equal(first.LogsDirectory, second.LogsDirectory);
        }
        finally
        {
            Environment.CurrentDirectory = originalCurrentDirectory;
            Directory.Delete(firstCurrentDirectory, recursive: true);
            Directory.Delete(secondCurrentDirectory, recursive: true);
        }
    }

    private static string CreateTemporaryDirectory()
    {
        string path = Path.Combine(
            Path.GetTempPath(),
            "LiveNfoEditor-CurrentDirectory-Tests",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }

    private sealed class FixedAppEnvironmentPaths(string applicationBaseDirectory) :
        IAppEnvironmentPaths
    {
        public string ApplicationBaseDirectory => applicationBaseDirectory;

        public string TemporaryDirectory => throw new InvalidOperationException();

        public string UserProfileDirectory => throw new InvalidOperationException();

        public string WindowsDirectory => throw new InvalidOperationException();
    }
}
