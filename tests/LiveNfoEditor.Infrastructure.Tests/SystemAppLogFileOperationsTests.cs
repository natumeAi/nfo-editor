using System.Reflection;
using System.Text;
using LiveNfoEditor.Core.Portability;
using LiveNfoEditor.Infrastructure.Portability;

namespace LiveNfoEditor.Infrastructure.Tests;

[Trait(TestTraits.TestType, TestTraits.Integration)]
public sealed class SystemAppLogFileOperationsTests
{
    [Fact]
    public void ConstructorDoesNotResolvePathsOrCreateDirectories()
    {
        using var environment = new TemporaryLogEnvironment();
        var pathProvider = new RecordingPathProvider(
            PortableDataPaths.Create(environment.ApplicationBaseDirectory));

        _ = new SystemAppLogFileOperations(pathProvider, environment);

        Assert.Equal(0, pathProvider.GetPathsCount);
        Assert.False(Directory.Exists(environment.PortableLogsDirectory));
        Assert.False(Directory.Exists(environment.TemporaryLogsDirectory));
    }

    [Theory]
    [InlineData(AppLogStorageMode.PortableData)]
    [InlineData(AppLogStorageMode.TemporaryDiagnostic)]
    public async Task EnsureDirectoryCreatesOnlyTheFixedStorageDirectory(
        AppLogStorageMode storageMode)
    {
        using var environment = new TemporaryLogEnvironment();
        SystemAppLogFileOperations operations = CreateOperations(environment);

        await operations.EnsureDirectoryAsync(
            storageMode,
            TestContext.Current.CancellationToken);

        Assert.Equal(
            storageMode == AppLogStorageMode.PortableData,
            Directory.Exists(environment.PortableLogsDirectory));
        Assert.Equal(
            storageMode == AppLogStorageMode.TemporaryDiagnostic,
            Directory.Exists(environment.TemporaryLogsDirectory));
        Assert.Empty(Directory.EnumerateFiles(environment.RootPath, "*", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task PortableCurrentFileSupportsCreateAppendFlushAndHandleRelease()
    {
        using var environment = new TemporaryLogEnvironment();
        SystemAppLogFileOperations operations = CreateOperations(environment);
        await operations.EnsureDirectoryAsync(
            AppLogStorageMode.PortableData,
            TestContext.Current.CancellationToken);

        await WriteCurrentAsync(
            operations,
            AppLogStorageMode.PortableData,
            AppLogFileOpenMode.CreateOrOverwrite,
            "first");
        await WriteCurrentAsync(
            operations,
            AppLogStorageMode.PortableData,
            AppLogFileOpenMode.AppendOrCreate,
            "-second");

        string logPath = Path.Combine(
            environment.PortableLogsDirectory,
            SystemAppLogFileOperations.PortableLogFileName);
        Assert.Equal("first-second", await File.ReadAllTextAsync(
            logPath,
            TestContext.Current.CancellationToken));
        Assert.Equal(
            Encoding.UTF8.GetByteCount("first-second"),
            await operations.GetLengthAsync(
                AppLogStorageMode.PortableData,
                archiveIndex: 0,
                TestContext.Current.CancellationToken));

        using var exclusive = new FileStream(
            logPath,
            FileMode.Open,
            FileAccess.ReadWrite,
            FileShare.None);
        Assert.Equal(Encoding.UTF8.GetByteCount("first-second"), exclusive.Length);
    }

    [Fact]
    public async Task CreateOrOverwriteTruncatesTheCurrentFile()
    {
        using var environment = new TemporaryLogEnvironment();
        SystemAppLogFileOperations operations = CreateOperations(environment);
        await operations.EnsureDirectoryAsync(
            AppLogStorageMode.PortableData,
            TestContext.Current.CancellationToken);
        await WriteCurrentAsync(
            operations,
            AppLogStorageMode.PortableData,
            AppLogFileOpenMode.AppendOrCreate,
            "long-existing-record");

        await WriteCurrentAsync(
            operations,
            AppLogStorageMode.PortableData,
            AppLogFileOpenMode.CreateOrOverwrite,
            "new");

        string logPath = Path.Combine(
            environment.PortableLogsDirectory,
            SystemAppLogFileOperations.PortableLogFileName);
        Assert.Equal("new", await File.ReadAllTextAsync(
            logPath,
            TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task PortableRotationUsesOnlyTheSevenFixedFileNames()
    {
        using var environment = new TemporaryLogEnvironment();
        SystemAppLogFileOperations operations = CreateOperations(environment);
        await operations.EnsureDirectoryAsync(
            AppLogStorageMode.PortableData,
            TestContext.Current.CancellationToken);
        await WriteCurrentAsync(
            operations,
            AppLogStorageMode.PortableData,
            AppLogFileOpenMode.CreateOrOverwrite,
            "record");

        for (int sourceIndex = 0;
            sourceIndex < SystemAppLogFileOperations.MaximumPortableArchiveIndex;
            sourceIndex++)
        {
            int destinationIndex = sourceIndex + 1;
            await operations.MoveFileAsync(
                AppLogStorageMode.PortableData,
                sourceIndex,
                destinationIndex,
                TestContext.Current.CancellationToken);

            Assert.False(File.Exists(GetPortablePath(
                environment,
                sourceIndex)));
            Assert.Equal("record", await File.ReadAllTextAsync(
                GetPortablePath(environment, destinationIndex),
                TestContext.Current.CancellationToken));
        }

        Assert.Equal(
            ["live-nfo-editor.6.log"],
            Directory.EnumerateFiles(environment.PortableLogsDirectory)
                .Select(static path => Path.GetFileName(path)!)
                .Order(StringComparer.Ordinal)
                .ToArray());
    }

    [Fact]
    public async Task MoveOverwritesTheNextArchiveAndMissingSourceIsNoOperation()
    {
        using var environment = new TemporaryLogEnvironment();
        SystemAppLogFileOperations operations = CreateOperations(environment);
        await operations.EnsureDirectoryAsync(
            AppLogStorageMode.PortableData,
            TestContext.Current.CancellationToken);

        await WriteCurrentAsync(
            operations,
            AppLogStorageMode.PortableData,
            AppLogFileOpenMode.CreateOrOverwrite,
            "old");
        await operations.MoveFileAsync(
            AppLogStorageMode.PortableData,
            sourceArchiveIndex: 0,
            destinationArchiveIndex: 1,
            TestContext.Current.CancellationToken);
        await WriteCurrentAsync(
            operations,
            AppLogStorageMode.PortableData,
            AppLogFileOpenMode.CreateOrOverwrite,
            "new");
        await operations.MoveFileAsync(
            AppLogStorageMode.PortableData,
            sourceArchiveIndex: 0,
            destinationArchiveIndex: 1,
            TestContext.Current.CancellationToken);

        string archivePath = GetPortablePath(environment, archiveIndex: 1);
        Assert.Equal("new", await File.ReadAllTextAsync(
            archivePath,
            TestContext.Current.CancellationToken));

        await operations.MoveFileAsync(
            AppLogStorageMode.PortableData,
            sourceArchiveIndex: 0,
            destinationArchiveIndex: 1,
            TestContext.Current.CancellationToken);

        Assert.Equal("new", await File.ReadAllTextAsync(
            archivePath,
            TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("length")]
    [InlineData("move")]
    [InlineData("delete")]
    public async Task MissingFileOperationIsANoOperationWithoutDirectoryCreation(
        string operation)
    {
        using var environment = new TemporaryLogEnvironment();
        SystemAppLogFileOperations operations = CreateOperations(environment);

        switch (operation)
        {
            case "length":
                Assert.Null(await operations.GetLengthAsync(
                    AppLogStorageMode.PortableData,
                    archiveIndex: 0,
                    TestContext.Current.CancellationToken));
                break;
            case "move":
                await operations.MoveFileAsync(
                    AppLogStorageMode.PortableData,
                    sourceArchiveIndex: 0,
                    destinationArchiveIndex: 1,
                    TestContext.Current.CancellationToken);
                break;
            case "delete":
                await operations.DeleteFileIfExistsAsync(
                    AppLogStorageMode.PortableData,
                    archiveIndex: 6,
                    TestContext.Current.CancellationToken);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(operation));
        }

        Assert.False(Directory.Exists(environment.PortableLogsDirectory));
    }

    [Fact]
    public async Task DeleteRemovesOnlyTheSelectedFixedArchive()
    {
        using var environment = new TemporaryLogEnvironment();
        SystemAppLogFileOperations operations = CreateOperations(environment);
        await operations.EnsureDirectoryAsync(
            AppLogStorageMode.PortableData,
            TestContext.Current.CancellationToken);
        await WriteCurrentAsync(
            operations,
            AppLogStorageMode.PortableData,
            AppLogFileOpenMode.CreateOrOverwrite,
            "archive");
        await operations.MoveFileAsync(
            AppLogStorageMode.PortableData,
            sourceArchiveIndex: 0,
            destinationArchiveIndex: 1,
            TestContext.Current.CancellationToken);
        string unrelatedPath = Path.Combine(
            environment.PortableLogsDirectory,
            "unrelated.log");
        await File.WriteAllTextAsync(
            unrelatedPath,
            "keep",
            TestContext.Current.CancellationToken);

        await operations.DeleteFileIfExistsAsync(
            AppLogStorageMode.PortableData,
            archiveIndex: 1,
            TestContext.Current.CancellationToken);

        Assert.False(File.Exists(GetPortablePath(environment, archiveIndex: 1)));
        Assert.Equal("keep", await File.ReadAllTextAsync(
            unrelatedPath,
            TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task TemporaryDiagnosticsUseOneFixedNonPortableFile()
    {
        using var environment = new TemporaryLogEnvironment();
        SystemAppLogFileOperations operations = CreateOperations(environment);
        await operations.EnsureDirectoryAsync(
            AppLogStorageMode.TemporaryDiagnostic,
            TestContext.Current.CancellationToken);

        await WriteCurrentAsync(
            operations,
            AppLogStorageMode.TemporaryDiagnostic,
            AppLogFileOpenMode.CreateOrOverwrite,
            "diagnostic");

        string diagnosticPath = Path.Combine(
            environment.TemporaryLogsDirectory,
            SystemAppLogFileOperations.TemporaryDiagnosticLogFileName);
        Assert.Equal("diagnostic", await File.ReadAllTextAsync(
            diagnosticPath,
            TestContext.Current.CancellationToken));
        Assert.False(Directory.Exists(environment.PortableLogsDirectory));
        Assert.Equal(
            Encoding.UTF8.GetByteCount("diagnostic"),
            await operations.GetLengthAsync(
                AppLogStorageMode.TemporaryDiagnostic,
                archiveIndex: 0,
                TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("storage")]
    [InlineData("negative-index")]
    [InlineData("excess-index")]
    [InlineData("temporary-archive")]
    [InlineData("archive-open")]
    [InlineData("open-mode")]
    [InlineData("temporary-move")]
    [InlineData("non-adjacent-move")]
    [InlineData("temporary-delete")]
    public async Task InvalidModeIndexOrMoveIsRejectedBeforeIo(string scenario)
    {
        using var environment = new TemporaryLogEnvironment();
        SystemAppLogFileOperations operations = CreateOperations(environment);

        Func<Task> action = scenario switch
        {
            "storage" => () => operations.EnsureDirectoryAsync(
                AppLogStorageMode.None,
                CancellationToken.None),
            "negative-index" => () => operations.GetLengthAsync(
                AppLogStorageMode.PortableData,
                archiveIndex: -1,
                CancellationToken.None),
            "excess-index" => () => operations.GetLengthAsync(
                AppLogStorageMode.PortableData,
                archiveIndex: 7,
                CancellationToken.None),
            "temporary-archive" => () => operations.GetLengthAsync(
                AppLogStorageMode.TemporaryDiagnostic,
                archiveIndex: 1,
                CancellationToken.None),
            "archive-open" => () => operations.OpenFileAsync(
                AppLogStorageMode.PortableData,
                archiveIndex: 1,
                AppLogFileOpenMode.AppendOrCreate,
                CancellationToken.None),
            "open-mode" => () => operations.OpenFileAsync(
                AppLogStorageMode.PortableData,
                archiveIndex: 0,
                (AppLogFileOpenMode)999,
                CancellationToken.None),
            "temporary-move" => () => operations.MoveFileAsync(
                AppLogStorageMode.TemporaryDiagnostic,
                sourceArchiveIndex: 0,
                destinationArchiveIndex: 1,
                CancellationToken.None),
            "non-adjacent-move" => () => operations.MoveFileAsync(
                AppLogStorageMode.PortableData,
                sourceArchiveIndex: 0,
                destinationArchiveIndex: 2,
                CancellationToken.None),
            "temporary-delete" => () => operations.DeleteFileIfExistsAsync(
                AppLogStorageMode.TemporaryDiagnostic,
                archiveIndex: 1,
                CancellationToken.None),
            _ => throw new ArgumentOutOfRangeException(nameof(scenario)),
        };

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(action);

        Assert.False(Directory.Exists(environment.PortableLogsDirectory));
        Assert.False(Directory.Exists(environment.TemporaryLogsDirectory));
    }

    [Fact]
    public async Task PortableProviderCannotRedirectLogsOutsideApplicationData()
    {
        using var environment = new TemporaryLogEnvironment();
        string otherBaseDirectory = Path.Combine(environment.RootPath, "other-app");
        Directory.CreateDirectory(otherBaseDirectory);
        var provider = new RecordingPathProvider(
            PortableDataPaths.Create(otherBaseDirectory));
        var operations = new SystemAppLogFileOperations(provider, environment);

        await Assert.ThrowsAsync<InvalidOperationException>(
            async () => await operations.EnsureDirectoryAsync(
                AppLogStorageMode.PortableData,
                CancellationToken.None));

        Assert.False(Directory.Exists(provider.Paths.LogsDirectory));
        Assert.False(Directory.Exists(environment.PortableLogsDirectory));
    }

    [Fact]
    public async Task PreCanceledDirectoryCreationPerformsNoIo()
    {
        using var environment = new TemporaryLogEnvironment();
        SystemAppLogFileOperations operations = CreateOperations(environment);
        using var cancellationSource = new CancellationTokenSource();
        await cancellationSource.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => operations.EnsureDirectoryAsync(
                AppLogStorageMode.PortableData,
                cancellationSource.Token));

        Assert.False(Directory.Exists(environment.PortableLogsDirectory));
    }

    [Fact]
    public async Task RelativeTemporaryDirectoryIsRejectedBeforeIo()
    {
        using var environment = new TemporaryLogEnvironment();
        var invalidEnvironment = new RelativeTemporaryEnvironment(environment);
        var operations = new SystemAppLogFileOperations(
            new RecordingPathProvider(
                PortableDataPaths.Create(environment.ApplicationBaseDirectory)),
            invalidEnvironment);

        await Assert.ThrowsAsync<InvalidOperationException>(
            async () => await operations.EnsureDirectoryAsync(
                AppLogStorageMode.TemporaryDiagnostic,
                TestContext.Current.CancellationToken));

        Assert.False(Directory.Exists(environment.TemporaryLogsDirectory));
    }

    [Fact]
    public void FileOperationsContractAcceptsNoArbitraryPath()
    {
        MethodInfo[] operationMethods = typeof(IAppLogFileOperations)
            .GetMethods(BindingFlags.Instance | BindingFlags.Public)
            .Where(static method => method.DeclaringType == typeof(IAppLogFileOperations))
            .ToArray();

        Assert.NotEmpty(operationMethods);
        Assert.DoesNotContain(
            operationMethods.SelectMany(static method => method.GetParameters()),
            static parameter => parameter.ParameterType == typeof(string)
                || parameter.ParameterType == typeof(FileInfo)
                || parameter.ParameterType == typeof(DirectoryInfo));
        Assert.All(
            operationMethods,
            static method =>
            {
                Assert.EndsWith("Async", method.Name, StringComparison.Ordinal);
                Assert.Equal(
                    typeof(CancellationToken),
                    method.GetParameters()[^1].ParameterType);
            });

        MethodInfo[] fileMethods = typeof(IAppLogFile)
            .GetMethods(BindingFlags.Instance | BindingFlags.Public)
            .Where(static method => method.DeclaringType == typeof(IAppLogFile))
            .ToArray();
        Assert.All(
            fileMethods,
            static method =>
            {
                Assert.EndsWith("Async", method.Name, StringComparison.Ordinal);
                Assert.Equal(
                    typeof(CancellationToken),
                    method.GetParameters()[^1].ParameterType);
            });
    }

    private static SystemAppLogFileOperations CreateOperations(
        TemporaryLogEnvironment environment)
    {
        return new SystemAppLogFileOperations(
            new RecordingPathProvider(
                PortableDataPaths.Create(environment.ApplicationBaseDirectory)),
            environment);
    }

    private static async Task WriteCurrentAsync(
        SystemAppLogFileOperations operations,
        AppLogStorageMode storageMode,
        AppLogFileOpenMode openMode,
        string content)
    {
        await using IAppLogFile file = await operations.OpenFileAsync(
            storageMode,
            archiveIndex: 0,
            openMode,
            TestContext.Current.CancellationToken);
        await file.WriteAsync(
            Encoding.UTF8.GetBytes(content),
            TestContext.Current.CancellationToken);
        await file.FlushAsync(TestContext.Current.CancellationToken);
    }

    private static string GetPortablePath(
        TemporaryLogEnvironment environment,
        int archiveIndex)
    {
        string fileName = archiveIndex == 0
            ? SystemAppLogFileOperations.PortableLogFileName
            : $"live-nfo-editor.{archiveIndex}.log";
        return Path.Combine(environment.PortableLogsDirectory, fileName);
    }

    private sealed class RecordingPathProvider(
        PortableDataPaths paths) : IApplicationPathProvider
    {
        public PortableDataPaths Paths { get; } = paths;

        public int GetPathsCount { get; private set; }

        public PortableDataPaths GetPaths()
        {
            GetPathsCount++;
            return Paths;
        }
    }

    private sealed class RelativeTemporaryEnvironment(
        IAppEnvironmentPaths source) : IAppEnvironmentPaths
    {
        public string ApplicationBaseDirectory =>
            source.ApplicationBaseDirectory;

        public string TemporaryDirectory => @"relative-system-temp";

        public string UserProfileDirectory => source.UserProfileDirectory;

        public string WindowsDirectory => source.WindowsDirectory;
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
            ApplicationBaseDirectory = Path.Combine(RootPath, "app");
            TemporaryDirectory = Path.Combine(RootPath, "system-temp");
            UserProfileDirectory = Path.Combine(RootPath, "users", "artificial-user");
            WindowsDirectory = Path.Combine(RootPath, "windows");
            Directory.CreateDirectory(ApplicationBaseDirectory);
            Directory.CreateDirectory(TemporaryDirectory);
        }

        public string RootPath { get; }

        public string ApplicationBaseDirectory { get; }

        public string TemporaryDirectory { get; }

        public string UserProfileDirectory { get; }

        public string WindowsDirectory { get; }

        public string PortableLogsDirectory => Path.Combine(
            ApplicationBaseDirectory,
            "Data",
            "Logs");

        public string TemporaryLogsDirectory => Path.Combine(
            TemporaryDirectory,
            "LiveNfoEditor",
            "Logs");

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
