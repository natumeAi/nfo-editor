namespace LiveNfoEditor.Core.Nfo;

public sealed class NfoSaveRequest
{
    public NfoSaveRequest(
        string concertRootPath,
        string targetFilePath,
        NfoDocumentKind documentKind,
        NfoDocumentChangeResult candidate,
        NfoFileSnapshot expectedSnapshot,
        NfoSaveConflictResolution conflictResolution =
            NfoSaveConflictResolution.CheckForConflict)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(concertRootPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(targetFilePath);
        ArgumentNullException.ThrowIfNull(candidate);
        ArgumentNullException.ThrowIfNull(expectedSnapshot);

        if (!Enum.IsDefined(documentKind))
        {
            throw new ArgumentOutOfRangeException(nameof(documentKind));
        }

        if (!Enum.IsDefined(conflictResolution))
        {
            throw new ArgumentOutOfRangeException(nameof(conflictResolution));
        }

        ConcertRootPath = concertRootPath;
        TargetFilePath = targetFilePath;
        DocumentKind = documentKind;
        Candidate = candidate;
        ExpectedSnapshot = expectedSnapshot;
        ConflictResolution = conflictResolution;
    }

    public string ConcertRootPath { get; }

    public string TargetFilePath { get; }

    public NfoDocumentKind DocumentKind { get; }

    public NfoDocumentChangeResult Candidate { get; }

    public NfoFileSnapshot ExpectedSnapshot { get; }

    public NfoSaveConflictResolution ConflictResolution { get; }
}
