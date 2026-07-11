namespace LiveNfoEditor.Core.Nfo;

public interface INfoRebuildService
{
    Task<NfoSaveResult> RebuildShowAsync(
        string concertRootPath,
        string targetFilePath,
        ShowNfoMetadata metadata,
        NfoFileSnapshot expectedSnapshot,
        NfoSaveConflictResolution conflictResolution,
        CancellationToken cancellationToken);

    Task<NfoSaveResult> RebuildEpisodeAsync(
        string concertRootPath,
        string targetFilePath,
        EpisodeNfoMetadata metadata,
        NfoFileSnapshot expectedSnapshot,
        NfoSaveConflictResolution conflictResolution,
        CancellationToken cancellationToken);
}
