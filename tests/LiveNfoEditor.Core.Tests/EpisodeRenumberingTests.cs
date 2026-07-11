using LiveNfoEditor.Core.Models;
using LiveNfoEditor.Core.Numbering;
using LiveNfoEditor.Core.Parsing;

namespace LiveNfoEditor.Core.Tests;

public sealed class EpisodeRenumberingTests
{
    private readonly EpisodeFilenameParser parser = new();
    private readonly EpisodeNumberingService service = new();

    [Fact]
    public void PreviewUsesDayGroupsBeforeNaturallySortedUngroupedEpisodes()
    {
        EpisodeMetadata extraTen = CreateEpisode("演唱会 特典10.mkv", null, null);
        EpisodeMetadata dayTwo = CreateEpisode("演唱会 DAY2.mkv", 2, 8);
        EpisodeMetadata extraTwo = CreateEpisode("演唱会 特典2.mkv", 3, 4);
        EpisodeMetadata dayOne = CreateEpisode("演唱会 DAY1.mkv", 1, 1);
        ConcertEditSession session = CreateSession(extraTen, dayTwo, extraTwo, dayOne);

        EpisodeRenumberingPreview preview = service.CreateRenumberingPreview(session);

        Assert.Equal(
            [
                dayOne.VideoFileName,
                dayTwo.VideoFileName,
                extraTwo.VideoFileName,
                extraTen.VideoFileName,
            ],
            preview.Items.Select(item => item.VideoFileName));
        Assert.Equal([1, 1, 1, 1], preview.Items.Select(item => item.ProposedSeasonNumber));
        Assert.Equal([1, 2, 3, 4], preview.Items.Select(item => item.ProposedEpisodeNumber));
        Assert.False(preview.Items[0].WillChange);
        Assert.True(preview.Items[1].WillChange);
        Assert.True(preview.HasChanges);

        Assert.Equal(1, dayOne.SeasonNumber);
        Assert.Equal(1, dayOne.EpisodeNumber);
        Assert.Equal(2, dayTwo.SeasonNumber);
        Assert.Equal(8, dayTwo.EpisodeNumber);
        Assert.Null(extraTen.SeasonNumber);
        Assert.Null(extraTen.EpisodeNumber);
    }

    [Fact]
    public void ApplyRenumberingChangesOnlyTheInMemoryNumberFields()
    {
        EpisodeMetadata dayOne = CreateEpisode(
            "演唱会 DAY1.mkv",
            4,
            8,
            new DateOnly(2025, 5, 1));
        EpisodeMetadata dayTwo = CreateEpisode("演唱会 DAY2.mkv", null, null);
        dayOne.Title = "保留标题";
        ConcertEditSession session = CreateSession(dayTwo, dayOne);
        EpisodeRenumberingPreview preview = service.CreateRenumberingPreview(session);

        bool applied = service.TryApplyRenumbering(session, preview);

        Assert.True(applied);
        Assert.All(session.Episodes, episode => Assert.Equal(1, episode.SeasonNumber));
        Assert.Equal([1, 2], session.Episodes.Select(episode => episode.EpisodeNumber));
        Assert.Equal("保留标题", dayOne.Title);
        Assert.Equal(new DateOnly(2025, 5, 1), dayOne.AiredDate);
    }

    [Fact]
    public void ApplyRejectsAStalePreviewWithoutPartiallyChangingEpisodes()
    {
        EpisodeMetadata dayOne = CreateEpisode("演唱会 DAY1.mkv", 2, 7);
        EpisodeMetadata dayTwo = CreateEpisode("演唱会 DAY2.mkv", 3, 8);
        ConcertEditSession session = CreateSession(dayTwo, dayOne);
        EpisodeRenumberingPreview preview = service.CreateRenumberingPreview(session);
        dayTwo.EpisodeNumber = 9;

        bool applied = service.TryApplyRenumbering(session, preview);

        Assert.False(applied);
        Assert.Equal(3, dayTwo.SeasonNumber);
        Assert.Equal(9, dayTwo.EpisodeNumber);
        Assert.Equal(2, dayOne.SeasonNumber);
        Assert.Equal(7, dayOne.EpisodeNumber);
    }

    [Fact]
    public void ApplyRejectsAPreviewCreatedForAnotherSession()
    {
        EpisodeMetadata firstEpisode = CreateEpisode("第一场 DAY1.mkv", 2, 2);
        EpisodeMetadata secondEpisode = CreateEpisode("第二场 DAY1.mkv", 3, 3);
        ConcertEditSession firstSession = CreateSession(firstEpisode);
        ConcertEditSession secondSession = CreateSession(secondEpisode);
        EpisodeRenumberingPreview preview = service.CreateRenumberingPreview(firstSession);

        bool applied = service.TryApplyRenumbering(secondSession, preview);

        Assert.False(applied);
        Assert.Equal(3, secondEpisode.SeasonNumber);
        Assert.Equal(3, secondEpisode.EpisodeNumber);
    }

    [Fact]
    public void EmptySessionProducesAnApplicableNoOpPreview()
    {
        ConcertEditSession session = CreateSession();

        EpisodeRenumberingPreview preview = service.CreateRenumberingPreview(session);

        Assert.Empty(preview.Items);
        Assert.False(preview.HasChanges);
        Assert.True(service.TryApplyRenumbering(session, preview));
    }

    private static ConcertEditSession CreateSession(params EpisodeMetadata[] episodes)
    {
        return new ConcertEditSession(@"X:\演唱会", new ShowMetadata("演唱会"), episodes);
    }

    private EpisodeMetadata CreateEpisode(
        string fileName,
        int? seasonNumber,
        int? episodeNumber,
        DateOnly? airedDate = null)
    {
        return new EpisodeMetadata(
            parser.Parse(fileName),
            Path.GetFileNameWithoutExtension(fileName),
            airedDate)
        {
            SeasonNumber = seasonNumber,
            EpisodeNumber = episodeNumber,
        };
    }
}
