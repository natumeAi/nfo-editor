using LiveNfoEditor.Core.Models;
using LiveNfoEditor.Core.Nfo;

namespace LiveNfoEditor.Core.Saving;

public sealed class NfoSavePlanService : INfoSavePlanService
{
    private readonly INfoSaveRequestValidator requestValidator;
    private readonly INfoSaveProblemMapper problemMapper;

    public NfoSavePlanService(
        INfoSaveRequestValidator requestValidator,
        INfoSaveProblemMapper problemMapper)
    {
        ArgumentNullException.ThrowIfNull(requestValidator);
        ArgumentNullException.ThrowIfNull(problemMapper);

        this.requestValidator = requestValidator;
        this.problemMapper = problemMapper;
    }

    public NfoSavePlan CreatePlan(
        string concertRootPath,
        NfoSaveTargetCandidate showTarget,
        IEnumerable<NfoSaveTargetCandidate> episodeTargets,
        IEnumerable<ValidationIssue> domainIssues)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(concertRootPath);
        ArgumentNullException.ThrowIfNull(showTarget);
        ArgumentNullException.ThrowIfNull(episodeTargets);
        ArgumentNullException.ThrowIfNull(domainIssues);

        NfoSaveTargetCandidate[] episodes = episodeTargets.ToArray();
        ValidationIssue[] issues = domainIssues.ToArray();
        if (episodes.Any(static target => target is null))
        {
            throw new ArgumentException(
                "Episode save targets cannot contain null.",
                nameof(episodeTargets));
        }

        var items = new List<NfoSavePlanItem>();
        var exclusions = new List<NfoSavePlanExclusion>();
        var problems = new List<NfoSaveProblem>();

        AddTarget(
            concertRootPath,
            new NfoSaveItemKey(NfoDocumentKind.Show, index: 0),
            showTarget,
            items,
            exclusions,
            problems);
        for (int index = 0; index < episodes.Length; index++)
        {
            AddTarget(
                concertRootPath,
                new NfoSaveItemKey(NfoDocumentKind.Episode, index),
                episodes[index],
                items,
                exclusions,
                problems);
        }

        AddDuplicateTargetProblems(items, exclusions, problems);
        if (issues.Any(
            static issue => issue.Severity == ValidationIssueSeverity.Error))
        {
            problems.Add(new NfoSaveProblem(
                NfoSaveProblemCode.DomainValidationFailed,
                NfoSaveProblemScope.Batch,
                recoveryActions: [NfoSaveRecoveryAction.ReviewMetadata]));
        }

        return new NfoSavePlan(Guid.NewGuid(), items, exclusions, problems);
    }

    private void AddTarget(
        string concertRootPath,
        NfoSaveItemKey itemKey,
        NfoSaveTargetCandidate target,
        List<NfoSavePlanItem> items,
        List<NfoSavePlanExclusion> exclusions,
        List<NfoSaveProblem> problems)
    {
        if (target.Candidate.IsSuccess && !target.Candidate.HasChanges)
        {
            exclusions.Add(new NfoSavePlanExclusion(
                itemKey,
                NfoSavePlanExclusionReason.NoChanges));
            return;
        }

        if (target.InitialSnapshot is null)
        {
            exclusions.Add(new NfoSavePlanExclusion(
                itemKey,
                NfoSavePlanExclusionReason.SnapshotUnavailable));
            problems.Add(new NfoSaveProblem(
                GetUnavailableSnapshotProblemCode(target.Candidate.Status),
                NfoSaveProblemScope.Item,
                itemKey,
                [NfoSaveRecoveryAction.Reload]));
            return;
        }

        var request = new NfoSaveRequest(
            concertRootPath,
            target.TargetFilePath,
            itemKey.DocumentKind,
            target.Candidate,
            target.InitialSnapshot,
            target.ConflictResolution);
        NfoSavePreflightResult preflight = requestValidator.Validate(request);
        if (preflight.Status == NfoSavePreflightStatus.Valid)
        {
            items.Add(new NfoSavePlanItem(itemKey, request));
            return;
        }

        if (preflight.Status == NfoSavePreflightStatus.NoChanges)
        {
            exclusions.Add(new NfoSavePlanExclusion(
                itemKey,
                NfoSavePlanExclusionReason.NoChanges));
            return;
        }

        exclusions.Add(new NfoSavePlanExclusion(
            itemKey,
            preflight.Status == NfoSavePreflightStatus.InvalidPath
                ? NfoSavePlanExclusionReason.InvalidPath
                : NfoSavePlanExclusionReason.InvalidCandidate));
        foreach (NfoSaveProblem problem in problemMapper.MapPreflight(
            itemKey,
            request,
            preflight))
        {
            problems.Add(problem);
        }
    }

    private static void AddDuplicateTargetProblems(
        List<NfoSavePlanItem> items,
        List<NfoSavePlanExclusion> exclusions,
        List<NfoSaveProblem> problems)
    {
        NfoSavePlanItem[] duplicates = items
            .GroupBy(
                static item => Path.GetFullPath(item.Request.TargetFilePath),
                StringComparer.OrdinalIgnoreCase)
            .Where(static group => group.Skip(1).Any())
            .SelectMany(static group => group)
            .ToArray();
        if (duplicates.Length == 0)
        {
            return;
        }

        HashSet<NfoSaveItemKey> duplicateKeys = duplicates
            .Select(static item => item.ItemKey)
            .ToHashSet();
        items.RemoveAll(item => duplicateKeys.Contains(item.ItemKey));
        foreach (NfoSavePlanItem duplicate in duplicates)
        {
            exclusions.Add(new NfoSavePlanExclusion(
                duplicate.ItemKey,
                NfoSavePlanExclusionReason.DuplicateTarget));
            problems.Add(new NfoSaveProblem(
                NfoSaveProblemCode.DuplicateTarget,
                NfoSaveProblemScope.Item,
                duplicate.ItemKey,
                [NfoSaveRecoveryAction.Reload]));
        }
    }

    private static NfoSaveProblemCode GetUnavailableSnapshotProblemCode(
        NfoDocumentChangeStatus candidateStatus)
    {
        return candidateStatus switch
        {
            NfoDocumentChangeStatus.AccessFailed => NfoSaveProblemCode.AccessFailed,
            NfoDocumentChangeStatus.Canceled => NfoSaveProblemCode.Canceled,
            _ => NfoSaveProblemCode.CandidateSourceUnavailable,
        };
    }
}
