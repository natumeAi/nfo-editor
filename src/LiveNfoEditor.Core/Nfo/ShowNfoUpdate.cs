namespace LiveNfoEditor.Core.Nfo;

public sealed class ShowNfoUpdate
{
    public ShowNfoUpdate(
        NfoFieldEdit<string> title,
        NfoFieldEdit<int> year,
        NfoFieldEdit<string> plot)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(year);
        ArgumentNullException.ThrowIfNull(plot);

        Title = title;
        Year = year;
        Plot = plot;
    }

    public NfoFieldEdit<string> Title { get; }

    public NfoFieldEdit<int> Year { get; }

    public NfoFieldEdit<string> Plot { get; }
}
