using LiveNfoEditor.Core.Portability;

namespace LiveNfoEditor.Infrastructure.Portability;

internal sealed class SystemSettingsStorageBoundary : ISettingsStorageBoundary
{
    private const string TemporaryFilePrefix = ".live-nfo-editor-settings-";
    private readonly IApplicationPathProvider pathProvider;

    public SystemSettingsStorageBoundary(IApplicationPathProvider pathProvider)
    {
        this.pathProvider = pathProvider
            ?? throw new ArgumentNullException(nameof(pathProvider));
    }

    public async Task<byte[]?> ReadSettingsAsync(
        CancellationToken cancellationToken)
    {
        string settingsFilePath = GetPaths().SettingsFilePath;
        try
        {
            return await File.ReadAllBytesAsync(settingsFilePath, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (FileNotFoundException)
        {
            return null;
        }
        catch (DirectoryNotFoundException)
        {
            return null;
        }
    }

    public Task EnsureDataDirectoryAsync(CancellationToken cancellationToken)
    {
        string dataDirectory = GetPaths().DataDirectory;
        return Task.Run(
            () => Directory.CreateDirectory(dataDirectory),
            cancellationToken);
    }

    public Task<bool> SettingsFileExistsAsync(
        CancellationToken cancellationToken)
    {
        string settingsFilePath = GetPaths().SettingsFilePath;
        return Task.Run(
            () => SettingsFileExists(settingsFilePath),
            cancellationToken);
    }

    public Task<ISettingsTemporaryFile> CreateTemporaryFileAsync(
        CancellationToken cancellationToken)
    {
        PortableDataPaths paths = GetPaths();
        string temporaryFilePath = Path.GetFullPath(Path.Combine(
            paths.DataDirectory,
            $"{TemporaryFilePrefix}{Guid.NewGuid():N}.tmp"));
        ValidateManagedPaths(paths, temporaryFilePath);

        return Task.Run<ISettingsTemporaryFile>(
            () => new SystemSettingsTemporaryFile(
                temporaryFilePath,
                paths.SettingsFilePath),
            cancellationToken);
    }

    private PortableDataPaths GetPaths()
    {
        return pathProvider.GetPaths();
    }

    private static bool SettingsFileExists(string settingsFilePath)
    {
        try
        {
            FileAttributes attributes = File.GetAttributes(settingsFilePath);
            return (attributes & FileAttributes.Directory) == 0;
        }
        catch (FileNotFoundException)
        {
            return false;
        }
        catch (DirectoryNotFoundException)
        {
            return false;
        }
    }

    private static void ValidateManagedPaths(
        PortableDataPaths paths,
        string temporaryFilePath)
    {
        string? temporaryDirectory = Path.GetDirectoryName(temporaryFilePath);
        string fileName = Path.GetFileName(temporaryFilePath);
        if (!string.Equals(
                temporaryDirectory,
                paths.DataDirectory,
                StringComparison.OrdinalIgnoreCase)
            || !fileName.StartsWith(TemporaryFilePrefix, StringComparison.Ordinal)
            || !string.Equals(
                Path.GetExtension(fileName),
                ".tmp",
                StringComparison.OrdinalIgnoreCase)
            || !string.Equals(
                Path.GetFileName(paths.SettingsFilePath),
                "settings.json",
                StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "The settings path provider returned an unmanaged path.");
        }
    }

    private sealed class SystemSettingsTemporaryFile : ISettingsTemporaryFile
    {
        private readonly string temporaryFilePath;
        private readonly string targetFilePath;
        private FileStream? stream;

        public SystemSettingsTemporaryFile(
            string temporaryFilePath,
            string targetFilePath)
        {
            this.temporaryFilePath = temporaryFilePath;
            this.targetFilePath = targetFilePath;
            stream = new FileStream(
                temporaryFilePath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 4096,
                FileOptions.Asynchronous | FileOptions.SequentialScan);
        }

        public async Task WriteAsync(
            ReadOnlyMemory<byte> content,
            CancellationToken cancellationToken)
        {
            FileStream currentStream = GetOpenStream();
            await currentStream.WriteAsync(content, cancellationToken)
                .ConfigureAwait(false);
        }

        public async Task FlushAsync(CancellationToken cancellationToken)
        {
            FileStream currentStream = GetOpenStream();
            await currentStream.FlushAsync(cancellationToken).ConfigureAwait(false);
            await Task.Run(
                () => currentStream.Flush(flushToDisk: true),
                cancellationToken).ConfigureAwait(false);
        }

        public async ValueTask CloseAsync()
        {
            FileStream? currentStream = Interlocked.Exchange(ref stream, null);
            if (currentStream is not null)
            {
                await currentStream.DisposeAsync().ConfigureAwait(false);
            }
        }

        public Task ReplaceTargetAsync(CancellationToken cancellationToken)
        {
            EnsureClosed();
            return Task.Run(
                () => File.Replace(
                    temporaryFilePath,
                    targetFilePath,
                    destinationBackupFileName: null),
                cancellationToken);
        }

        public Task MoveToTargetAsync(CancellationToken cancellationToken)
        {
            EnsureClosed();
            return Task.Run(
                () => File.Move(
                    temporaryFilePath,
                    targetFilePath,
                    overwrite: false),
                cancellationToken);
        }

        public Task DeleteIfExistsAsync(CancellationToken cancellationToken)
        {
            EnsureClosed();
            return Task.Run(
                () => DeleteIfExists(temporaryFilePath),
                cancellationToken);
        }

        public ValueTask DisposeAsync()
        {
            return CloseAsync();
        }

        private FileStream GetOpenStream()
        {
            return stream ?? throw new InvalidOperationException(
                "The settings temporary file is already closed.");
        }

        private void EnsureClosed()
        {
            if (stream is not null)
            {
                throw new InvalidOperationException(
                    "The settings temporary file must be closed before commit.");
            }
        }

        private static void DeleteIfExists(string filePath)
        {
            try
            {
                File.Delete(filePath);
            }
            catch (FileNotFoundException)
            {
            }
            catch (DirectoryNotFoundException)
            {
            }
        }
    }
}
