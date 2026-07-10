namespace LiveNfoEditor.Core.Models;

public enum ValidationIssueCode
{
    NonConformingFilename,
    PartWithoutDay,
    DuplicateDayPart,
    MediaBasenameConflict,
    EpisodeNumberConflict,
    EpisodeNumberOrderMismatch,
    EpisodeNumberUnavailable,
    ShowTitleRequired,
    InvalidShowYear,
    EpisodeTitleRequired,
    MixedDayDates,
}
