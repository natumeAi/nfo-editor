using LiveNfoEditor.Core.Models;
using LiveNfoEditor.Core.Parsing;

namespace LiveNfoEditor.Core.Tests;

public sealed class DayDateStateTests
{
    private readonly EpisodeFilenameParser parser = new();

    [Fact]
    public void ConsistentDatesExposeTheirSharedValueWithoutChangingEpisodes()
    {
        var date = new DateOnly(2025, 5, 1);
        EpisodeMetadata first = CreateEpisode("演唱会 DAY1 PART1.mkv", date);
        EpisodeMetadata second = CreateEpisode("演唱会 DAY1 PART2.mkv", date);

        DayDateState state = Assert.Single(CreateSession(first, second).DayGroups).DateState;

        Assert.Equal(DayDateValueKind.Consistent, state.LoadedValueKind);
        Assert.Equal(date, state.LoadedValue);
        Assert.Equal(DayDateValueKind.Consistent, state.CurrentValueKind);
        Assert.Equal(date, state.CurrentValue);
        Assert.Equal(DayDateEditKind.Unchanged, state.EditKind);
        Assert.False(state.HasChanges);
        Assert.False(state.HasUnresolvedMixedValue);
        Assert.Equal(date, first.AiredDate);
        Assert.Equal(date, second.AiredDate);
    }

    [Fact]
    public void EmptyDatesExposeAnEmptyUnchangedState()
    {
        EpisodeMetadata first = CreateEpisode("演唱会 DAY1 PART1.mkv", null);
        EpisodeMetadata second = CreateEpisode("演唱会 DAY1 PART2.mkv", null);

        DayDateState state = Assert.Single(CreateSession(first, second).DayGroups).DateState;

        Assert.Equal(DayDateValueKind.Empty, state.LoadedValueKind);
        Assert.Null(state.LoadedValue);
        Assert.Equal(DayDateValueKind.Empty, state.CurrentValueKind);
        Assert.Null(state.CurrentValue);
        Assert.Equal(DayDateEditKind.Unchanged, state.EditKind);
        Assert.False(state.HasChanges);
    }

    [Fact]
    public void DifferentDatesRemainMixedWithoutSelectingOrOverwritingAValue()
    {
        var firstDate = new DateOnly(2025, 5, 1);
        var secondDate = new DateOnly(2025, 5, 2);
        EpisodeMetadata first = CreateEpisode("演唱会 DAY1 PART1.mkv", firstDate);
        EpisodeMetadata second = CreateEpisode("演唱会 DAY1 PART2.mkv", secondDate);

        DayDateState state = Assert.Single(CreateSession(first, second).DayGroups).DateState;

        Assert.Equal(DayDateValueKind.Mixed, state.LoadedValueKind);
        Assert.Null(state.LoadedValue);
        Assert.Equal(DayDateValueKind.Mixed, state.CurrentValueKind);
        Assert.Null(state.CurrentValue);
        Assert.True(state.HasUnresolvedMixedValue);
        Assert.False(state.HasChanges);
        Assert.Equal(firstDate, first.AiredDate);
        Assert.Equal(secondDate, second.AiredDate);
    }

    [Fact]
    public void ADateAndAnEmptyDateAreAlsoMixed()
    {
        var date = new DateOnly(2025, 5, 1);
        EpisodeMetadata dated = CreateEpisode("演唱会 DAY1 PART1.mkv", date);
        EpisodeMetadata empty = CreateEpisode("演唱会 DAY1 PART2.mkv", null);

        DayDateState state = Assert.Single(CreateSession(dated, empty).DayGroups).DateState;

        Assert.Equal(DayDateValueKind.Mixed, state.LoadedValueKind);
        Assert.Equal(DayDateValueKind.Mixed, state.CurrentValueKind);
        Assert.Null(state.CurrentValue);
        Assert.False(state.HasChanges);
        Assert.Equal(date, dated.AiredDate);
        Assert.Null(empty.AiredDate);
    }

    [Fact]
    public void SettingAMixedFormatDayAppliesTheNewDateToEveryEpisode()
    {
        EpisodeMetadata first = CreateEpisode(
            "演唱会 DAY1 PART1.mkv",
            new DateOnly(2025, 5, 1));
        EpisodeMetadata second = CreateEpisode(
            "演唱会 DAY1 PART2.STRM",
            new DateOnly(2025, 5, 2));
        DayGroup group = Assert.Single(CreateSession(first, second).DayGroups);
        var newDate = new DateOnly(2025, 6, 1);

        group.SetAiredDate(newDate);

        Assert.All(group.Episodes, episode => Assert.Equal(newDate, episode.AiredDate));
        Assert.Equal(DayDateEditKind.Set, group.DateState.EditKind);
        Assert.Equal(DayDateValueKind.Consistent, group.DateState.CurrentValueKind);
        Assert.Equal(newDate, group.DateState.CurrentValue);
        Assert.True(group.DateState.HasChanges);
        Assert.False(group.DateState.HasUnresolvedMixedValue);
    }

    [Fact]
    public void ClearingAMixedDayRemovesTheDateFromEveryEpisode()
    {
        EpisodeMetadata first = CreateEpisode(
            "演唱会 DAY1 PART1.mkv",
            new DateOnly(2025, 5, 1));
        EpisodeMetadata second = CreateEpisode(
            "演唱会 DAY1 PART2.mkv",
            new DateOnly(2025, 5, 2));
        DayGroup group = Assert.Single(CreateSession(first, second).DayGroups);

        group.ClearAiredDate();

        Assert.All(group.Episodes, episode => Assert.Null(episode.AiredDate));
        Assert.Equal(DayDateEditKind.Cleared, group.DateState.EditKind);
        Assert.Equal(DayDateValueKind.Empty, group.DateState.CurrentValueKind);
        Assert.Null(group.DateState.CurrentValue);
        Assert.True(group.DateState.HasChanges);
        Assert.False(group.DateState.HasUnresolvedMixedValue);
    }

    [Fact]
    public void ResetRestoresEveryOriginalMixedDate()
    {
        var firstDate = new DateOnly(2025, 5, 1);
        EpisodeMetadata first = CreateEpisode("演唱会 DAY1 PART1.mkv", firstDate);
        EpisodeMetadata second = CreateEpisode("演唱会 DAY1 PART2.mkv", null);
        DayGroup group = Assert.Single(CreateSession(first, second).DayGroups);
        group.SetAiredDate(new DateOnly(2025, 6, 1));

        group.ResetAiredDate();

        Assert.Equal(firstDate, first.AiredDate);
        Assert.Null(second.AiredDate);
        Assert.Equal(DayDateEditKind.Unchanged, group.DateState.EditKind);
        Assert.Equal(DayDateValueKind.Mixed, group.DateState.CurrentValueKind);
        Assert.True(group.DateState.HasUnresolvedMixedValue);
        Assert.False(group.DateState.HasChanges);
    }

    [Fact]
    public void ExplicitNoOpEditsKeepTheirIntentWithoutCreatingChanges()
    {
        var date = new DateOnly(2025, 5, 1);
        EpisodeMetadata dated = CreateEpisode("演唱会 DAY1.mkv", date);
        EpisodeMetadata empty = CreateEpisode("演唱会 DAY2.mkv", null);
        ConcertEditSession session = CreateSession(dated, empty);

        session.DayGroups[0].SetAiredDate(date);
        session.DayGroups[1].ClearAiredDate();

        Assert.Equal(DayDateEditKind.Set, session.DayGroups[0].DateState.EditKind);
        Assert.False(session.DayGroups[0].DateState.HasChanges);
        Assert.Equal(DayDateEditKind.Cleared, session.DayGroups[1].DateState.EditKind);
        Assert.False(session.DayGroups[1].DateState.HasChanges);
    }

    [Fact]
    public void EditingOneDayDoesNotChangeOtherDaysOrUngroupedEpisodes()
    {
        var originalDate = new DateOnly(2025, 5, 1);
        var newDate = new DateOnly(2025, 6, 1);
        EpisodeMetadata dayOne = CreateEpisode("演唱会 DAY1.mkv", originalDate);
        EpisodeMetadata dayTwo = CreateEpisode("演唱会 DAY2.mkv", originalDate);
        EpisodeMetadata ungrouped = CreateEpisode("演唱会 特典.mkv", originalDate);
        ConcertEditSession session = CreateSession(ungrouped, dayTwo, dayOne);

        session.DayGroups[0].SetAiredDate(newDate);

        Assert.Equal(newDate, dayOne.AiredDate);
        Assert.Equal(originalDate, dayTwo.AiredDate);
        Assert.Equal(originalDate, ungrouped.AiredDate);
        ungrouped.SetUngroupedAiredDate(newDate);
        Assert.Equal(originalDate, dayTwo.AiredDate);
    }

    [Fact]
    public void GroupedEpisodeRejectsAnIndividualDateEdit()
    {
        EpisodeMetadata grouped = CreateEpisode("演唱会 DAY1.mkv", null);

        Assert.Throws<InvalidOperationException>(
            () => grouped.SetUngroupedAiredDate(new DateOnly(2025, 5, 1)));
    }

    private static ConcertEditSession CreateSession(params EpisodeMetadata[] episodes)
    {
        return new ConcertEditSession(@"X:\演唱会", new ShowMetadata("演唱会"), episodes);
    }

    private EpisodeMetadata CreateEpisode(string fileName, DateOnly? airedDate)
    {
        return new EpisodeMetadata(
            parser.Parse(fileName),
            Path.GetFileNameWithoutExtension(fileName),
            airedDate);
    }
}
