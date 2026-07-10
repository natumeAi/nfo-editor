namespace LiveNfoEditor.Core.Images;

public interface IImageTemporaryFile : IAsyncDisposable
{
    Task CopyFromAsync(
        string sourceFilePath,
        CancellationToken cancellationToken);

    Task FlushAsync(CancellationToken cancellationToken);
}
