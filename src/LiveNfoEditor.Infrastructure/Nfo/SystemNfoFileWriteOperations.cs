using LiveNfoEditor.Core.Nfo;

namespace LiveNfoEditor.Infrastructure.Nfo;

public sealed class SystemNfoFileWriteOperations : INfoFileWriteOperations
{
    private const string TemporaryFilePrefix = ".live-nfo-editor-";

    public Task<INfoTemporaryFile> CreateTemporaryFileAsync(
        string temporaryFilePath,
        CancellationToken cancellationToken)
    {
        ValidateTemporaryPath(temporaryFilePath);

        return Task.Run<INfoTemporaryFile>(
            () => new SystemNfoTemporaryFile(temporaryFilePath),
            cancellationToken);
    }

    public Task ReplaceFileAsync(
        string temporaryFilePath,
        string targetFilePath,
        CancellationToken cancellationToken)
    {
        ValidatePaths(temporaryFilePath, targetFilePath);
        return Task.Run(
            () => File.Replace(
                temporaryFilePath,
                targetFilePath,
                destinationBackupFileName: null),
            cancellationToken);
    }

    public Task MoveFileAsync(
        string temporaryFilePath,
        string targetFilePath,
        CancellationToken cancellationToken)
    {
        ValidatePaths(temporaryFilePath, targetFilePath);
        return Task.Run(
            () => File.Move(temporaryFilePath, targetFilePath),
            cancellationToken);
    }

    public Task DeleteFileIfExistsAsync(
        string filePath,
        CancellationToken cancellationToken)
    {
        ValidateTemporaryPath(filePath);
        return Task.Run(
            () => DeleteFileIfExists(filePath),
            cancellationToken);
    }

    private static void ValidatePaths(
        string temporaryFilePath,
        string targetFilePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(temporaryFilePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(targetFilePath);
        ValidateTemporaryPath(temporaryFilePath);
        if (!string.Equals(
            Path.GetExtension(targetFilePath),
            ".nfo",
            StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException(
                "A temporary NFO file can only be committed to an NFO target.",
                nameof(targetFilePath));
        }

        string? temporaryDirectory = Path.GetDirectoryName(
            Path.GetFullPath(temporaryFilePath));
        string? targetDirectory = Path.GetDirectoryName(
            Path.GetFullPath(targetFilePath));
        if (temporaryDirectory is null
            || targetDirectory is null
            || !string.Equals(
                Path.TrimEndingDirectorySeparator(temporaryDirectory),
                Path.TrimEndingDirectorySeparator(targetDirectory),
                StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException(
                "A temporary NFO file must be committed within its own directory.",
                nameof(targetFilePath));
        }
    }

    private static void ValidateTemporaryPath(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        string fileName = Path.GetFileName(filePath);
        if (!fileName.StartsWith(TemporaryFilePrefix, StringComparison.Ordinal)
            || !string.Equals(
                Path.GetExtension(fileName),
                ".tmp",
                StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException(
                "Only an application-owned temporary NFO file can be modified.",
                nameof(filePath));
        }
    }

    private static void DeleteFileIfExists(string filePath)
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

    private sealed class SystemNfoTemporaryFile : INfoTemporaryFile
    {
        private readonly FileStream stream;

        public SystemNfoTemporaryFile(string filePath)
        {
            stream = new FileStream(
                filePath,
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
            await stream.WriteAsync(content, cancellationToken).ConfigureAwait(false);
        }

        public async Task FlushAsync(CancellationToken cancellationToken)
        {
            await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
            await Task.Run(
                () => stream.Flush(flushToDisk: true),
                cancellationToken).ConfigureAwait(false);
        }

        public ValueTask DisposeAsync()
        {
            return stream.DisposeAsync();
        }
    }
}
