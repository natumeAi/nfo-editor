namespace LiveNfoEditor.Infrastructure.Images;

internal sealed class SystemImageFileAccess : IImageFileAccess
{
    public Stream OpenRead(string filePath)
    {
        return new FileStream(
            filePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 4096,
            FileOptions.SequentialScan);
    }
}
