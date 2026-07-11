namespace LiveNfoEditor.Core.Models;

public sealed class DayDateState
{
    private readonly EpisodeMetadata[] episodes;
    private readonly DateOnly?[] loadedDates;

    internal DayDateState(IEnumerable<EpisodeMetadata> episodes)
    {
        this.episodes = episodes.ToArray();
        loadedDates = this.episodes
            .Select(static episode => episode.AiredDate)
            .ToArray();

        (LoadedValueKind, LoadedValue) = Aggregate(loadedDates);
    }

    public DayDateValueKind LoadedValueKind { get; }

    public DateOnly? LoadedValue { get; }

    public DayDateEditKind EditKind { get; private set; }

    public DayDateValueKind CurrentValueKind => AggregateCurrent().ValueKind;

    public DateOnly? CurrentValue => AggregateCurrent().Value;

    public bool HasChanges
    {
        get
        {
            for (int index = 0; index < episodes.Length; index++)
            {
                if (episodes[index].AiredDate != loadedDates[index])
                {
                    return true;
                }
            }

            return false;
        }
    }

    public bool HasUnresolvedMixedValue => CurrentValueKind == DayDateValueKind.Mixed;

    internal void SetDate(DateOnly date)
    {
        foreach (EpisodeMetadata episode in episodes)
        {
            episode.SetDayGroupAiredDate(date);
        }

        EditKind = DayDateEditKind.Set;
    }

    internal void ClearDate()
    {
        foreach (EpisodeMetadata episode in episodes)
        {
            episode.SetDayGroupAiredDate(null);
        }

        EditKind = DayDateEditKind.Cleared;
    }

    internal void Reset()
    {
        for (int index = 0; index < episodes.Length; index++)
        {
            episodes[index].SetDayGroupAiredDate(loadedDates[index]);
        }

        EditKind = DayDateEditKind.Unchanged;
    }

    private (DayDateValueKind ValueKind, DateOnly? Value) AggregateCurrent()
    {
        DateOnly?[] currentDates = episodes
            .Select(static episode => episode.AiredDate)
            .ToArray();

        return Aggregate(currentDates);
    }

    private static (DayDateValueKind ValueKind, DateOnly? Value) Aggregate(
        DateOnly?[] dates)
    {
        DateOnly? first = dates[0];
        for (int index = 1; index < dates.Length; index++)
        {
            if (dates[index] != first)
            {
                return (DayDateValueKind.Mixed, null);
            }
        }

        return first.HasValue
            ? (DayDateValueKind.Consistent, first)
            : (DayDateValueKind.Empty, null);
    }
}
