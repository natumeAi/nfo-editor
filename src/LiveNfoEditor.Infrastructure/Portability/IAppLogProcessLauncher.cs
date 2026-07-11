namespace LiveNfoEditor.Infrastructure.Portability;

internal interface IAppLogProcessLauncher
{
    Task OpenLogDirectoryAsync(
        string logDirectoryPath,
        CancellationToken cancellationToken);
}
