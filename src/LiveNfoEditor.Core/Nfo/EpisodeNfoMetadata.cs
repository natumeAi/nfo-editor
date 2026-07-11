namespace LiveNfoEditor.Core.Nfo;

public sealed record EpisodeNfoMetadata(
    string? Title,
    DateOnly? AiredDate,
    int? SeasonNumber,
    int? EpisodeNumber,
    string? Plot = null);
