using LiveNfoEditor.Core.Models;

namespace LiveNfoEditor.Core.Validation;

public sealed class MetadataValidationService : IMetadataValidationService
{
    public IReadOnlyList<ValidationIssue> Validate(ConcertEditSession session)
    {
        ArgumentNullException.ThrowIfNull(session);

        List<ValidationIssue> issues = [];
        if (string.IsNullOrWhiteSpace(session.Show.Title))
        {
            issues.Add(new ValidationIssue(
                ValidationIssueCode.ShowTitleRequired,
                ValidationIssueSeverity.Error));
        }

        if (session.Show.Year is < 1000 or > 9999)
        {
            issues.Add(new ValidationIssue(
                ValidationIssueCode.InvalidShowYear,
                ValidationIssueSeverity.Error));
        }

        foreach (EpisodeMetadata episode in session.Episodes)
        {
            if (string.IsNullOrWhiteSpace(episode.Title))
            {
                issues.Add(new ValidationIssue(
                    ValidationIssueCode.EpisodeTitleRequired,
                    ValidationIssueSeverity.Error,
                    episode.VideoFileName));
            }
        }

        foreach (DayGroup dayGroup in session.DayGroups)
        {
            if (dayGroup.DateState.HasUnresolvedMixedValue)
            {
                issues.Add(new ValidationIssue(
                    ValidationIssueCode.MixedDayDates,
                    ValidationIssueSeverity.Warning,
                    TargetDayNumber: dayGroup.DayNumber));
            }
        }

        return Array.AsReadOnly(issues.ToArray());
    }
}
