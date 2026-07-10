using LiveNfoEditor.Core.Parsing;

namespace LiveNfoEditor.Core.Models;

public sealed class DayGroup
{
    public DayGroup(int dayNumber, IEnumerable<EpisodeMetadata> episodes)
    {
        ArgumentNullException.ThrowIfNull(episodes);

        EpisodeMetadata[] episodeSnapshot = episodes.ToArray();
        if (episodeSnapshot.Length == 0)
        {
            throw new ArgumentException("A DAY group must contain at least one episode.", nameof(episodes));
        }

        if (episodeSnapshot.Any(episode => episode.FilenameInfo.DayNumber != dayNumber))
        {
            throw new ArgumentException(
                "Every episode in a DAY group must have the group's DAY number.",
                nameof(episodes));
        }

        DayNumber = dayNumber;
        Episodes = Array.AsReadOnly(
            episodeSnapshot
                .OrderBy(
                    static episode => episode.FilenameInfo,
                    GroupedEpisodeFilenameComparer.Instance)
                .ToArray());
        DateState = new DayDateState(Episodes);
    }

    public int DayNumber { get; }

    public IReadOnlyList<EpisodeMetadata> Episodes { get; }

    public DayDateState DateState { get; }

    public void SetAiredDate(DateOnly date)
    {
        DateState.SetDate(date);
    }

    public void ClearAiredDate()
    {
        DateState.ClearDate();
    }

    public void ResetAiredDate()
    {
        DateState.Reset();
    }
}
