namespace LiveNfoEditor.Core.Nfo;

public interface INfoFileSystem
{
    Task<NfoFileContent?> ReadFileAsync(
        string filePath,
        CancellationToken cancellationToken);
}
