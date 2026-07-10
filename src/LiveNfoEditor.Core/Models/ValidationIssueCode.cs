namespace LiveNfoEditor.Core.Models;

public enum ValidationIssueCode
{
    NonConformingFilename,
    PartWithoutDay,
    DuplicateDayPart,
    EpisodeNumberConflict,
    EpisodeNumberOrderMismatch,
    EpisodeNumberUnavailable,
    ShowTitleRequired,
    InvalidShowYear,
    EpisodeTitleRequired,
    MixedDayDates,
}
