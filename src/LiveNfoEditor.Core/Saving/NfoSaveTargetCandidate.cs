using LiveNfoEditor.Core.Nfo;

namespace LiveNfoEditor.Core.Saving;

public sealed class NfoSaveTargetCandidate
{
    public NfoSaveTargetCandidate(
        string targetFilePath,
        NfoDocumentChangeResult candidate,
        NfoFileSnapshot? initialSnapshot,
        NfoSaveConflictResolution conflictResolution =
            NfoSaveConflictResolution.CheckForConflict)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(targetFilePath);
        ArgumentNullException.ThrowIfNull(candidate);
        if (!Enum.IsDefined(conflictResolution))
        {
            throw new ArgumentOutOfRangeException(nameof(conflictResolution));
        }

        TargetFilePath = targetFilePath;
        Candidate = candidate;
        InitialSnapshot = initialSnapshot;
        ConflictResolution = conflictResolution;
    }

    public string TargetFilePath { get; }

    public NfoDocumentChangeResult Candidate { get; }

    public NfoFileSnapshot? InitialSnapshot { get; }

    public NfoSaveConflictResolution ConflictResolution { get; }
}
