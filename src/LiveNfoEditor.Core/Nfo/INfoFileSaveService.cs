namespace LiveNfoEditor.Core.Nfo;

public interface INfoFileSaveService
{
    Task<NfoSaveResult> SaveAsync(
        NfoSaveRequest request,
        CancellationToken cancellationToken);
}
