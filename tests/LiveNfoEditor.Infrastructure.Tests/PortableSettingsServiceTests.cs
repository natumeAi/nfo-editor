using System.Collections.Concurrent;
using System.Text;
using LiveNfoEditor.Core.Portability;
using LiveNfoEditor.Infrastructure.Portability;

namespace LiveNfoEditor.Infrastructure.Tests;

public sealed class PortableSettingsServiceTests
{
    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Unit)]
    public async Task LoadMissingSettingsUsesDefaultsWithoutWarning()
    {
        var files = new FakeSettingsFileOperations
        {
            ReadResult = new SettingsFileReadResult(SettingsFileReadStatus.Missing),
        };
        var log = new FakeAppLogService();
        var service = new PortableSettingsService(files, log);

        SettingsLoadResult result = await service.LoadAsync(CancellationToken.None);

        Assert.Equal(SettingsLoadStatus.MissingUsingDefaults, result.Status);
        Assert.Same(ApplicationSettings.Default, result.Settings);
        Assert.Same(ApplicationSettings.Default, service.Current);
        Assert.Empty(log.Entries);
    }

    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Unit)]
    public async Task LoadValidSettingsUpdatesCurrentValue()
    {
        ApplicationSettings expected = CreateSettings("Loaded");
        var files = new FakeSettingsFileOperations
        {
            ReadResult = new SettingsFileReadResult(
                SettingsFileReadStatus.Loaded,
                SettingsJsonSerializer.Serialize(expected)),
        };
        var service = new PortableSettingsService(files, new FakeAppLogService());

        SettingsLoadResult result = await service.LoadAsync(CancellationToken.None);

        Assert.Equal(SettingsLoadStatus.Loaded, result.Status);
        Assert.Equal(expected.RecentConcertDirectory, result.Settings.RecentConcertDirectory);
        Assert.Same(result.Settings, service.Current);
    }

    [Theory]
    [Trait(TestTraits.TestType, TestTraits.Unit)]
    [InlineData("not-json", SettingsLoadStatus.InvalidDataUsingDefaults, SettingsFailureCode.InvalidData)]
    [InlineData("{\"version\":99}", SettingsLoadStatus.UnsupportedVersionUsingDefaults, SettingsFailureCode.UnsupportedVersion)]
    public async Task LoadInvalidSettingsRecoversDefaultsAndWritesClosedWarning(
        string json,
        SettingsLoadStatus expectedStatus,
        SettingsFailureCode expectedFailure)
    {
        var files = new FakeSettingsFileOperations
        {
            ReadResult = new SettingsFileReadResult(
                SettingsFileReadStatus.Loaded,
                Encoding.UTF8.GetBytes(json)),
        };
        var log = new FakeAppLogService();
        var service = new PortableSettingsService(files, log);

        SettingsLoadResult result = await service.LoadAsync(CancellationToken.None);

        Assert.Equal(expectedStatus, result.Status);
        Assert.Equal(expectedFailure, result.FailureCode);
        Assert.Same(ApplicationSettings.Default, service.Current);
        AppLogEntry warning = Assert.Single(log.Entries);
        Assert.Equal(AppLogEventId.SettingsLoadRecovered, warning.EventId);
        Assert.Equal(AppLogLevel.Warning, warning.Level);
        Assert.Equal(3, warning.Fields.Count);
        Assert.DoesNotContain(
            warning.Fields,
            static field => field.Name == AppLogFieldName.Path);
    }

    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Unit)]
    public async Task LoadReadFailureUsesDefaultsAndWritesWarning()
    {
        var files = new FakeSettingsFileOperations
        {
            ReadResult = new SettingsFileReadResult(
                SettingsFileReadStatus.Failed,
                FailureCode: SettingsFailureCode.AccessDenied),
        };
        var log = new FakeAppLogService();
        var service = new PortableSettingsService(files, log);

        SettingsLoadResult result = await service.LoadAsync(CancellationToken.None);

        Assert.Equal(SettingsLoadStatus.ReadFailedUsingDefaults, result.Status);
        Assert.Equal(SettingsFailureCode.AccessDenied, result.FailureCode);
        Assert.Equal(AppLogEventId.SettingsLoadRecovered, Assert.Single(log.Entries).EventId);
    }

    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Unit)]
    public async Task CanceledLoadUsesDefaultsWithoutCallingPersistenceBoundary()
    {
        var files = new FakeSettingsFileOperations();
        var service = new PortableSettingsService(files, new FakeAppLogService());
        using var source = new CancellationTokenSource();
        source.Cancel();

        SettingsLoadResult result = await service.LoadAsync(source.Token);

        Assert.Equal(SettingsLoadStatus.CanceledUsingDefaults, result.Status);
        Assert.Equal(0, files.ReadCalls);
        Assert.Same(ApplicationSettings.Default, service.Current);
    }

    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Unit)]
    public async Task WarningFailureNeverBlocksInvalidSettingsRecovery()
    {
        var files = new FakeSettingsFileOperations
        {
            ReadResult = new SettingsFileReadResult(
                SettingsFileReadStatus.Loaded,
                Encoding.UTF8.GetBytes("invalid")),
        };
        var log = new FakeAppLogService { ThrowOnWrite = true };
        var service = new PortableSettingsService(files, log);

        SettingsLoadResult result = await service.LoadAsync(CancellationToken.None);

        Assert.Equal(SettingsLoadStatus.InvalidDataUsingDefaults, result.Status);
        Assert.Same(ApplicationSettings.Default, service.Current);
    }

    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Unit)]
    public async Task SavePersistsVersionedJsonAndUpdatesMemory()
    {
        var files = new FakeSettingsFileOperations();
        var service = new PortableSettingsService(files, new FakeAppLogService());
        ApplicationSettings settings = CreateSettings("Saved");

        SettingsSaveResult result = await service.SaveAsync(
            settings,
            CancellationToken.None);

        Assert.Equal(SettingsSaveStatus.Persisted, result.Status);
        Assert.Same(settings, service.Current);
        byte[] content = Assert.Single(files.Writes);
        SettingsJsonReadResult read = SettingsJsonSerializer.Deserialize(content);
        Assert.Equal(SettingsJsonReadStatus.Success, read.Status);
        Assert.Equal(settings.RecentConcertDirectory, read.Settings!.RecentConcertDirectory);
    }

    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Unit)]
    public async Task SaveFailureRetainsMemoryAndWritesNoSensitiveWarningFields()
    {
        var files = new FakeSettingsFileOperations
        {
            WriteResult = new SettingsFileWriteResult(
                SettingsSaveStatus.InMemoryOnly,
                SettingsFailureStage.Replace,
                SettingsFailureCode.FileLocked,
                SettingsTemporaryFileCleanupStatus.Succeeded),
        };
        var log = new FakeAppLogService();
        var service = new PortableSettingsService(files, log);
        ApplicationSettings settings = CreateSettings("Private Concert Name");

        SettingsSaveResult result = await service.SaveAsync(
            settings,
            CancellationToken.None);

        Assert.Equal(SettingsSaveStatus.InMemoryOnly, result.Status);
        Assert.Same(settings, service.Current);
        AppLogEntry warning = Assert.Single(log.Entries);
        Assert.Equal(AppLogEventId.SettingsPersistenceFailed, warning.EventId);
        Assert.DoesNotContain(
            warning.Fields,
            static field => field.Name == AppLogFieldName.Path);
        Assert.DoesNotContain(
            warning.Fields.Select(static field => field.Value.GetType()),
            static type => type == typeof(string) || type == typeof(byte[]));
    }

    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Unit)]
    public async Task ConcurrentSavesAreSerializedWithinTheProcess()
    {
        var files = new FakeSettingsFileOperations { WriteDelay = TimeSpan.FromMilliseconds(10) };
        var service = new PortableSettingsService(files, new FakeAppLogService());
        ApplicationSettings[] values = Enumerable.Range(0, 12)
            .Select(index => CreateSettings($"Concurrent-{index}"))
            .ToArray();

        SettingsSaveResult[] results = await Task.WhenAll(
            values.Select(value => service.SaveAsync(value, CancellationToken.None)));

        Assert.All(
            results,
            static result => Assert.Equal(SettingsSaveStatus.Persisted, result.Status));
        Assert.Equal(1, files.MaximumConcurrentWrites);
        Assert.Equal(values.Length, files.Writes.Count);
        Assert.All(
            files.Writes,
            static content => Assert.Equal(
                SettingsJsonReadStatus.Success,
                SettingsJsonSerializer.Deserialize(content).Status));
    }

    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Unit)]
    public async Task CanceledSaveDoesNotCallPersistenceBoundary()
    {
        var files = new FakeSettingsFileOperations();
        var service = new PortableSettingsService(files, new FakeAppLogService());
        using var source = new CancellationTokenSource();
        source.Cancel();

        SettingsSaveResult result = await service.SaveAsync(
            CreateSettings("Canceled"),
            source.Token);

        Assert.Equal(SettingsSaveStatus.Canceled, result.Status);
        Assert.Empty(files.Writes);
        Assert.Same(ApplicationSettings.Default, service.Current);
    }

    private static ApplicationSettings CreateSettings(string directoryName)
    {
        string root = Path.GetPathRoot(Environment.SystemDirectory)!;
        return ApplicationSettings.Create(
            Path.Combine(root, directoryName),
            new WindowPlacement(
                new WindowBounds(30, 40, 1000, 700),
                WindowPlacementState.Normal));
    }

    private sealed class FakeSettingsFileOperations : ISettingsFileOperations
    {
        private int activeWrites;
        private int maximumConcurrentWrites;

        public SettingsFileReadResult ReadResult { get; init; } =
            new(SettingsFileReadStatus.Missing);

        public SettingsFileWriteResult WriteResult { get; init; } =
            new(SettingsSaveStatus.Persisted);

        public TimeSpan WriteDelay { get; init; }

        public ConcurrentBag<byte[]> Writes { get; } = [];

        public int ReadCalls { get; private set; }

        public int MaximumConcurrentWrites => Volatile.Read(
            ref maximumConcurrentWrites);

        public Task<SettingsFileReadResult> ReadAsync(
            CancellationToken cancellationToken)
        {
            ReadCalls++;
            return Task.FromResult(ReadResult);
        }

        public async Task<SettingsFileWriteResult> WriteAsync(
            ReadOnlyMemory<byte> content,
            CancellationToken cancellationToken)
        {
            int current = Interlocked.Increment(ref activeWrites);
            SetMaximum(current);
            try
            {
                if (WriteDelay > TimeSpan.Zero)
                {
                    await Task.Delay(WriteDelay, cancellationToken);
                }

                Writes.Add(content.ToArray());
                return WriteResult;
            }
            finally
            {
                Interlocked.Decrement(ref activeWrites);
            }
        }

        private void SetMaximum(int candidate)
        {
            int current;
            do
            {
                current = Volatile.Read(ref maximumConcurrentWrites);
                if (candidate <= current)
                {
                    return;
                }
            }
            while (Interlocked.CompareExchange(
                ref maximumConcurrentWrites,
                candidate,
                current) != current);
        }
    }

    private sealed class FakeAppLogService : IAppLogService
    {
        public ConcurrentBag<AppLogEntry> Entries { get; } = [];

        public bool ThrowOnWrite { get; init; }

        public Task<AppLogWriteResult> WriteAsync(
            AppLogEntry entry,
            CancellationToken cancellationToken)
        {
            if (ThrowOnWrite)
            {
                throw new InvalidOperationException("Artificial log failure.");
            }

            Entries.Add(entry);
            return Task.FromResult(
                AppLogWriteResult.Create(AppLogWriteStatus.Written));
        }

        public Task CloseAsync(CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }
    }
}
