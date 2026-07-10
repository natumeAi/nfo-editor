namespace LiveNfoEditor.Core.Scanning;

public interface IConcertFolderFileSystem
{
    ConcertFolderPathKind GetPathKind(string path);

    IEnumerable<string> EnumerateFileNames(
        string directoryPath,
        CancellationToken cancellationToken);
}
