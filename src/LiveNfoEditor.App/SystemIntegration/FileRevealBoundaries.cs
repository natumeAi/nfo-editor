using System.IO;

namespace LiveNfoEditor.App.SystemIntegration;

public interface IWindowsDirectoryProvider
{
    string WindowsDirectory { get; }
}

public interface IExplorerSelectProcessLauncher
{
    Task<ExplorerSelectLaunchResult> LaunchAsync(
        ExplorerSelectRequest request,
        CancellationToken cancellationToken);
}

public sealed record ExplorerSelectRequest
{
    public ExplorerSelectRequest(
        string explorerExecutablePath,
        string targetFilePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(explorerExecutablePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(targetFilePath);
        if (!Path.IsPathFullyQualified(explorerExecutablePath)
            || !Path.IsPathFullyQualified(targetFilePath))
        {
            throw new ArgumentException(
                "Explorer selection paths must be absolute.");
        }

        ExplorerExecutablePath = explorerExecutablePath;
        TargetFilePath = targetFilePath;
    }

    public string ExplorerExecutablePath { get; }

    public string TargetFilePath { get; }
}

public enum ExplorerSelectLaunchStatus
{
    Started,
    Failed,
    Canceled,
}

public sealed class ExplorerSelectLaunchResult
{
    private ExplorerSelectLaunchResult(ExplorerSelectLaunchStatus status)
    {
        Status = status;
    }

    public ExplorerSelectLaunchStatus Status { get; }

    public static ExplorerSelectLaunchResult Create(
        ExplorerSelectLaunchStatus status)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status));
        }

        return new ExplorerSelectLaunchResult(status);
    }
}
