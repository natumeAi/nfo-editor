using LiveNfoEditor.Core.Images;

namespace LiveNfoEditor.Infrastructure.Images;

public sealed class SystemImageFileWriteOperations : IImageFileWriteOperations
{
    internal const string TemporaryFilePrefix = ".live-nfo-editor-image-";

    public Task<IImageTemporaryFile> CreateTemporaryFileAsync(
        string temporaryFilePath,
        CancellationToken cancellationToken)
    {
        ValidateTemporaryPath(temporaryFilePath);
        return Task.Run<IImageTemporaryFile>(
            () => new SystemImageTemporaryFile(temporaryFilePath),
            cancellationToken);
    }

    public Task ReplaceFileAsync(
        string temporaryFilePath,
        string targetFilePath,
        CancellationToken cancellationToken)
    {
        ValidateCommitPaths(temporaryFilePath, targetFilePath);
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
        ValidateCommitPaths(temporaryFilePath, targetFilePath);
        return Task.Run(
            () => File.Move(temporaryFilePath, targetFilePath),
            cancellationToken);
    }

    public Task<bool> DeleteManagedFileAsync(
        string managedFilePath,
        CancellationToken cancellationToken)
    {
        ValidateManagedPath(managedFilePath);
        return Task.Run(
            () => DeleteManagedFile(managedFilePath),
            cancellationToken);
    }

    public Task DeleteTemporaryFileIfExistsAsync(
        string temporaryFilePath,
        CancellationToken cancellationToken)
    {
        ValidateTemporaryPath(temporaryFilePath);
        return Task.Run(
            () => DeleteTemporaryFileIfExists(temporaryFilePath),
            cancellationToken);
    }

    private static bool DeleteManagedFile(string managedFilePath)
    {
        if (!File.Exists(managedFilePath))
        {
            return false;
        }

        File.Delete(managedFilePath);
        return true;
    }

    private static void DeleteTemporaryFileIfExists(string temporaryFilePath)
    {
        try
        {
            File.Delete(temporaryFilePath);
        }
        catch (FileNotFoundException)
        {
        }
        catch (DirectoryNotFoundException)
        {
        }
    }

    private static void ValidateCommitPaths(
        string temporaryFilePath,
        string targetFilePath)
    {
        ValidateTemporaryPath(temporaryFilePath);
        ValidateCanonicalTargetPath(targetFilePath);
        string? temporaryDirectory = Path.GetDirectoryName(
            Path.GetFullPath(temporaryFilePath));
        string? targetDirectory = Path.GetDirectoryName(
            Path.GetFullPath(targetFilePath));
        if (temporaryDirectory is null
            || targetDirectory is null
            || !string.Equals(
                Path.TrimEndingDirectorySeparator(temporaryDirectory),
                Path.TrimEndingDirectorySeparator(targetDirectory),
                StringComparison.OrdinalIgnoreCase)
            || !string.Equals(
                Path.GetExtension(temporaryFilePath),
                Path.GetExtension(targetFilePath),
                StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException(
                "An image temporary file must be committed in its own directory and format.",
                nameof(targetFilePath));
        }
    }

    private static void ValidateTemporaryPath(string temporaryFilePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(temporaryFilePath);
        string fileName = Path.GetFileName(temporaryFilePath);
        if (!ImageManagedPathRules.IsApplicationTemporaryFileName(fileName))
        {
            throw new ArgumentException(
                "Only an application-owned JPEG or PNG temporary image can be modified.",
                nameof(temporaryFilePath));
        }
    }

    private static void ValidateManagedPath(string managedFilePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(managedFilePath);
        if (!ImageManagedPathRules.TryGetPurpose(
            Path.GetFileName(managedFilePath),
            out _)
            || ImageManagedPathRules.HasMediaExtension(managedFilePath))
        {
            throw new ArgumentException(
                "Only a managed canonical image can be modified.",
                nameof(managedFilePath));
        }
    }

    private static void ValidateCanonicalTargetPath(string targetFilePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(targetFilePath);
        if (!ImageManagedPathRules.IsCanonicalTargetFileName(
            Path.GetFileName(targetFilePath))
            || ImageManagedPathRules.HasMediaExtension(targetFilePath))
        {
            throw new ArgumentException(
                "Only a canonical JPEG or PNG image target can be committed.",
                nameof(targetFilePath));
        }
    }

    private sealed class SystemImageTemporaryFile : IImageTemporaryFile
    {
        private readonly FileStream targetStream;

        public SystemImageTemporaryFile(string temporaryFilePath)
        {
            targetStream = new FileStream(
                temporaryFilePath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 81920,
                FileOptions.Asynchronous | FileOptions.SequentialScan);
        }

        public async Task CopyFromAsync(
            string sourceFilePath,
            CancellationToken cancellationToken)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(sourceFilePath);
            if (ImageManagedPathRules.HasMediaExtension(sourceFilePath))
            {
                throw new ArgumentException(
                    "Media files cannot be used as image sources.",
                    nameof(sourceFilePath));
            }

            await using var sourceStream = new FileStream(
                sourceFilePath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read,
                bufferSize: 81920,
                FileOptions.Asynchronous | FileOptions.SequentialScan);
            await sourceStream.CopyToAsync(
                targetStream,
                cancellationToken).ConfigureAwait(false);
        }

        public async Task FlushAsync(CancellationToken cancellationToken)
        {
            await targetStream.FlushAsync(cancellationToken).ConfigureAwait(false);
            await Task.Run(
                () => targetStream.Flush(flushToDisk: true),
                cancellationToken).ConfigureAwait(false);
        }

        public ValueTask DisposeAsync()
        {
            return targetStream.DisposeAsync();
        }
    }
}
