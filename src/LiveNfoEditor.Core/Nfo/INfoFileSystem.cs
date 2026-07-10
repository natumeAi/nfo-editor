namespace LiveNfoEditor.Core.Nfo;

public interface INfoFileSystem
{
    Task<byte[]?> ReadAllBytesAsync(
        string filePath,
        CancellationToken cancellationToken);
}
