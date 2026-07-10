namespace LiveNfoEditor.Core.Nfo;

public sealed record NfoFileSnapshot
{
    private NfoFileSnapshot(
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

    public static NfoFileSnapshot Missing { get; } = new(
        exists: false,
        length: null,
        lastWriteTimeUtc: null,
        sha256Hash: null);

    public bool Exists { get; }

    public long? Length { get; }

    public DateTimeOffset? LastWriteTimeUtc { get; }

    public string? Sha256Hash { get; }

    public static NfoFileSnapshot CreateExisting(
        long length,
        DateTimeOffset lastWriteTimeUtc,
        string sha256Hash)
    {
        if (length < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(length),
                "An NFO file length cannot be negative.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(sha256Hash);
        if (sha256Hash.Length != 64
            || !sha256Hash.All(static character => Uri.IsHexDigit(character)))
        {
            throw new ArgumentException(
                "An NFO snapshot requires a SHA-256 hash in hexadecimal form.",
                nameof(sha256Hash));
        }

        return new NfoFileSnapshot(
            exists: true,
            length,
            lastWriteTimeUtc.ToUniversalTime(),
            sha256Hash.ToUpperInvariant());
    }
}
