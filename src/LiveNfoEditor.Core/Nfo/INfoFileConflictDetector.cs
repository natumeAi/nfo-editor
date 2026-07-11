namespace LiveNfoEditor.Core.Nfo;

public interface INfoFileConflictDetector
{
    Task<NfoFileConflictResult> CheckAsync(
        string nfoFilePath,
        NfoFileSnapshot expectedSnapshot,
        CancellationToken cancellationToken);
}
