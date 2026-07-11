using LiveNfoEditor.Core.Portability;
using LiveNfoEditor.Infrastructure.Portability;

namespace LiveNfoEditor.Infrastructure.Tests;

[Trait(TestTraits.TestType, TestTraits.Unit)]
public sealed class AppLogDirectoryServiceTests
{
    [Fact]
    public async Task OpenEnsuresPortableDirectoryBeforeLaunchingFixedLogsPath()
    {
        var calls = new List<string>();
        PortableDataPaths paths = CreatePaths();
        var pathProvider = new RecordingPathProvider(paths);
        var fileOperations = new RecordingFileOperations(calls);
        var launcher = new RecordingProcessLauncher(calls);
        var service = new AppLogDirectoryService(
            pathProvider,
            fileOperations,
            launcher);

        AppLogDirectoryOpenResult result = await service.OpenAsync(
            TestContext.Current.CancellationToken);

        Assert.Equal(AppLogDirectoryOpenStatus.Opened, result.Status);
        Assert.True(result.IsOpened);
        Assert.Equal(AppLogFailureCode.None, result.FailureCode);
        Assert.Equal(["Ensure", "Launch"], calls);
        Assert.Equal(AppLogStorageMode.PortableData, fileOperations.StorageMode);
        Assert.Equal(1, fileOperations.EnsureCount);
        Assert.Equal(1, pathProvider.GetPathsCount);
        Assert.Equal(1, launcher.CallCount);
        Assert.Equal(paths.LogsDirectory, launcher.LogDirectoryPath);
    }

    [Fact]
    public async Task DirectoryCreationFailureDoesNotLaunchOrExposeDiagnostics()
    {
        const string sensitiveDiagnostic =
            @"\\private-server\secret-share\concert.nfo: <plot>private</plot>; token=secret";
        var calls = new List<string>();
        var pathProvider = new RecordingPathProvider(CreatePaths());
        var fileOperations = new RecordingFileOperations(calls)
        {
            EnsureException = new IOException(sensitiveDiagnostic),
        };
        var launcher = new RecordingProcessLauncher(calls);
        var service = new AppLogDirectoryService(
            pathProvider,
            fileOperations,
            launcher);

        AppLogDirectoryOpenResult result = await service.OpenAsync(
            TestContext.Current.CancellationToken);

        Assert.Equal(
            AppLogDirectoryOpenStatus.DirectoryUnavailable,
            result.Status);
        Assert.False(result.IsOpened);
        Assert.Equal(AppLogFailureCode.IoFailure, result.FailureCode);
        Assert.Equal(["Ensure"], calls);
        Assert.Equal(AppLogStorageMode.PortableData, fileOperations.StorageMode);
        Assert.Equal(1, pathProvider.GetPathsCount);
        Assert.Equal(0, launcher.CallCount);
        AssertNoDiagnosticSurface(result, sensitiveDiagnostic);
    }

    [Fact]
    public async Task LauncherFailureIsStructuredWithoutExceptionOrPathDetails()
    {
        const string sensitiveDiagnostic =
            @"Explorer failed for \\private-server\secret-share; credential=private-token";
        var calls = new List<string>();
        PortableDataPaths paths = CreatePaths();
        var pathProvider = new RecordingPathProvider(paths);
        var fileOperations = new RecordingFileOperations(calls);
        var launcher = new RecordingProcessLauncher(calls)
        {
            Exception = new InvalidOperationException(sensitiveDiagnostic),
        };
        var service = new AppLogDirectoryService(
            pathProvider,
            fileOperations,
            launcher);

        AppLogDirectoryOpenResult result = await service.OpenAsync(
            TestContext.Current.CancellationToken);

        Assert.Equal(AppLogDirectoryOpenStatus.LaunchFailed, result.Status);
        Assert.False(result.IsOpened);
        Assert.Equal(AppLogFailureCode.LaunchFailed, result.FailureCode);
        Assert.Equal(["Ensure", "Launch"], calls);
        Assert.Equal(1, launcher.CallCount);
        Assert.Equal(paths.LogsDirectory, launcher.LogDirectoryPath);
        AssertNoDiagnosticSurface(
            result,
            sensitiveDiagnostic,
            paths.LogsDirectory);
    }

    [Fact]
    public async Task PreCanceledOpenTouchesNoDirectoryPathOrLauncher()
    {
        var calls = new List<string>();
        var pathProvider = new RecordingPathProvider(CreatePaths());
        var fileOperations = new RecordingFileOperations(calls);
        var launcher = new RecordingProcessLauncher(calls);
        var service = new AppLogDirectoryService(
            pathProvider,
            fileOperations,
            launcher);
        using var cancellationSource = new CancellationTokenSource();
        await cancellationSource.CancelAsync();

        AppLogDirectoryOpenResult result = await service.OpenAsync(
            cancellationSource.Token);

        Assert.Equal(AppLogDirectoryOpenStatus.Canceled, result.Status);
        Assert.Equal(AppLogFailureCode.None, result.FailureCode);
        Assert.Empty(calls);
        Assert.Equal(0, fileOperations.EnsureCount);
        Assert.Equal(0, pathProvider.GetPathsCount);
        Assert.Equal(0, launcher.CallCount);
    }

    [Fact]
    public async Task CancellationAfterDirectoryCreationIsReturnedByLauncherBoundary()
    {
        var calls = new List<string>();
        PortableDataPaths paths = CreatePaths();
        var pathProvider = new RecordingPathProvider(paths);
        using var cancellationSource = new CancellationTokenSource();
        var fileOperations = new RecordingFileOperations(calls)
        {
            AfterEnsure = cancellationSource.Cancel,
        };
        var launcher = new RecordingProcessLauncher(calls);
        var service = new AppLogDirectoryService(
            pathProvider,
            fileOperations,
            launcher);

        AppLogDirectoryOpenResult result = await service.OpenAsync(
            cancellationSource.Token);

        Assert.Equal(AppLogDirectoryOpenStatus.Canceled, result.Status);
        Assert.Equal(AppLogFailureCode.None, result.FailureCode);
        Assert.Equal(["Ensure", "Launch"], calls);
        Assert.Equal(1, fileOperations.EnsureCount);
        Assert.Equal(1, pathProvider.GetPathsCount);
        Assert.Equal(1, launcher.CallCount);
        Assert.Equal(paths.LogsDirectory, launcher.LogDirectoryPath);
    }

    [Fact]
    public async Task CancellationThrownDuringDirectoryCreationDoesNotLaunch()
    {
        var calls = new List<string>();
        var pathProvider = new RecordingPathProvider(CreatePaths());
        var fileOperations = new RecordingFileOperations(calls)
        {
            EnsureException = new OperationCanceledException(),
        };
        var launcher = new RecordingProcessLauncher(calls);
        var service = new AppLogDirectoryService(
            pathProvider,
            fileOperations,
            launcher);

        AppLogDirectoryOpenResult result = await service.OpenAsync(
            TestContext.Current.CancellationToken);

        Assert.Equal(AppLogDirectoryOpenStatus.Canceled, result.Status);
        Assert.Equal(AppLogFailureCode.None, result.FailureCode);
        Assert.Equal(["Ensure"], calls);
        Assert.Equal(1, pathProvider.GetPathsCount);
        Assert.Equal(0, launcher.CallCount);
    }

    [Fact]
    public async Task WindowsLauncherRejectsNonFixedPathBeforeProcessBoundary()
    {
        PortableDataPaths paths = CreatePaths();
        var pathProvider = new RecordingPathProvider(paths);
        var environmentPaths = new RecordingEnvironmentPaths(paths);
        var launcher = new WindowsExplorerProcessLauncher(
            pathProvider,
            environmentPaths);
        string nonFixedPath = Path.Combine(paths.DataDirectory, "not-logs");

        await Assert.ThrowsAsync<ArgumentException>(
            async () => await launcher.OpenLogDirectoryAsync(
                nonFixedPath,
                TestContext.Current.CancellationToken));

        Assert.Equal(1, pathProvider.GetPathsCount);
        Assert.Equal(0, environmentPaths.WindowsDirectoryAccessCount);
    }

    [Fact]
    public async Task PathProviderFailureIsStructuredBeforeDirectoryCreation()
    {
        var calls = new List<string>();
        var pathProvider = new RecordingPathProvider(
            CreatePaths(),
            new InvalidOperationException("private provider path"));
        var fileOperations = new RecordingFileOperations(calls);
        var launcher = new RecordingProcessLauncher(calls);
        var service = new AppLogDirectoryService(
            pathProvider,
            fileOperations,
            launcher);

        AppLogDirectoryOpenResult result = await service.OpenAsync(
            TestContext.Current.CancellationToken);

        Assert.Equal(
            AppLogDirectoryOpenStatus.DirectoryUnavailable,
            result.Status);
        Assert.Equal(
            AppLogFailureCode.UnexpectedFailure,
            result.FailureCode);
        Assert.Empty(calls);
    }

    [Fact]
    public async Task WindowsLauncherRejectsRelativePathBeforeReadingProviders()
    {
        PortableDataPaths paths = CreatePaths();
        var pathProvider = new RecordingPathProvider(paths);
        var environmentPaths = new RecordingEnvironmentPaths(paths);
        var launcher = new WindowsExplorerProcessLauncher(
            pathProvider,
            environmentPaths);

        await Assert.ThrowsAsync<ArgumentException>(
            async () => await launcher.OpenLogDirectoryAsync(
                @"Data\Logs",
                TestContext.Current.CancellationToken));

        Assert.Equal(0, pathProvider.GetPathsCount);
        Assert.Equal(0, environmentPaths.WindowsDirectoryAccessCount);
    }

    [Fact]
    public async Task WindowsLauncherRejectsMissingWindowsDirectoryBeforeStart()
    {
        PortableDataPaths paths = CreatePaths();
        var pathProvider = new RecordingPathProvider(paths);
        var environmentPaths = new RecordingEnvironmentPaths(
            paths,
            windowsDirectory: string.Empty);
        var launcher = new WindowsExplorerProcessLauncher(
            pathProvider,
            environmentPaths);

        await Assert.ThrowsAsync<InvalidOperationException>(
            async () => await launcher.OpenLogDirectoryAsync(
                paths.LogsDirectory,
                TestContext.Current.CancellationToken));

        Assert.Equal(1, environmentPaths.WindowsDirectoryAccessCount);
    }

    [Fact]
    public void WindowsLauncherBuildsSafeStartInfoWithoutStartingExplorer()
    {
        PortableDataPaths paths = CreatePaths();
        string windowsDirectory = Path.Combine(
            paths.ApplicationBaseDirectory,
            "windows");
        var launcher = new WindowsExplorerProcessLauncher(
            new RecordingPathProvider(paths),
            new RecordingEnvironmentPaths(paths, windowsDirectory));

        System.Diagnostics.ProcessStartInfo startInfo =
            launcher.CreateStartInfo(paths.LogsDirectory);

        Assert.Equal(
            Path.Combine(windowsDirectory, "explorer.exe"),
            startInfo.FileName);
        Assert.True(Path.IsPathFullyQualified(startInfo.FileName));
        Assert.False(startInfo.UseShellExecute);
        Assert.Equal([paths.LogsDirectory], startInfo.ArgumentList);
        Assert.Empty(startInfo.Arguments);
    }

    private static PortableDataPaths CreatePaths()
    {
        return PortableDataPaths.Create(Path.Combine(
            Path.GetTempPath(),
            "LiveNfoEditor.Tests",
            "artificial-app-base"));
    }

    private static void AssertNoDiagnosticSurface(
        AppLogDirectoryOpenResult result,
        params string[] sensitiveValues)
    {
        Assert.DoesNotContain(
            result.GetType().GetProperties(),
            static property => typeof(Exception).IsAssignableFrom(
                property.PropertyType));
        foreach (string sensitiveValue in sensitiveValues)
        {
            Assert.DoesNotContain(
                sensitiveValue,
                result.ToString() ?? string.Empty,
                StringComparison.Ordinal);
        }
    }

    private sealed class RecordingPathProvider(
        PortableDataPaths paths,
        Exception? exception = null) : IApplicationPathProvider
    {
        public int GetPathsCount { get; private set; }

        public PortableDataPaths GetPaths()
        {
            GetPathsCount++;
            if (exception is not null)
            {
                throw exception;
            }

            return paths;
        }
    }

    private sealed class RecordingFileOperations(
        List<string> calls) : IAppLogFileOperations
    {
        public Exception? EnsureException { get; init; }

        public Action? AfterEnsure { get; init; }

        public int EnsureCount { get; private set; }

        public AppLogStorageMode? StorageMode { get; private set; }

        public Task EnsureDirectoryAsync(
            AppLogStorageMode storageMode,
            CancellationToken cancellationToken)
        {
            EnsureCount++;
            StorageMode = storageMode;
            calls.Add("Ensure");
            if (EnsureException is not null)
            {
                throw EnsureException;
            }

            cancellationToken.ThrowIfCancellationRequested();
            AfterEnsure?.Invoke();
            return Task.CompletedTask;
        }

        public Task<long?> GetLengthAsync(
            AppLogStorageMode storageMode,
            int archiveIndex,
            CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public Task<IAppLogFile> OpenFileAsync(
            AppLogStorageMode storageMode,
            int archiveIndex,
            AppLogFileOpenMode openMode,
            CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public Task MoveFileAsync(
            AppLogStorageMode storageMode,
            int sourceArchiveIndex,
            int destinationArchiveIndex,
            CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public Task DeleteFileIfExistsAsync(
            AppLogStorageMode storageMode,
            int archiveIndex,
            CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }
    }

    private sealed class RecordingProcessLauncher(
        List<string> calls) : IAppLogProcessLauncher
    {
        public Exception? Exception { get; init; }

        public int CallCount { get; private set; }

        public string? LogDirectoryPath { get; private set; }

        public Task OpenLogDirectoryAsync(
            string logDirectoryPath,
            CancellationToken cancellationToken)
        {
            CallCount++;
            LogDirectoryPath = logDirectoryPath;
            calls.Add("Launch");
            cancellationToken.ThrowIfCancellationRequested();
            if (Exception is not null)
            {
                throw Exception;
            }

            return Task.CompletedTask;
        }
    }

    private sealed class RecordingEnvironmentPaths(
        PortableDataPaths paths,
        string? windowsDirectory = null) : IAppEnvironmentPaths
    {
        public string ApplicationBaseDirectory => paths.ApplicationBaseDirectory;

        public string TemporaryDirectory => Path.GetTempPath();

        public string UserProfileDirectory => Path.Combine(
            paths.ApplicationBaseDirectory,
            "artificial-user");

        public string WindowsDirectory
        {
            get
            {
                WindowsDirectoryAccessCount++;
                return windowsDirectory
                    ?? Path.Combine(paths.ApplicationBaseDirectory, "windows");
            }
        }

        public int WindowsDirectoryAccessCount { get; private set; }
    }
}
