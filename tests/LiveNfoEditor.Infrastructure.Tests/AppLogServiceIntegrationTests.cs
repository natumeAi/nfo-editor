using System.Text;
using System.Text.Json;
using LiveNfoEditor.Core.Portability;
using LiveNfoEditor.Infrastructure.Portability;

namespace LiveNfoEditor.Infrastructure.Tests;

[Collection(AppLogServiceTestGroup.Name)]
[Trait(TestTraits.TestType, TestTraits.Integration)]
public sealed class AppLogServiceIntegrationTests
{
    private static readonly DateTimeOffset FixedTimestamp =
        new(2026, 7, 10, 12, 34, 56, TimeSpan.Zero);

    [Fact]
    public async Task WriteCreatesUtf8JsonLineWithoutReadingOrWritingSettings()
    {
        using var environment = new TemporaryLogEnvironment();
        Directory.CreateDirectory(environment.DataDirectory);
        byte[] settingsSentinel = Encoding.UTF8.GetBytes("artificial-settings-sentinel");
        await File.WriteAllBytesAsync(
            environment.SettingsFilePath,
            settingsSentinel,
            TestContext.Current.CancellationToken);
        using var service = CreateService(environment);

        AppLogWriteResult result;
        await using (var settingsLock = new FileStream(
            environment.SettingsFilePath,
            FileMode.Open,
            FileAccess.ReadWrite,
            FileShare.None))
        {
            result = await service.WriteAsync(
                CreateEntry("artificial-entry.nfo"),
                TestContext.Current.CancellationToken);
        }

        Assert.Equal(AppLogWriteStatus.Written, result.Status);
        byte[] content = await File.ReadAllBytesAsync(
            environment.CurrentLogPath,
            TestContext.Current.CancellationToken);
        Assert.NotEmpty(content);
        Assert.Equal((byte)'{', content[0]);
        Assert.Equal((byte)'\n', content[^1]);
        string jsonLine = new UTF8Encoding(
            encoderShouldEmitUTF8Identifier: false,
            throwOnInvalidBytes: true).GetString(content).TrimEnd('\n');
        using JsonDocument document = JsonDocument.Parse(jsonLine);
        Assert.Equal(
            "operation_failed",
            document.RootElement.GetProperty("event").GetString());
        Assert.Equal(
            "artificial-entry.nfo",
            document.RootElement
                .GetProperty("path")
                .GetProperty("fileName")
                .GetString());
        Assert.Equal(
            settingsSentinel,
            await File.ReadAllBytesAsync(
                environment.SettingsFilePath,
                TestContext.Current.CancellationToken));
        Assert.False(Directory.Exists(environment.TemporaryLogsDirectory));
    }

    [Fact]
    public async Task RotationRetainsSevenManagedFilesInOrderAndKeepsOtherLogs()
    {
        using var environment = new TemporaryLogEnvironment();
        Directory.CreateDirectory(environment.PortableLogsDirectory);
        AppLogEntry entry = CreateEntry("rotation-entry.nfo");
        byte[] record = AppLogEntrySerializer.Serialize(entry, FixedTimestamp);
        const string currentMarker = "current-before-rotation";
        WritePaddedFile(
            environment.CurrentLogPath,
            currentMarker,
            RollingAppLogService.MaximumLogFileBytes - record.LongLength + 1);
        for (int archiveIndex = 1;
            archiveIndex <= SystemAppLogFileOperations.MaximumPortableArchiveIndex;
            archiveIndex++)
        {
            await File.WriteAllTextAsync(
                environment.GetArchivePath(archiveIndex),
                $"archive-{archiveIndex}",
                TestContext.Current.CancellationToken);
        }

        string otherLogPath = Path.Combine(
            environment.PortableLogsDirectory,
            "other.log");
        await File.WriteAllTextAsync(
            otherLogPath,
            "keep-other-log",
            TestContext.Current.CancellationToken);
        using var service = CreateService(environment);

        AppLogWriteResult result = await service.WriteAsync(
            entry,
            TestContext.Current.CancellationToken);

        Assert.Equal(AppLogWriteStatus.Written, result.Status);
        Assert.True(result.Rotated);
        string[] managedPaths = Enumerable.Range(
                0,
                RollingAppLogService.MaximumLogFileCount)
            .Select(environment.GetManagedLogPath)
            .ToArray();
        Assert.All(managedPaths, static path => Assert.True(File.Exists(path)));
        Assert.Equal(
            RollingAppLogService.MaximumLogFileCount,
            managedPaths.Count(File.Exists));
        Assert.Equal(
            "keep-other-log",
            await File.ReadAllTextAsync(
                otherLogPath,
                TestContext.Current.CancellationToken));
        Assert.Equal(
            currentMarker,
            await ReadPrefixAsync(environment.GetArchivePath(1), currentMarker.Length));
        for (int archiveIndex = 2;
            archiveIndex <= SystemAppLogFileOperations.MaximumPortableArchiveIndex;
            archiveIndex++)
        {
            Assert.Equal(
                $"archive-{archiveIndex - 1}",
                await File.ReadAllTextAsync(
                    environment.GetArchivePath(archiveIndex),
                    TestContext.Current.CancellationToken));
        }

        string currentContent = await File.ReadAllTextAsync(
            environment.CurrentLogPath,
            TestContext.Current.CancellationToken);
        using JsonDocument currentDocument = JsonDocument.Parse(
            currentContent.TrimEnd('\n'));
        Assert.Equal(
            "rotation-entry.nfo",
            currentDocument.RootElement
                .GetProperty("path")
                .GetProperty("fileName")
                .GetString());
        Assert.DoesNotContain(
            Directory.EnumerateFiles(environment.PortableLogsDirectory),
            path => File.ReadAllText(path) == "archive-6");
    }

    [Fact]
    [Trait(TestTraits.Speed, TestTraits.Slow)]
    public async Task ConcurrentWritesProduceCompleteJsonLinesWithUniqueBaseNames()
    {
        using var environment = new TemporaryLogEnvironment();
        using var service = CreateService(environment);
        const int writeCount = 100;
        Task<AppLogWriteResult>[] writes = Enumerable.Range(0, writeCount)
            .Select(index => service.WriteAsync(
                CreateEntry($"entry-{index:D3}.nfo"),
                TestContext.Current.CancellationToken))
            .ToArray();

        AppLogWriteResult[] results = await Task.WhenAll(writes);

        Assert.All(
            results,
            static result => Assert.Equal(
                AppLogWriteStatus.Written,
                result.Status));
        string content = await File.ReadAllTextAsync(
            environment.CurrentLogPath,
            TestContext.Current.CancellationToken);
        Assert.EndsWith("\n", content, StringComparison.Ordinal);
        string[] lines = content.Split(
            '\n',
            StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(writeCount, lines.Length);
        var fileNames = new HashSet<string>(StringComparer.Ordinal);
        foreach (string line in lines)
        {
            using JsonDocument document = JsonDocument.Parse(line);
            string? fileName = document.RootElement
                .GetProperty("path")
                .GetProperty("fileName")
                .GetString();
            Assert.NotNull(fileName);
            Assert.True(fileNames.Add(fileName));
        }

        Assert.Equal(
            Enumerable.Range(0, writeCount)
                .Select(static index => $"entry-{index:D3}.nfo")
                .Order(StringComparer.Ordinal),
            fileNames.Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task CompletedWriteReleasesTheLogHandleForMoveAndDelete()
    {
        using var environment = new TemporaryLogEnvironment();
        using var service = CreateService(environment);
        AppLogWriteResult result = await service.WriteAsync(
            CreateEntry("handle-release.nfo"),
            TestContext.Current.CancellationToken);
        string movedPath = Path.Combine(
            environment.PortableLogsDirectory,
            "moved-artificial.log");

        File.Move(environment.CurrentLogPath, movedPath);
        File.Delete(movedPath);

        Assert.Equal(AppLogWriteStatus.Written, result.Status);
        Assert.False(File.Exists(environment.CurrentLogPath));
        Assert.False(File.Exists(movedPath));
    }

    private static RollingAppLogService CreateService(
        TemporaryLogEnvironment environment)
    {
        var pathProvider = new ApplicationPathProvider(environment);
        var fileOperations = new SystemAppLogFileOperations(
            pathProvider,
            environment);
        return new RollingAppLogService(
            fileOperations,
            new FixedTimeProvider(FixedTimestamp));
    }

    private static AppLogEntry CreateEntry(string fileName)
    {
        AppLogField[] fields =
        [
            new(
                AppLogFieldName.Operation,
                AppLogFieldValue.FromOperation(AppLogOperationCode.WriteEntry)),
            new(
                AppLogFieldName.Failure,
                AppLogFieldValue.FromFailure(AppLogFailureCode.IoFailure)),
            new(
                AppLogFieldName.Storage,
                AppLogFieldValue.FromStorage(AppLogStorageMode.PortableData)),
            new(
                AppLogFieldName.Path,
                AppLogFieldValue.FromRedactedPath(
                    RedactedLogPath.Create(
                        RedactedLogPathScope.Other,
                        fileName))),
        ];
        return AppLogEntry.Create(
            AppLogEventId.OperationFailed,
            AppLogLevel.Error,
            fields);
    }

    private static void WritePaddedFile(
        string filePath,
        string prefix,
        long length)
    {
        byte[] prefixBytes = Encoding.UTF8.GetBytes(prefix);
        using var stream = new FileStream(
            filePath,
            FileMode.Create,
            FileAccess.Write,
            FileShare.None);
        stream.Write(prefixBytes);
        stream.SetLength(length);
    }

    private static async Task<string> ReadPrefixAsync(
        string filePath,
        int characterCount)
    {
        byte[] buffer = new byte[characterCount];
        await using var stream = new FileStream(
            filePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 4096,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        await stream.ReadExactlyAsync(
            buffer,
            TestContext.Current.CancellationToken);
        return Encoding.UTF8.GetString(buffer);
    }

    private sealed class FixedTimeProvider(DateTimeOffset timestampUtc) :
        TimeProvider
    {
        public override DateTimeOffset GetUtcNow()
        {
            return timestampUtc;
        }
    }

    private sealed class TemporaryLogEnvironment :
        IAppEnvironmentPaths,
        IDisposable
    {
        public TemporaryLogEnvironment()
        {
            RootPath = Path.Combine(
                Path.GetTempPath(),
                "LiveNfoEditor.Tests",
                Guid.NewGuid().ToString("N"));
            ApplicationBaseDirectory = Path.Combine(RootPath, "application");
            TemporaryDirectory = Path.Combine(RootPath, "system-temp");
            UserProfileDirectory = Path.Combine(
                RootPath,
                "users",
                "artificial-user");
            WindowsDirectory = Path.Combine(RootPath, "windows");
            Directory.CreateDirectory(ApplicationBaseDirectory);
            Directory.CreateDirectory(TemporaryDirectory);
        }

        public string RootPath { get; }

        public string ApplicationBaseDirectory { get; }

        public string TemporaryDirectory { get; }

        public string UserProfileDirectory { get; }

        public string WindowsDirectory { get; }

        public string DataDirectory => Path.Combine(
            ApplicationBaseDirectory,
            "Data");

        public string SettingsFilePath => Path.Combine(
            DataDirectory,
            "settings.json");

        public string PortableLogsDirectory => Path.Combine(
            DataDirectory,
            "Logs");

        public string TemporaryLogsDirectory => Path.Combine(
            TemporaryDirectory,
            "LiveNfoEditor",
            "Logs");

        public string CurrentLogPath => GetManagedLogPath(0);

        public string GetArchivePath(int archiveIndex)
        {
            return GetManagedLogPath(archiveIndex);
        }

        public string GetManagedLogPath(int archiveIndex)
        {
            string fileName = archiveIndex == 0
                ? SystemAppLogFileOperations.PortableLogFileName
                : $"live-nfo-editor.{archiveIndex}.log";
            return Path.Combine(PortableLogsDirectory, fileName);
        }

        public void Dispose()
        {
            if (!Directory.Exists(RootPath))
            {
                return;
            }

            foreach (string filePath in Directory.EnumerateFiles(
                RootPath,
                "*",
                SearchOption.AllDirectories))
            {
                File.SetAttributes(filePath, FileAttributes.Normal);
            }

            Directory.Delete(RootPath, recursive: true);
        }
    }
}
