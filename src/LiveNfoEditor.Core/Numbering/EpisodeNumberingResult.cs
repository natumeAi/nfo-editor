using LiveNfoEditor.Core.Models;

namespace LiveNfoEditor.Core.Numbering;

public sealed class EpisodeNumberingResult
{
    internal EpisodeNumberingResult(
        IEnumerable<EpisodeMetadata> changedEpisodes,
        IEnumerable<ValidationIssue> validationIssues)
    {
        ChangedEpisodes = Array.AsReadOnly(changedEpisodes.ToArray());
        ValidationIssues = Array.AsReadOnly(validationIssues.ToArray());
    }

    public IReadOnlyList<EpisodeMetadata> ChangedEpisodes { get; }

    public IReadOnlyList<ValidationIssue> ValidationIssues { get; }

    public bool HasChanges => ChangedEpisodes.Count > 0;

    public bool HasErrors => ValidationIssues.Any(
        static issue => issue.Severity == ValidationIssueSeverity.Error);
}
