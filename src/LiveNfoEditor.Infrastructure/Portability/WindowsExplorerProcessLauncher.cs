using System.Diagnostics;
using LiveNfoEditor.Core.Portability;

namespace LiveNfoEditor.Infrastructure.Portability;

internal sealed class WindowsExplorerProcessLauncher : IAppLogProcessLauncher
{
    private readonly IApplicationPathProvider applicationPathProvider;
    private readonly IAppEnvironmentPaths environmentPaths;

    public WindowsExplorerProcessLauncher(
        IApplicationPathProvider applicationPathProvider,
        IAppEnvironmentPaths environmentPaths)
    {
        this.applicationPathProvider = applicationPathProvider
            ?? throw new ArgumentNullException(nameof(applicationPathProvider));
        this.environmentPaths = environmentPaths
            ?? throw new ArgumentNullException(nameof(environmentPaths));
    }

    public Task OpenLogDirectoryAsync(
        string logDirectoryPath,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ProcessStartInfo startInfo = CreateStartInfo(logDirectoryPath);
        return Task.Run(
            () =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                Process? process = Process.Start(startInfo);
                if (process is null)
                {
                    throw new InvalidOperationException(
                        "Explorer could not be started.");
                }

                process.Dispose();
            },
            cancellationToken);
    }

    internal ProcessStartInfo CreateStartInfo(string logDirectoryPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(logDirectoryPath);
        if (!Path.IsPathFullyQualified(logDirectoryPath))
        {
            throw new ArgumentException(
                "The log directory must be an absolute path.",
                nameof(logDirectoryPath));
        }

        PortableDataPaths paths = applicationPathProvider.GetPaths();
        string requestedPath = Path.TrimEndingDirectorySeparator(
            Path.GetFullPath(logDirectoryPath));
        string expectedPath = Path.TrimEndingDirectorySeparator(
            Path.GetFullPath(paths.LogsDirectory));
        if (!string.Equals(
            requestedPath,
            expectedPath,
            StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException(
                "Only the fixed portable log directory can be opened.",
                nameof(logDirectoryPath));
        }

        string windowsDirectory = environmentPaths.WindowsDirectory;
        if (string.IsNullOrWhiteSpace(windowsDirectory)
            || !Path.IsPathFullyQualified(windowsDirectory))
        {
            throw new InvalidOperationException(
                "The Windows directory is unavailable.");
        }

        string explorerPath = Path.GetFullPath(Path.Combine(
            windowsDirectory,
            "explorer.exe"));
        var startInfo = new ProcessStartInfo
        {
            FileName = explorerPath,
            UseShellExecute = false,
        };
        startInfo.ArgumentList.Add(expectedPath);
        return startInfo;
    }
}
