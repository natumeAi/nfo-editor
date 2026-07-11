using LiveNfoEditor.Core.Models;

namespace LiveNfoEditor.Core.Numbering;

public sealed class EpisodeNumberingService : IEpisodeNumberingService
{
    public EpisodeNumberingResult AssignMissingNumbers(ConcertEditSession session)
    {
        ArgumentNullException.ThrowIfNull(session);

        EpisodeMetadata[] episodes = session.Episodes.ToArray();
        (int? SeasonNumber, int? EpisodeNumber)[] originalNumbers = episodes
            .Select(static episode => (episode.SeasonNumber, episode.EpisodeNumber))
            .ToArray();
        bool[] needsEpisodeNumber = episodes
            .Select(static episode => !IsPositive(episode.EpisodeNumber))
            .ToArray();

        NormalizeMissingNumbers(episodes, needsEpisodeNumber);

        Dictionary<int, HashSet<int>> occupiedNumbers = BuildOccupiedNumbers(
            episodes,
            needsEpisodeNumber);
        Dictionary<int, int> maximumOccupiedNumbers = BuildMaximumOccupiedNumbers(
            occupiedNumbers);
        int?[] upperBounds = BuildUpperBounds(episodes, needsEpisodeNumber);
        Dictionary<int, int> maximumPreviousNumbers = [];
        List<ValidationIssue> issues = [];

        for (int index = 0; index < episodes.Length; index++)
        {
            EpisodeMetadata episode = episodes[index];
            int seasonNumber = episode.SeasonNumber.GetValueOrDefault();

            if (!needsEpisodeNumber[index])
            {
                UpdateMaximum(
                    maximumPreviousNumbers,
                    seasonNumber,
                    episode.EpisodeNumber.GetValueOrDefault());
                continue;
            }

            HashSet<int> occupied = GetOrCreateOccupiedNumbers(
                occupiedNumbers,
                seasonNumber);
            int lowerBound = maximumPreviousNumbers.GetValueOrDefault(seasonNumber);

            if (!TryFindAvailableNumber(
                    lowerBound,
                    upperBounds[index],
                    occupied,
                    out int assignedNumber))
            {
                int maximumOccupied = maximumOccupiedNumbers.GetValueOrDefault(seasonNumber);
                if (maximumOccupied == int.MaxValue)
                {
                    issues.Add(new ValidationIssue(
                        ValidationIssueCode.EpisodeNumberUnavailable,
                        ValidationIssueSeverity.Error,
                        episode.VideoFileName));
                    continue;
                }

                assignedNumber = maximumOccupied + 1;
                issues.Add(new ValidationIssue(
                    ValidationIssueCode.EpisodeNumberOrderMismatch,
                    ValidationIssueSeverity.Warning,
                    episode.VideoFileName));
            }

            episode.EpisodeNumber = assignedNumber;
            occupied.Add(assignedNumber);
            UpdateMaximum(maximumOccupiedNumbers, seasonNumber, assignedNumber);
            UpdateMaximum(maximumPreviousNumbers, seasonNumber, assignedNumber);
        }

        issues.AddRange(FindNumberConflicts(session));

        EpisodeMetadata[] changedEpisodes = episodes
            .Where((episode, index) =>
                originalNumbers[index].SeasonNumber != episode.SeasonNumber ||
                originalNumbers[index].EpisodeNumber != episode.EpisodeNumber)
            .ToArray();

        return new EpisodeNumberingResult(changedEpisodes, issues);
    }

    public IReadOnlyList<ValidationIssue> FindNumberConflicts(ConcertEditSession session)
    {
        ArgumentNullException.ThrowIfNull(session);

        Dictionary<(int SeasonNumber, int EpisodeNumber), int> occurrenceCounts = session.Episodes
            .Where(static episode =>
                IsPositive(episode.SeasonNumber) &&
                IsPositive(episode.EpisodeNumber))
            .GroupBy(static episode => (
                episode.SeasonNumber.GetValueOrDefault(),
                episode.EpisodeNumber.GetValueOrDefault()))
            .ToDictionary(static group => group.Key, static group => group.Count());

        ValidationIssue[] issues = session.Episodes
            .Where(episode =>
                IsPositive(episode.SeasonNumber) &&
                IsPositive(episode.EpisodeNumber) &&
                occurrenceCounts[(
                    episode.SeasonNumber.GetValueOrDefault(),
                    episode.EpisodeNumber.GetValueOrDefault())] > 1)
            .Select(static episode => new ValidationIssue(
                ValidationIssueCode.EpisodeNumberConflict,
                ValidationIssueSeverity.Error,
                episode.VideoFileName))
            .ToArray();

        return Array.AsReadOnly(issues);
    }

    public EpisodeRenumberingPreview CreateRenumberingPreview(ConcertEditSession session)
    {
        ArgumentNullException.ThrowIfNull(session);

        EpisodeRenumberingPreviewItem[] items = session.Episodes
            .Select((episode, index) => new EpisodeRenumberingPreviewItem(
                episode,
                episode.SeasonNumber,
                episode.EpisodeNumber,
                proposedSeasonNumber: 1,
                proposedEpisodeNumber: index + 1))
            .ToArray();

        return new EpisodeRenumberingPreview(session, items);
    }

    public bool TryApplyRenumbering(
        ConcertEditSession session,
        EpisodeRenumberingPreview preview)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(preview);

        if (!ReferenceEquals(preview.SourceSession, session) ||
            preview.Items.Count != session.Episodes.Count)
        {
            return false;
        }

        for (int index = 0; index < preview.Items.Count; index++)
        {
            EpisodeRenumberingPreviewItem item = preview.Items[index];
            EpisodeMetadata episode = session.Episodes[index];

            if (!ReferenceEquals(item.Episode, episode) ||
                item.CurrentSeasonNumber != episode.SeasonNumber ||
                item.CurrentEpisodeNumber != episode.EpisodeNumber)
            {
                return false;
            }
        }

        foreach (EpisodeRenumberingPreviewItem item in preview.Items)
        {
            item.Episode.SeasonNumber = item.ProposedSeasonNumber;
            item.Episode.EpisodeNumber = item.ProposedEpisodeNumber;
        }

        return true;
    }

    private static void NormalizeMissingNumbers(
        EpisodeMetadata[] episodes,
        bool[] needsEpisodeNumber)
    {
        for (int index = 0; index < episodes.Length; index++)
        {
            EpisodeMetadata episode = episodes[index];
            if (!IsPositive(episode.SeasonNumber))
            {
                episode.SeasonNumber = 1;
            }

            if (needsEpisodeNumber[index])
            {
                episode.EpisodeNumber = null;
            }
        }
    }

    private static Dictionary<int, HashSet<int>> BuildOccupiedNumbers(
        EpisodeMetadata[] episodes,
        bool[] needsEpisodeNumber)
    {
        Dictionary<int, HashSet<int>> occupiedNumbers = [];

        for (int index = 0; index < episodes.Length; index++)
        {
            if (needsEpisodeNumber[index])
            {
                continue;
            }

            EpisodeMetadata episode = episodes[index];
            int seasonNumber = episode.SeasonNumber.GetValueOrDefault();
            GetOrCreateOccupiedNumbers(occupiedNumbers, seasonNumber)
                .Add(episode.EpisodeNumber.GetValueOrDefault());
        }

        return occupiedNumbers;
    }

    private static Dictionary<int, int> BuildMaximumOccupiedNumbers(
        Dictionary<int, HashSet<int>> occupiedNumbers)
    {
        return occupiedNumbers.ToDictionary(
            static pair => pair.Key,
            static pair => pair.Value.Max());
    }

    private static int?[] BuildUpperBounds(
        EpisodeMetadata[] episodes,
        bool[] needsEpisodeNumber)
    {
        int?[] upperBounds = new int?[episodes.Length];
        Dictionary<int, int> minimumFutureNumbers = [];

        for (int index = episodes.Length - 1; index >= 0; index--)
        {
            EpisodeMetadata episode = episodes[index];
            int seasonNumber = episode.SeasonNumber.GetValueOrDefault();
            if (minimumFutureNumbers.TryGetValue(seasonNumber, out int upperBound))
            {
                upperBounds[index] = upperBound;
            }

            if (!needsEpisodeNumber[index])
            {
                int episodeNumber = episode.EpisodeNumber.GetValueOrDefault();
                if (!minimumFutureNumbers.TryGetValue(seasonNumber, out int currentMinimum) ||
                    episodeNumber < currentMinimum)
                {
                    minimumFutureNumbers[seasonNumber] = episodeNumber;
                }
            }
        }

        return upperBounds;
    }

    private static HashSet<int> GetOrCreateOccupiedNumbers(
        Dictionary<int, HashSet<int>> occupiedNumbers,
        int seasonNumber)
    {
        if (!occupiedNumbers.TryGetValue(seasonNumber, out HashSet<int>? occupied))
        {
            occupied = [];
            occupiedNumbers.Add(seasonNumber, occupied);
        }

        return occupied;
    }

    private static bool TryFindAvailableNumber(
        int lowerBound,
        int? upperBound,
        HashSet<int> occupiedNumbers,
        out int episodeNumber)
    {
        long candidate = (long)lowerBound + 1;
        long exclusiveUpperBound = upperBound ?? (long)int.MaxValue + 1;

        while (candidate < exclusiveUpperBound && candidate <= int.MaxValue)
        {
            int candidateNumber = (int)candidate;
            if (!occupiedNumbers.Contains(candidateNumber))
            {
                episodeNumber = candidateNumber;
                return true;
            }

            candidate++;
        }

        episodeNumber = default;
        return false;
    }

    private static void UpdateMaximum(
        Dictionary<int, int> maximumNumbers,
        int seasonNumber,
        int episodeNumber)
    {
        if (!maximumNumbers.TryGetValue(seasonNumber, out int currentMaximum) ||
            episodeNumber > currentMaximum)
        {
            maximumNumbers[seasonNumber] = episodeNumber;
        }
    }

    private static bool IsPositive(int? value)
    {
        return value is > 0;
    }
}
