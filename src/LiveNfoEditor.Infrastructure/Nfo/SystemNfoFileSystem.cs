using LiveNfoEditor.Core.Nfo;

namespace LiveNfoEditor.Infrastructure.Nfo;

public sealed class SystemNfoFileSystem : INfoFileSystem
{
    public async Task<byte[]?> ReadAllBytesAsync(
        string filePath,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

        try
        {
            return await File.ReadAllBytesAsync(
                filePath,
                cancellationToken).ConfigureAwait(false);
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
}
