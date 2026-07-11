namespace LiveNfoEditor.Core.Nfo;

public sealed class EpisodeNfoUpdate
{
    public EpisodeNfoUpdate(
        NfoFieldEdit<string> title,
        NfoFieldEdit<DateOnly> airedDate,
        NfoFieldEdit<int> seasonNumber,
        NfoFieldEdit<int> episodeNumber,
        NfoFieldEdit<string>? plot = null)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(airedDate);
        ArgumentNullException.ThrowIfNull(seasonNumber);
        ArgumentNullException.ThrowIfNull(episodeNumber);

        Title = title;
        AiredDate = airedDate;
        SeasonNumber = seasonNumber;
        EpisodeNumber = episodeNumber;
        Plot = plot ?? NfoFieldEdit.Unchanged<string>();
    }

    public NfoFieldEdit<string> Title { get; }

    public NfoFieldEdit<DateOnly> AiredDate { get; }

    public NfoFieldEdit<int> SeasonNumber { get; }

    public NfoFieldEdit<int> EpisodeNumber { get; }

    public NfoFieldEdit<string> Plot { get; }
}
