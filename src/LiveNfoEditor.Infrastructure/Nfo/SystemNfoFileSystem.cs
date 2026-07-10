using LiveNfoEditor.Core.Nfo;

namespace LiveNfoEditor.Infrastructure.Nfo;

public sealed class SystemNfoFileSystem : INfoFileSystem
{
    public async Task<NfoFileContent?> ReadFileAsync(
        string filePath,
        CancellationToken cancellationToken)
    {
        ValidateNfoPath(filePath);

        try
        {
            NfoFileMetadata? metadataBeforeRead = GetMetadata(filePath);
            if (metadataBeforeRead is null)
            {
                return null;
            }

            byte[] content = await File.ReadAllBytesAsync(
                filePath,
                cancellationToken).ConfigureAwait(false);
            NfoFileMetadata? metadataAfterRead = GetMetadata(filePath);
            if (metadataAfterRead is null)
            {
                return null;
            }

            if (metadataBeforeRead != metadataAfterRead
                || metadataAfterRead.Length != content.LongLength)
            {
                throw new IOException("The NFO file changed while it was being read.");
            }

            return new NfoFileContent(
                content,
                metadataAfterRead.LastWriteTimeUtc);
        }
        catch (FileNotFoundException)
        {
            return null;
        }
        catch (DirectoryNotFoundException)
        {
            return null;
        }
    }

    private static NfoFileMetadata? GetMetadata(string filePath)
    {
        var fileInfo = new FileInfo(filePath);
        fileInfo.Refresh();
        return fileInfo.Exists
            ? new NfoFileMetadata(fileInfo.Length, fileInfo.LastWriteTimeUtc)
            : null;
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
                "The NFO file system can only read an NFO file.",
                nameof(filePath));
        }
    }
}
