namespace LiveNfoEditor.Infrastructure.Portability;

internal interface ISettingsStorageBoundary
{
    Task<byte[]?> ReadSettingsAsync(CancellationToken cancellationToken);

    Task EnsureDataDirectoryAsync(CancellationToken cancellationToken);

    Task<bool> SettingsFileExistsAsync(CancellationToken cancellationToken);

    Task<ISettingsTemporaryFile> CreateTemporaryFileAsync(
        CancellationToken cancellationToken);
}

internal interface ISettingsTemporaryFile : IAsyncDisposable
{
    Task WriteAsync(
        ReadOnlyMemory<byte> content,
        CancellationToken cancellationToken);

    Task FlushAsync(CancellationToken cancellationToken);

    ValueTask CloseAsync();

    Task ReplaceTargetAsync(CancellationToken cancellationToken);

    Task MoveToTargetAsync(CancellationToken cancellationToken);

    Task DeleteIfExistsAsync(CancellationToken cancellationToken);
}
