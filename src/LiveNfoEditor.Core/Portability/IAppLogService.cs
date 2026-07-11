namespace LiveNfoEditor.Core.Portability;

public interface IAppLogService
{
    Task<AppLogWriteResult> WriteAsync(
        AppLogEntry entry,
        CancellationToken cancellationToken);

    Task CloseAsync(CancellationToken cancellationToken);
}
