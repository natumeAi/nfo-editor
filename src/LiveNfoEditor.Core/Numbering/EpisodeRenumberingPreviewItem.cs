using LiveNfoEditor.Core.Models;

namespace LiveNfoEditor.Core.Numbering;

public sealed class EpisodeRenumberingPreviewItem
{
    internal EpisodeRenumberingPreviewItem(
        EpisodeMetadata episode,
        int? currentSeasonNumber,
        int? currentEpisodeNumber,
        int proposedSeasonNumber,
        int proposedEpisodeNumber)
    {
        Episode = episode;
        VideoFileName = episode.VideoFileName;
        CurrentSeasonNumber = currentSeasonNumber;
        CurrentEpisodeNumber = currentEpisodeNumber;
        ProposedSeasonNumber = proposedSeasonNumber;
        ProposedEpisodeNumber = proposedEpisodeNumber;
    }

    internal EpisodeMetadata Episode { get; }

    public string VideoFileName { get; }

    public int? CurrentSeasonNumber { get; }

    public int? CurrentEpisodeNumber { get; }

    public int ProposedSeasonNumber { get; }

    public int ProposedEpisodeNumber { get; }

    public bool WillChange =>
        CurrentSeasonNumber != ProposedSeasonNumber ||
        CurrentEpisodeNumber != ProposedEpisodeNumber;
}
