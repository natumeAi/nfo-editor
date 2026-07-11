using System.ComponentModel;
using System.Diagnostics;
using System.IO;

namespace LiveNfoEditor.App.SystemIntegration;

public sealed class WindowsExplorerSelectProcessLauncher :
    IExplorerSelectProcessLauncher
{
    public async Task<ExplorerSelectLaunchResult> LaunchAsync(
        ExplorerSelectRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (cancellationToken.IsCancellationRequested)
        {
            return ExplorerSelectLaunchResult.Create(
                ExplorerSelectLaunchStatus.Canceled);
        }

        try
        {
            return await Task.Run(
                () => Launch(request, cancellationToken),
                cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return ExplorerSelectLaunchResult.Create(
                ExplorerSelectLaunchStatus.Canceled);
        }
        catch (Exception exception) when (exception is
            Win32Exception or
            InvalidOperationException or
            NotSupportedException or
            FileNotFoundException or
            DirectoryNotFoundException or
            UnauthorizedAccessException)
        {
            return ExplorerSelectLaunchResult.Create(
                ExplorerSelectLaunchStatus.Failed);
        }
    }

    private static ExplorerSelectLaunchResult Launch(
        ExplorerSelectRequest request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var startInfo = new ProcessStartInfo
        {
            FileName = request.ExplorerExecutablePath,
            UseShellExecute = false,
        };
        startInfo.ArgumentList.Add($"/select,{request.TargetFilePath}");

        using Process? process = Process.Start(startInfo);
        return ExplorerSelectLaunchResult.Create(
            process is null
                ? ExplorerSelectLaunchStatus.Failed
                : ExplorerSelectLaunchStatus.Started);
    }
}
