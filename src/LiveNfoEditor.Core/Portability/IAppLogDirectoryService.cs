namespace LiveNfoEditor.Core.Portability;

public interface IAppLogDirectoryService
{
    Task<AppLogDirectoryOpenResult> OpenAsync(
        CancellationToken cancellationToken);
}
