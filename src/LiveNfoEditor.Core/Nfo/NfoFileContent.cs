namespace LiveNfoEditor.Core.Nfo;

public sealed class NfoFileContent
{
    private readonly byte[] content;

    public NfoFileContent(
        ReadOnlyMemory<byte> content,
        DateTimeOffset lastWriteTimeUtc)
    {
        this.content = content.ToArray();
        LastWriteTimeUtc = lastWriteTimeUtc.ToUniversalTime();
    }

    public ReadOnlyMemory<byte> Content => content;

    public long Length => content.LongLength;

    public DateTimeOffset LastWriteTimeUtc { get; }
}
