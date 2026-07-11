namespace LiveNfoEditor.Core.Nfo;

public sealed record NfoFileMetadata
{
    public NfoFileMetadata(long length, DateTimeOffset lastWriteTimeUtc)
    {
        if (length < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(length),
                "An NFO file length cannot be negative.");
        }

        Length = length;
        LastWriteTimeUtc = lastWriteTimeUtc.ToUniversalTime();
    }

    public long Length { get; }

    public DateTimeOffset LastWriteTimeUtc { get; }
}
