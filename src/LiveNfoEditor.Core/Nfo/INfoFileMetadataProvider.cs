namespace LiveNfoEditor.Core.Nfo;

public interface INfoFileMetadataProvider
{
    Task<NfoFileMetadata?> GetMetadataAsync(
        string filePath,
        CancellationToken cancellationToken);
}
