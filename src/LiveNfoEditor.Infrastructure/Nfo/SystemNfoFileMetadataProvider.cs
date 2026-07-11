using LiveNfoEditor.Core.Nfo;

namespace LiveNfoEditor.Infrastructure.Nfo;

public sealed class SystemNfoFileMetadataProvider : INfoFileMetadataProvider
{
    public Task<NfoFileMetadata?> GetMetadataAsync(
        string filePath,
        CancellationToken cancellationToken)
    {
        ValidateNfoPath(filePath);

        return Task.Run<NfoFileMetadata?>(
            () => GetMetadata(filePath, cancellationToken),
            CancellationToken.None);
    }

    private static NfoFileMetadata? GetMetadata(
        string filePath,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var fileInfo = new FileInfo(filePath);
        fileInfo.Refresh();
        if (!fileInfo.Exists)
        {
            return null;
        }

        return new NfoFileMetadata(
            fileInfo.Length,
            fileInfo.LastWriteTimeUtc);
    }

    private static void ValidateNfoPath(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        if (!string.Equals(
            Path.GetExtension(filePath),
            ".nfo",
            StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException(
                "NFO metadata can only be read for an NFO file.",
                nameof(filePath));
        }
    }
}
