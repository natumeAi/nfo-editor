using System.Collections.ObjectModel;
using LiveNfoEditor.Core.Images;
using LiveNfoEditor.Core.Parsing;

namespace LiveNfoEditor.Core.Models;

public sealed class ConcertEditSession
{
    public ConcertEditSession(
        string concertDirectory,
        ShowMetadata show,
        IEnumerable<EpisodeMetadata> episodes,
        IEnumerable<ValidationIssue>? validationIssues = null,
        ImageSessionState? images = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(concertDirectory);
        ArgumentNullException.ThrowIfNull(show);
        ArgumentNullException.ThrowIfNull(episodes);

        EpisodeMetadata[] episodeSnapshot = episodes.ToArray();
        ConcertDirectory = concertDirectory;
        Show = show;
        Images = images ?? ImageSessionState.Empty;
        DayGroups = BuildDayGroups(episodeSnapshot);
        UngroupedEpisodes = BuildUngroupedEpisodes(episodeSnapshot);
        Episodes = BuildEpisodeOrder(DayGroups, UngroupedEpisodes);

        List<ValidationIssue> issues = [.. validationIssues ?? []];
        issues.AddRange(BuildMediaBasenameConflictIssues(episodeSnapshot));
        issues.AddRange(BuildFilenameIssues(DayGroups, UngroupedEpisodes));
        ValidationIssues = issues.AsReadOnly();
    }

    public string ConcertDirectory { get; }

    public ShowMetadata Show { get; }

    public ImageSessionState Images { get; }

    public IReadOnlyList<EpisodeMetadata> Episodes { get; }

    public IReadOnlyList<DayGroup> DayGroups { get; }

    public IReadOnlyList<EpisodeMetadata> UngroupedEpisodes { get; }

    public IReadOnlyList<ValidationIssue> ValidationIssues { get; }

    private static ReadOnlyCollection<DayGroup> BuildDayGroups(
        IEnumerable<EpisodeMetadata> episodes)
    {
        DayGroup[] dayGroups = episodes
            .Where(static episode => episode.FilenameInfo.IsGrouped)
            .GroupBy(static episode => episode.FilenameInfo.DayNumber.GetValueOrDefault())
            .OrderBy(static group => group.Key)
            .Select(static group => new DayGroup(group.Key, group))
            .ToArray();

        return Array.AsReadOnly(dayGroups);
    }

    private static ReadOnlyCollection<EpisodeMetadata> BuildUngroupedEpisodes(
        IEnumerable<EpisodeMetadata> episodes)
    {
        EpisodeMetadata[] ungroupedEpisodes = episodes
            .Where(static episode => !episode.FilenameInfo.IsGrouped)
            .OrderBy(
                static episode => episode.VideoFileName,
                NaturalFileNameComparer.Instance)
            .ToArray();

        return Array.AsReadOnly(ungroupedEpisodes);
    }

    private static ReadOnlyCollection<EpisodeMetadata> BuildEpisodeOrder(
        IEnumerable<DayGroup> dayGroups,
        IEnumerable<EpisodeMetadata> ungroupedEpisodes)
    {
        EpisodeMetadata[] orderedEpisodes = dayGroups
            .SelectMany(static group => group.Episodes)
            .Concat(ungroupedEpisodes)
            .ToArray();

        return Array.AsReadOnly(orderedEpisodes);
    }

    private static IEnumerable<ValidationIssue> BuildMediaBasenameConflictIssues(
        IEnumerable<EpisodeMetadata> episodes)
    {
        IEnumerable<IGrouping<string, EpisodeMetadata>> basenameGroups = episodes
            .Where(static episode => HasSupportedVideoExtension(episode.VideoFileName))
            .GroupBy(
                static episode => Path.GetFileNameWithoutExtension(episode.VideoFileName),
                StringComparer.OrdinalIgnoreCase);

        foreach (IGrouping<string, EpisodeMetadata> basenameGroup in basenameGroups)
        {
            EpisodeMetadata[] competingEpisodes = basenameGroup.ToArray();
            bool containsMkv = competingEpisodes.Any(
                static episode => HasExtension(episode.VideoFileName, ".mkv"));
            bool containsStrm = competingEpisodes.Any(
                static episode => HasExtension(episode.VideoFileName, ".strm"));

            if (!containsMkv || !containsStrm)
            {
                continue;
            }

            foreach (EpisodeMetadata episode in competingEpisodes)
            {
                yield return new ValidationIssue(
                    ValidationIssueCode.MediaBasenameConflict,
                    ValidationIssueSeverity.Error,
                    episode.VideoFileName);
            }
        }
    }

    private static IEnumerable<ValidationIssue> BuildFilenameIssues(
        IEnumerable<DayGroup> dayGroups,
        IEnumerable<EpisodeMetadata> ungroupedEpisodes)
    {
        foreach (EpisodeMetadata episode in ungroupedEpisodes)
        {
            ValidationIssueCode code = episode.FilenameInfo.GroupingKind ==
                EpisodeFilenameGroupingKind.PartOnly
                ? ValidationIssueCode.PartWithoutDay
                : ValidationIssueCode.NonConformingFilename;

            yield return new ValidationIssue(
                code,
                ValidationIssueSeverity.Warning,
                episode.VideoFileName);
        }

        foreach (DayGroup dayGroup in dayGroups)
        {
            IEnumerable<IGrouping<int?, EpisodeMetadata>> duplicateMarkers = dayGroup.Episodes
                .GroupBy(static episode => episode.FilenameInfo.PartNumber)
                .Where(static group => group.Skip(1).Any());

            foreach (IGrouping<int?, EpisodeMetadata> duplicateMarker in duplicateMarkers)
            {
                foreach (EpisodeMetadata episode in duplicateMarker)
                {
                    yield return new ValidationIssue(
                        ValidationIssueCode.DuplicateDayPart,
                        ValidationIssueSeverity.Warning,
                        episode.VideoFileName);
                }
            }
        }
    }

    private static bool HasSupportedVideoExtension(string fileName)
    {
        return HasExtension(fileName, ".mkv") || HasExtension(fileName, ".strm");
    }

    private static bool HasExtension(string fileName, string extension)
    {
        return string.Equals(
            Path.GetExtension(fileName),
            extension,
            StringComparison.OrdinalIgnoreCase);
    }
}
