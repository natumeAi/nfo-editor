using LiveNfoEditor.Core.Models;

namespace LiveNfoEditor.Core.Scanning;

public sealed record ScannedEpisodeFile
{
    public ScannedEpisodeFile(
        EpisodeMetadata episode,
        string mediaFilePath,
        string nfoFilePath)
    {
        ArgumentNullException.ThrowIfNull(episode);
        ArgumentException.ThrowIfNullOrWhiteSpace(mediaFilePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(nfoFilePath);

        Episode = episode;
        MediaFilePath = mediaFilePath;
        NfoFilePath = nfoFilePath;
    }

    public EpisodeMetadata Episode { get; }

    public string MediaFilePath { get; }

    public string NfoFilePath { get; }
}
