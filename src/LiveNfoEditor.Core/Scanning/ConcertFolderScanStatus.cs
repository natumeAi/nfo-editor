namespace LiveNfoEditor.Core.Scanning;

public enum ConcertFolderScanStatus
{
    Success,
    DirectoryNotFound,
    PathIsNotDirectory,
    DirectoryAccessFailed,
    Canceled,
}
