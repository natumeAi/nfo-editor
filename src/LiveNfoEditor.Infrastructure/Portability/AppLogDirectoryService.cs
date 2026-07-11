using LiveNfoEditor.Core.Portability;

namespace LiveNfoEditor.Infrastructure.Portability;

public sealed class AppLogDirectoryService : IAppLogDirectoryService
{
    private readonly IApplicationPathProvider applicationPathProvider;
    private readonly IAppLogFileOperations fileOperations;
    private readonly IAppLogProcessLauncher processLauncher;

    public AppLogDirectoryService()
        : this(CreateSystemDependencies())
    {
    }

    private AppLogDirectoryService(SystemDependencies dependencies)
        : this(
            dependencies.ApplicationPathProvider,
            dependencies.FileOperations,
            dependencies.ProcessLauncher)
    {
    }

    internal AppLogDirectoryService(
        IApplicationPathProvider applicationPathProvider,
        IAppLogFileOperations fileOperations,
        IAppLogProcessLauncher processLauncher)
    {
        this.applicationPathProvider = applicationPathProvider
            ?? throw new ArgumentNullException(nameof(applicationPathProvider));
        this.fileOperations = fileOperations
            ?? throw new ArgumentNullException(nameof(fileOperations));
        this.processLauncher = processLauncher
            ?? throw new ArgumentNullException(nameof(processLauncher));
    }

    public async Task<AppLogDirectoryOpenResult> OpenAsync(
        CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return AppLogDirectoryOpenResult.Create(
                AppLogDirectoryOpenStatus.Canceled);
        }

        PortableDataPaths paths;
        try
        {
            paths = applicationPathProvider.GetPaths();
        }
        catch (Exception exception)
            when (AppLogExceptionClassifier.IsExpected(exception))
        {
            return AppLogDirectoryOpenResult.Create(
                AppLogDirectoryOpenStatus.DirectoryUnavailable,
                AppLogExceptionClassifier.Map(exception));
        }

        try
        {
            await fileOperations.EnsureDirectoryAsync(
                AppLogStorageMode.PortableData,
                cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return AppLogDirectoryOpenResult.Create(
                AppLogDirectoryOpenStatus.Canceled);
        }
        catch (Exception exception)
            when (AppLogExceptionClassifier.IsExpected(exception))
        {
            return AppLogDirectoryOpenResult.Create(
                AppLogDirectoryOpenStatus.DirectoryUnavailable,
                AppLogExceptionClassifier.Map(exception));
        }

        try
        {
            await processLauncher.OpenLogDirectoryAsync(
                paths.LogsDirectory,
                cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return AppLogDirectoryOpenResult.Create(
                AppLogDirectoryOpenStatus.Canceled);
        }
        catch (Exception exception)
            when (AppLogExceptionClassifier.IsExpected(exception))
        {
            return AppLogDirectoryOpenResult.Create(
                AppLogDirectoryOpenStatus.LaunchFailed,
                AppLogExceptionClassifier.MapLaunch(exception));
        }

        return AppLogDirectoryOpenResult.Create(
            AppLogDirectoryOpenStatus.Opened);
    }

    private static SystemDependencies CreateSystemDependencies()
    {
        var environmentPaths = new SystemAppEnvironmentPaths();
        var pathProvider = new ApplicationPathProvider(environmentPaths);
        var fileOperations = new SystemAppLogFileOperations(
            pathProvider,
            environmentPaths);
        var processLauncher = new WindowsExplorerProcessLauncher(
            pathProvider,
            environmentPaths);
        return new SystemDependencies(
            pathProvider,
            fileOperations,
            processLauncher);
    }

    private sealed record SystemDependencies(
        IApplicationPathProvider ApplicationPathProvider,
        IAppLogFileOperations FileOperations,
        IAppLogProcessLauncher ProcessLauncher);
}
