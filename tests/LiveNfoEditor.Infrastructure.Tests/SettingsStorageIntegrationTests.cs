using System.Collections.Concurrent;
using LiveNfoEditor.Core.Portability;
using LiveNfoEditor.Infrastructure.Portability;

namespace LiveNfoEditor.Infrastructure.Tests;

public sealed class SettingsStorageIntegrationTests
{
    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Integration)]
    public async Task MissingReadDoesNotCreatePortableDataDirectory()
    {
        using var directory = new TemporarySettingsDirectory();
        var operations = CreateOperations(directory.RootPath);

        SettingsFileReadResult result = await operations.ReadAsync(
            CancellationToken.None);

        Assert.Equal(SettingsFileReadStatus.Missing, result.Status);
        Assert.False(Directory.Exists(Path.Combine(directory.RootPath, "Data")));
    }

    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Integration)]
    public async Task SafeWriteCreatesThenReplacesOnlyFixedSettingsFile()
    {
        using var directory = new TemporarySettingsDirectory();
        var operations = CreateOperations(directory.RootPath);
        ApplicationSettings first = CreateSettings("First");
        ApplicationSettings second = CreateSettings("Second");

        SettingsFileWriteResult firstResult = await operations.WriteAsync(
            SettingsJsonSerializer.Serialize(first),
            CancellationToken.None);
        SettingsFileWriteResult secondResult = await operations.WriteAsync(
            SettingsJsonSerializer.Serialize(second),
            CancellationToken.None);

        Assert.Equal(SettingsSaveStatus.Persisted, firstResult.Status);
        Assert.Equal(SettingsSaveStatus.Persisted, secondResult.Status);
        string dataDirectory = Path.Combine(directory.RootPath, "Data");
        string[] files = Directory.GetFiles(dataDirectory);
        string settingsPath = Assert.Single(files);
        Assert.Equal("settings.json", Path.GetFileName(settingsPath));
        Assert.DoesNotContain(
            files,
            static path => Path.GetFileName(path).StartsWith(
                ".live-nfo-editor-settings-",
                StringComparison.Ordinal));
        SettingsJsonReadResult read = SettingsJsonSerializer.Deserialize(
            await File.ReadAllBytesAsync(
                settingsPath,
                TestContext.Current.CancellationToken));
        Assert.Equal(second.RecentConcertDirectory, read.Settings!.RecentConcertDirectory);
    }

    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Integration)]
    public async Task ConcurrentRealFileSavesRemainValidAndMatchInMemoryValue()
    {
        using var directory = new TemporarySettingsDirectory();
        var pathProvider = new FixedPathProvider(directory.RootPath);
        var service = new PortableSettingsService(
            pathProvider,
            new CapturingLogService());
        ApplicationSettings[] values = Enumerable.Range(0, 20)
            .Select(index => CreateSettings($"Concurrent-{index}"))
            .ToArray();

        SettingsSaveResult[] results = await Task.WhenAll(
            values.Select(value => service.SaveAsync(value, CancellationToken.None)));

        Assert.All(
            results,
            static result => Assert.Equal(SettingsSaveStatus.Persisted, result.Status));
        string settingsPath = pathProvider.GetPaths().SettingsFilePath;
        SettingsJsonReadResult read = SettingsJsonSerializer.Deserialize(
            await File.ReadAllBytesAsync(
                settingsPath,
                TestContext.Current.CancellationToken));
        Assert.Equal(SettingsJsonReadStatus.Success, read.Status);
        Assert.Equal(
            service.Current.RecentConcertDirectory,
            read.Settings!.RecentConcertDirectory);
        Assert.Empty(Directory.GetFiles(
            pathProvider.GetPaths().DataDirectory,
            ".live-nfo-editor-settings-*.tmp"));
    }

    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Integration)]
    public async Task PortableDataFailureKeepsMemoryAndDoesNotCreateAlternateFile()
    {
        using var directory = new TemporarySettingsDirectory();
        string dataPath = Path.Combine(directory.RootPath, "Data");
        await File.WriteAllTextAsync(
            dataPath,
            "Artificial blocking file",
            TestContext.Current.CancellationToken);
        var pathProvider = new FixedPathProvider(directory.RootPath);
        var log = new CapturingLogService();
        var service = new PortableSettingsService(pathProvider, log);
        ApplicationSettings settings = CreateSettings("Memory Only");

        SettingsSaveResult result = await service.SaveAsync(
            settings,
            CancellationToken.None);

        Assert.Equal(SettingsSaveStatus.InMemoryOnly, result.Status);
        Assert.Same(settings, service.Current);
        Assert.True(File.Exists(dataPath));
        Assert.Equal(
            "Artificial blocking file",
            await File.ReadAllTextAsync(
                dataPath,
                TestContext.Current.CancellationToken));
        Assert.Equal(AppLogEventId.SettingsPersistenceFailed, Assert.Single(log.Entries).EventId);
        Assert.Single(Directory.GetFileSystemEntries(directory.RootPath));
    }

    private static SettingsFileOperations CreateOperations(string rootPath)
    {
        var provider = new FixedPathProvider(rootPath);
        return new SettingsFileOperations(
            new SystemSettingsStorageBoundary(provider));
    }

    private static ApplicationSettings CreateSettings(string directoryName)
    {
        return ApplicationSettings.Create(
            Path.Combine(
                Path.GetPathRoot(Environment.SystemDirectory)!,
                directoryName),
            new WindowPlacement(
                new WindowBounds(100, 100, 900, 650),
                WindowPlacementState.Normal));
    }

    private sealed class FixedPathProvider : IApplicationPathProvider
    {
        private readonly PortableDataPaths paths;

        public FixedPathProvider(string rootPath)
        {
            paths = PortableDataPaths.Create(rootPath);
        }

        public PortableDataPaths GetPaths()
        {
            return paths;
        }
    }

    private sealed class CapturingLogService : IAppLogService
    {
        public ConcurrentBag<AppLogEntry> Entries { get; } = [];

        public Task<AppLogWriteResult> WriteAsync(
            AppLogEntry entry,
            CancellationToken cancellationToken)
        {
            Entries.Add(entry);
            return Task.FromResult(
                AppLogWriteResult.Create(AppLogWriteStatus.Written));
        }

        public Task CloseAsync(CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }
    }

    private sealed class TemporarySettingsDirectory : IDisposable
    {
        public TemporarySettingsDirectory()
        {
            RootPath = Path.Combine(
                Path.GetTempPath(),
                "LiveNfoEditor.Tests",
                Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(RootPath);
        }

        public string RootPath { get; }

        public void Dispose()
        {
            if (Directory.Exists(RootPath))
            {
                Directory.Delete(RootPath, recursive: true);
            }
        }
    }
}
