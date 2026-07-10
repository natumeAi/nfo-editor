using LiveNfoEditor.Core.Portability;

namespace LiveNfoEditor.Infrastructure.Portability;

internal sealed class SystemAppLogFileOperations : IAppLogFileOperations
{
    internal const int MaximumPortableArchiveIndex = 6;
    internal const string PortableLogFileName = "live-nfo-editor.log";
    internal const string TemporaryDiagnosticLogFileName =
        "live-nfo-editor-diagnostic.log";

    private const int BufferSize = 4096;
    private readonly IApplicationPathProvider pathProvider;
    private readonly IAppEnvironmentPaths environmentPaths;

    public SystemAppLogFileOperations(
        IApplicationPathProvider pathProvider,
        IAppEnvironmentPaths environmentPaths)
    {
        this.pathProvider = pathProvider
            ?? throw new ArgumentNullException(nameof(pathProvider));
        this.environmentPaths = environmentPaths
            ?? throw new ArgumentNullException(nameof(environmentPaths));
    }

    public Task EnsureDirectoryAsync(
        AppLogStorageMode storageMode,
        CancellationToken cancellationToken)
    {
        string directoryPath = GetDirectoryPath(storageMode);
        return Task.Run(
            () => Directory.CreateDirectory(directoryPath),
            cancellationToken);
    }

    public Task<long?> GetLengthAsync(
        AppLogStorageMode storageMode,
        int archiveIndex,
        CancellationToken cancellationToken)
    {
        string filePath = GetFilePath(storageMode, archiveIndex);
        return Task.Run(
            () => GetLengthOrMissing(filePath),
            cancellationToken);
    }

    public Task<IAppLogFile> OpenFileAsync(
        AppLogStorageMode storageMode,
        int archiveIndex,
        AppLogFileOpenMode openMode,
        CancellationToken cancellationToken)
    {
        if (archiveIndex != 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(archiveIndex),
                "Only the current application log can be opened for writing.");
        }

        string filePath = GetFilePath(storageMode, archiveIndex);
        FileMode fileMode = openMode switch
        {
            AppLogFileOpenMode.AppendOrCreate => FileMode.Append,
            AppLogFileOpenMode.CreateOrOverwrite => FileMode.Create,
            _ => throw new ArgumentOutOfRangeException(nameof(openMode)),
        };

        return Task.Run<IAppLogFile>(
            () => new SystemAppLogFile(filePath, fileMode),
            cancellationToken);
    }

    public Task MoveFileAsync(
        AppLogStorageMode storageMode,
        int sourceArchiveIndex,
        int destinationArchiveIndex,
        CancellationToken cancellationToken)
    {
        ValidateMoveIndexes(
            storageMode,
            sourceArchiveIndex,
            destinationArchiveIndex);
        string sourcePath = GetFilePath(storageMode, sourceArchiveIndex);
        string destinationPath = GetFilePath(storageMode, destinationArchiveIndex);
        return Task.Run(
            () => MoveFileIfExists(sourcePath, destinationPath),
            cancellationToken);
    }

    public Task DeleteFileIfExistsAsync(
        AppLogStorageMode storageMode,
        int archiveIndex,
        CancellationToken cancellationToken)
    {
        string filePath = GetFilePath(storageMode, archiveIndex);
        return Task.Run(
            () => DeleteFileIfExists(filePath),
            cancellationToken);
    }

    private static long? GetLengthOrMissing(string filePath)
    {
        try
        {
            var file = new FileInfo(filePath);
            return file.Exists ? file.Length : null;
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

    private static void MoveFileIfExists(
        string sourcePath,
        string destinationPath)
    {
        try
        {
            File.Move(sourcePath, destinationPath, overwrite: true);
        }
        catch (FileNotFoundException)
        {
        }
        catch (DirectoryNotFoundException) when (!File.Exists(sourcePath))
        {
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

    private static void ValidateMoveIndexes(
        AppLogStorageMode storageMode,
        int sourceArchiveIndex,
        int destinationArchiveIndex)
    {
        if (storageMode != AppLogStorageMode.PortableData)
        {
            throw new ArgumentOutOfRangeException(
                nameof(storageMode),
                "Temporary diagnostics do not have archive files.");
        }

        if (sourceArchiveIndex < 0
            || sourceArchiveIndex >= MaximumPortableArchiveIndex)
        {
            throw new ArgumentOutOfRangeException(nameof(sourceArchiveIndex));
        }

        if (destinationArchiveIndex != sourceArchiveIndex + 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(destinationArchiveIndex),
                "A log can only move to its next fixed archive position.");
        }
    }

    private string GetFilePath(
        AppLogStorageMode storageMode,
        int archiveIndex)
    {
        string directoryPath = GetDirectoryPath(storageMode);
        string fileName = storageMode switch
        {
            AppLogStorageMode.PortableData => GetPortableFileName(archiveIndex),
            AppLogStorageMode.TemporaryDiagnostic when archiveIndex == 0 =>
                TemporaryDiagnosticLogFileName,
            AppLogStorageMode.TemporaryDiagnostic =>
                throw new ArgumentOutOfRangeException(
                    nameof(archiveIndex),
                    "Temporary diagnostics have no archive files."),
            _ => throw new ArgumentOutOfRangeException(nameof(storageMode)),
        };
        string filePath = Path.GetFullPath(Path.Combine(directoryPath, fileName));
        ValidateDirectChild(directoryPath, filePath);
        return filePath;
    }

    private string GetDirectoryPath(AppLogStorageMode storageMode)
    {
        string temporaryDirectory = environmentPaths.TemporaryDirectory;
        if (storageMode == AppLogStorageMode.TemporaryDiagnostic
            && (string.IsNullOrWhiteSpace(temporaryDirectory)
                || !Path.IsPathFullyQualified(temporaryDirectory)))
        {
            throw new InvalidOperationException(
                "The system temporary directory must be an absolute path.");
        }

        string directoryPath = storageMode switch
        {
            AppLogStorageMode.PortableData => GetPortableDirectoryPath(),
            AppLogStorageMode.TemporaryDiagnostic => Path.Combine(
                temporaryDirectory,
                "LiveNfoEditor",
                "Logs"),
            _ => throw new ArgumentOutOfRangeException(nameof(storageMode)),
        };
        return Path.GetFullPath(directoryPath);
    }

    private string GetPortableDirectoryPath()
    {
        string actualPath = Path.GetFullPath(
            pathProvider.GetPaths().LogsDirectory);
        string expectedPath = Path.GetFullPath(Path.Combine(
            environmentPaths.ApplicationBaseDirectory,
            "Data",
            "Logs"));
        if (!string.Equals(
            Path.TrimEndingDirectorySeparator(actualPath),
            Path.TrimEndingDirectorySeparator(expectedPath),
            StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "The portable log directory is outside the fixed application Data directory.");
        }

        return actualPath;
    }

    private static string GetPortableFileName(int archiveIndex)
    {
        return archiveIndex switch
        {
            0 => PortableLogFileName,
            >= 1 and <= MaximumPortableArchiveIndex =>
                $"live-nfo-editor.{archiveIndex}.log",
            _ => throw new ArgumentOutOfRangeException(nameof(archiveIndex)),
        };
    }

    private static void ValidateDirectChild(
        string directoryPath,
        string filePath)
    {
        string? parentPath = Path.GetDirectoryName(filePath);
        if (parentPath is null
            || !string.Equals(
                Path.TrimEndingDirectorySeparator(directoryPath),
                Path.TrimEndingDirectorySeparator(parentPath),
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "An application log must remain directly inside its fixed log directory.");
        }
    }

    private sealed class SystemAppLogFile : IAppLogFile
    {
        private readonly FileStream stream;

        public SystemAppLogFile(string filePath, FileMode fileMode)
        {
            stream = new FileStream(
                filePath,
                fileMode,
                FileAccess.Write,
                FileShare.Read,
                BufferSize,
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
