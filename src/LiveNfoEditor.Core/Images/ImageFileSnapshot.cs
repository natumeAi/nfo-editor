namespace LiveNfoEditor.Core.Images;

public sealed record ImageFileSnapshot
{
    private ImageFileSnapshot(
        bool exists,
        long? length,
        DateTimeOffset? lastWriteTimeUtc,
        string? sha256Hash)
    {
        Exists = exists;
        Length = length;
        LastWriteTimeUtc = lastWriteTimeUtc;
        Sha256Hash = sha256Hash;
    }

    public static ImageFileSnapshot Missing { get; } = new(
        exists: false,
        length: null,
        lastWriteTimeUtc: null,
        sha256Hash: null);

    public bool Exists { get; }

    public long? Length { get; }

    public DateTimeOffset? LastWriteTimeUtc { get; }

    public string? Sha256Hash { get; }

    public static ImageFileSnapshot CreateExisting(
        long length,
        DateTimeOffset lastWriteTimeUtc,
        string sha256Hash)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        ArgumentException.ThrowIfNullOrWhiteSpace(sha256Hash);
        if (sha256Hash.Length != 64
            || !sha256Hash.All(static character => Uri.IsHexDigit(character)))
        {
            throw new ArgumentException(
                "An image snapshot requires a SHA-256 hash in hexadecimal form.",
                nameof(sha256Hash));
        }

        return new ImageFileSnapshot(
            exists: true,
            length,
            lastWriteTimeUtc.ToUniversalTime(),
            sha256Hash.ToUpperInvariant());
    }
}
