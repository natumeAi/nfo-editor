using LiveNfoEditor.Core.Scanning;

namespace LiveNfoEditor.Infrastructure.FileSystem;

public sealed class SystemConcertFolderFileSystem : IConcertFolderFileSystem
{
    public ConcertFolderPathKind GetPathKind(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        try
        {
            FileAttributes attributes = File.GetAttributes(path);
            return attributes.HasFlag(FileAttributes.Directory)
                ? ConcertFolderPathKind.Directory
                : ConcertFolderPathKind.NotDirectory;
        }
        catch (FileNotFoundException)
        {
            return ConcertFolderPathKind.Missing;
        }
        catch (DirectoryNotFoundException)
        {
            return ConcertFolderPathKind.Missing;
        }
    }

    public IEnumerable<string> EnumerateFileNames(
        string directoryPath,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directoryPath);

        cancellationToken.ThrowIfCancellationRequested();
        foreach (string filePath in Directory.EnumerateFiles(
            directoryPath,
            "*",
            SearchOption.TopDirectoryOnly))
        {
            cancellationToken.ThrowIfCancellationRequested();
            yield return Path.GetFileName(filePath);
        }
    }
}
