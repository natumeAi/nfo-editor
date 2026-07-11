using System.Collections.ObjectModel;
using LiveNfoEditor.Core.Models;

namespace LiveNfoEditor.Core.Scanning;

public sealed class ConcertFolderScanResult
{
    private ConcertFolderScanResult(
        ConcertFolderScanStatus status,
        ConcertEditSession? session,
        IReadOnlyList<ScannedEpisodeFile> episodeFiles)
    {
        Status = status;
        Session = session;
        EpisodeFiles = episodeFiles;
    }

    public ConcertFolderScanStatus Status { get; }

    public bool IsSuccess => Status == ConcertFolderScanStatus.Success;

    public ConcertEditSession? Session { get; }

    public IReadOnlyList<ScannedEpisodeFile> EpisodeFiles { get; }

    public static ConcertFolderScanResult CreateSuccess(
        ConcertEditSession session,
        IEnumerable<ScannedEpisodeFile> episodeFiles)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(episodeFiles);

        ScannedEpisodeFile[] episodeFileSnapshot = episodeFiles.ToArray();
        if (!session.Episodes.SequenceEqual(
            episodeFileSnapshot.Select(static item => item.Episode)))
        {
            throw new ArgumentException(
                "Scanned episode files must match the edit session's episode order.",
                nameof(episodeFiles));
        }

        return new ConcertFolderScanResult(
            ConcertFolderScanStatus.Success,
            session,
            Array.AsReadOnly(episodeFileSnapshot));
    }

    public static ConcertFolderScanResult CreateFailure(ConcertFolderScanStatus status)
    {
        if (status == ConcertFolderScanStatus.Success)
        {
            throw new ArgumentException(
                "A failure result cannot use the success status.",
                nameof(status));
        }

        return new ConcertFolderScanResult(
            status,
            session: null,
            ReadOnlyCollection<ScannedEpisodeFile>.Empty);
    }
}
