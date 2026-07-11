using LiveNfoEditor.Core.Images;
using LiveNfoEditor.Core.Models;

namespace LiveNfoEditor.Core.Saving;

public interface IConcertSavePlanService
{
    Task<ConcertSavePlan> CreatePlanAsync(
        string concertRootPath,
        NfoSaveTargetCandidate showTarget,
        IEnumerable<NfoSaveTargetCandidate> episodeTargets,
        IEnumerable<ValidationIssue> domainIssues,
        ImageSessionState imageSession,
        ImageSaveConflictResolution imageConflictResolution =
            ImageSaveConflictResolution.CheckForConflict,
        CancellationToken cancellationToken = default);
}
