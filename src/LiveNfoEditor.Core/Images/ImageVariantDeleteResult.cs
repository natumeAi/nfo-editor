namespace LiveNfoEditor.Core.Images;

public sealed record ImageVariantDeleteResult
{
    public ImageVariantDeleteResult(
        string fileName,
        ImageVariantDeleteStatus status)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        if (fileName != Path.GetFileName(fileName))
        {
            throw new ArgumentException(
                "A variant result can expose only a file name.",
                nameof(fileName));
        }

        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status));
        }

        FileName = fileName;
        Status = status;
    }

    public string FileName { get; }

    public ImageVariantDeleteStatus Status { get; }
}
