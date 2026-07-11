namespace LiveNfoEditor.Core.Images;

public sealed record ImageUnmanagedAssetNotice
{
    public ImageUnmanagedAssetNotice(string fileName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        if (fileName != Path.GetFileName(fileName))
        {
            throw new ArgumentException(
                "An unmanaged image notice stores only its file name.",
                nameof(fileName));
        }

        FileName = fileName;
    }

    public string FileName { get; }
}
