using LiveNfoEditor.Core.Models;

namespace LiveNfoEditor.Core.Saving;

public interface INfoSavePlanService
{
    NfoSavePlan CreatePlan(
        string concertRootPath,
        NfoSaveTargetCandidate showTarget,
        IEnumerable<NfoSaveTargetCandidate> episodeTargets,
        IEnumerable<ValidationIssue> domainIssues);
}
