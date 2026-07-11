namespace LiveNfoEditor.Core.Scanning;

public interface IConcertFolderScanner
{
    Task<ConcertFolderScanResult> ScanAsync(
        string concertDirectory,
        CancellationToken cancellationToken);
}
