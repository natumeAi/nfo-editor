using LiveNfoEditor.Core.Models;

namespace LiveNfoEditor.Core.Numbering;

public interface IEpisodeNumberingService
{
    EpisodeNumberingResult AssignMissingNumbers(ConcertEditSession session);

    IReadOnlyList<ValidationIssue> FindNumberConflicts(ConcertEditSession session);

    EpisodeRenumberingPreview CreateRenumberingPreview(ConcertEditSession session);

    bool TryApplyRenumbering(
        ConcertEditSession session,
        EpisodeRenumberingPreview preview);
}
