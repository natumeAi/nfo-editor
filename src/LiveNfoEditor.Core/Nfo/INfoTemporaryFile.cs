namespace LiveNfoEditor.Core.Nfo;

public interface INfoTemporaryFile : IAsyncDisposable
{
    Task WriteAsync(
        ReadOnlyMemory<byte> content,
        CancellationToken cancellationToken);

    Task FlushAsync(CancellationToken cancellationToken);
}
