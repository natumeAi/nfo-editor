using System.IO;

namespace LiveNfoEditor.App.SystemIntegration;

public sealed class WindowsFileRevealService : IFileRevealService
{
    private readonly IWindowsDirectoryProvider windowsDirectoryProvider;
    private readonly IExplorerSelectProcessLauncher processLauncher;

    public WindowsFileRevealService(
        IWindowsDirectoryProvider windowsDirectoryProvider,
        IExplorerSelectProcessLauncher processLauncher)
    {
        this.windowsDirectoryProvider = windowsDirectoryProvider
            ?? throw new ArgumentNullException(nameof(windowsDirectoryProvider));
        this.processLauncher = processLauncher
            ?? throw new ArgumentNullException(nameof(processLauncher));
    }

    public async Task<FileRevealResult> RevealAsync(
        string nfoFilePath,
        CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return FileRevealResult.Create(FileRevealStatus.Canceled);
        }

        if (!TryNormalizeNfoPath(nfoFilePath, out string normalizedNfoPath))
        {
            return FileRevealResult.Create(FileRevealStatus.InvalidNfoPath);
        }

        if (!TryGetExplorerPath(out string explorerPath))
        {
            return FileRevealResult.Create(
                FileRevealStatus.WindowsDirectoryUnavailable);
        }

        try
        {
            ExplorerSelectLaunchResult result = await processLauncher.LaunchAsync(
                new ExplorerSelectRequest(explorerPath, normalizedNfoPath),
                cancellationToken).ConfigureAwait(false);
            return FileRevealResult.Create(result.Status switch
            {
                ExplorerSelectLaunchStatus.Started => FileRevealStatus.Revealed,
                ExplorerSelectLaunchStatus.Canceled => FileRevealStatus.Canceled,
                ExplorerSelectLaunchStatus.Failed => FileRevealStatus.LaunchFailed,
                _ => FileRevealStatus.LaunchFailed,
            });
        }
        catch (OperationCanceledException)
        {
            return FileRevealResult.Create(FileRevealStatus.Canceled);
        }
        catch (Exception)
        {
            return FileRevealResult.Create(FileRevealStatus.LaunchFailed);
        }
    }

    private static bool TryNormalizeNfoPath(
        string nfoFilePath,
        out string normalizedPath)
    {
        normalizedPath = string.Empty;
        if (string.IsNullOrWhiteSpace(nfoFilePath)
            || !Path.IsPathFullyQualified(nfoFilePath)
            || !string.Equals(
                Path.GetExtension(nfoFilePath),
                ".nfo",
                StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        try
        {
            string fullPath = Path.GetFullPath(nfoFilePath);
            if (string.IsNullOrWhiteSpace(Path.GetFileName(fullPath)))
            {
                return false;
            }

            normalizedPath = fullPath;
            return true;
        }
        catch (Exception exception) when (exception is
            ArgumentException or
            NotSupportedException or
            PathTooLongException)
        {
            return false;
        }
    }

    private bool TryGetExplorerPath(out string explorerPath)
    {
        explorerPath = string.Empty;
        try
        {
            string windowsDirectory = windowsDirectoryProvider.WindowsDirectory;
            if (string.IsNullOrWhiteSpace(windowsDirectory)
                || !Path.IsPathFullyQualified(windowsDirectory))
            {
                return false;
            }

            string normalizedWindowsDirectory = Path.TrimEndingDirectorySeparator(
                Path.GetFullPath(windowsDirectory));
            string candidate = Path.GetFullPath(Path.Combine(
                normalizedWindowsDirectory,
                "explorer.exe"));
            if (!string.Equals(
                Path.GetDirectoryName(candidate),
                normalizedWindowsDirectory,
                StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            explorerPath = candidate;
            return true;
        }
        catch (Exception exception) when (exception is
            ArgumentException or
            NotSupportedException or
            PathTooLongException)
        {
            return false;
        }
    }
}
