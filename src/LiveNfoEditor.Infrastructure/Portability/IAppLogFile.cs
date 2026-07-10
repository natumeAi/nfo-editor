namespace LiveNfoEditor.Infrastructure.Portability;

internal interface IAppLogFile : IAsyncDisposable
{
    Task WriteAsync(
        ReadOnlyMemory<byte> content,
        CancellationToken cancellationToken);

    Task FlushAsync(CancellationToken cancellationToken);
}
