using LiveNfoEditor.Core.Models;
using LiveNfoEditor.Core.Nfo;
using LiveNfoEditor.Core.Saving;

namespace LiveNfoEditor.Core.Tests;

public sealed class NfoSavePlanServiceTests
{
    private static readonly NfoFileSnapshot Snapshot = NfoFileSnapshot.CreateExisting(
        length: 3,
        DateTimeOffset.UnixEpoch,
        new string('A', 64));

    [Fact]
    public void PlanIncludesOnlyChangedTargetsInShowThenEpisodeOrder()
    {
        NfoSaveTargetCandidate show = CreateTarget(
            @"X:\Concert\tvshow.nfo",
            NfoDocumentChangeStatus.Updated);
        NfoSaveTargetCandidate[] episodes =
        [
            CreateTarget(@"X:\Concert\one.nfo", NfoDocumentChangeStatus.Unchanged),
            CreateTarget(@"X:\Concert\two.nfo", NfoDocumentChangeStatus.Updated),
            CreateTarget(@"X:\Concert\three.nfo", NfoDocumentChangeStatus.Created),
        ];

        NfoSavePlan plan = CreateService().CreatePlan(
            @"X:\Concert",
            show,
            episodes,
            []);

        Assert.True(plan.CanExecute);
        Assert.Collection(
            plan.Items,
            item => Assert.Equal(
                new NfoSaveItemKey(NfoDocumentKind.Show, 0),
                item.ItemKey),
            item => Assert.Equal(
                new NfoSaveItemKey(NfoDocumentKind.Episode, 1),
                item.ItemKey),
            item => Assert.Equal(
                new NfoSaveItemKey(NfoDocumentKind.Episode, 2),
                item.ItemKey));
        NfoSavePlanExclusion exclusion = Assert.Single(plan.Exclusions);
        Assert.Equal(
            new NfoSaveItemKey(NfoDocumentKind.Episode, 0),
            exclusion.ItemKey);
        Assert.Equal(NfoSavePlanExclusionReason.NoChanges, exclusion.Reason);
        Assert.Empty(plan.Problems);
    }

    [Fact]
    public void PlanCarriesCandidateSnapshotKindRootAndForceChoiceWithoutCopyingRules()
    {
        NfoSaveTargetCandidate show = CreateTarget(
            @"X:\Concert\tvshow.nfo",
            NfoDocumentChangeStatus.Updated,
            NfoSaveConflictResolution.ForceOverwrite);

        NfoSavePlan plan = CreateService().CreatePlan(
            @"X:\Concert",
            show,
            [],
            []);

        NfoSaveRequest request = Assert.Single(plan.Items).Request;
        Assert.Same(show.Candidate, request.Candidate);
        Assert.Same(Snapshot, request.ExpectedSnapshot);
        Assert.Equal(NfoDocumentKind.Show, request.DocumentKind);
        Assert.Equal(@"X:\Concert", request.ConcertRootPath);
        Assert.Equal(@"X:\Concert\tvshow.nfo", request.TargetFilePath);
        Assert.Equal(NfoSaveConflictResolution.ForceOverwrite, request.ConflictResolution);
    }

    [Fact]
    public void CandidateFailureIsExcludedAndBlocksAllPrevalidatedItems()
    {
        NfoSaveTargetCandidate show = CreateTarget(
            @"X:\Concert\tvshow.nfo",
            NfoDocumentChangeStatus.Updated);
        var failedEpisode = new NfoSaveTargetCandidate(
            @"X:\Concert\episode.nfo",
            NfoDocumentChangeResult.CreateFailure(
                NfoDocumentChangeStatus.MalformedXml),
            Snapshot);

        NfoSavePlan plan = CreateService(
            request => request.Candidate.IsSuccess
                ? new NfoSavePreflightResult(NfoSavePreflightStatus.Valid)
                : new NfoSavePreflightResult(
                    NfoSavePreflightStatus.InvalidCandidate)).CreatePlan(
                        @"X:\Concert",
                        show,
                        [failedEpisode],
                        []);

        Assert.False(plan.CanExecute);
        Assert.Single(plan.Items);
        Assert.Contains(
            plan.Exclusions,
            exclusion => exclusion.ItemKey ==
                new NfoSaveItemKey(NfoDocumentKind.Episode, 0)
                && exclusion.Reason == NfoSavePlanExclusionReason.InvalidCandidate);
        NfoSaveProblem problem = Assert.Single(plan.Problems);
        Assert.Equal(NfoSaveProblemCode.MalformedXml, problem.Code);
        Assert.DoesNotContain(
            problem.GetType().GetProperties(),
            property => property.Name.Contains("Path", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void MissingInitialSnapshotIsExcludedWithoutConstructingWriteRequest()
    {
        var show = new NfoSaveTargetCandidate(
            @"X:\Concert\tvshow.nfo",
            CreateCandidate(NfoDocumentChangeStatus.Updated),
            initialSnapshot: null);

        NfoSavePlan plan = CreateService().CreatePlan(
            @"X:\Concert",
            show,
            [],
            []);

        Assert.False(plan.CanExecute);
        Assert.Empty(plan.Items);
        Assert.Equal(
            NfoSavePlanExclusionReason.SnapshotUnavailable,
            Assert.Single(plan.Exclusions).Reason);
        Assert.Equal(
            NfoSaveProblemCode.CandidateSourceUnavailable,
            Assert.Single(plan.Problems).Code);
    }

    [Fact]
    public void InvalidPathIsExcludedBySharedPreflightBoundary()
    {
        NfoSavePlan plan = CreateService(
            _ => new NfoSavePreflightResult(
                NfoSavePreflightStatus.InvalidPath)).CreatePlan(
                    @"X:\Concert",
                    CreateTarget(
                        @"X:\Outside\tvshow.nfo",
                        NfoDocumentChangeStatus.Updated),
                    [],
                    []);

        Assert.False(plan.CanExecute);
        Assert.Empty(plan.Items);
        Assert.Equal(
            NfoSavePlanExclusionReason.InvalidPath,
            Assert.Single(plan.Exclusions).Reason);
        Assert.Equal(NfoSaveProblemCode.InvalidPath, Assert.Single(plan.Problems).Code);
    }

    [Fact]
    public void DuplicateTargetsAreExcludedCaseInsensitively()
    {
        NfoSavePlan plan = CreateService().CreatePlan(
            @"X:\Concert",
            CreateTarget(
                @"X:\Concert\tvshow.nfo",
                NfoDocumentChangeStatus.Updated),
            [
                CreateTarget(
                    @"X:\Concert\.\TVSHOW.NFO",
                    NfoDocumentChangeStatus.Updated),
            ],
            []);

        Assert.False(plan.CanExecute);
        Assert.Empty(plan.Items);
        Assert.Equal(2, plan.Exclusions.Count);
        Assert.All(
            plan.Exclusions,
            exclusion => Assert.Equal(
                NfoSavePlanExclusionReason.DuplicateTarget,
                exclusion.Reason));
        Assert.Equal(2, plan.Problems.Count);
        Assert.All(
            plan.Problems,
            problem => Assert.Equal(NfoSaveProblemCode.DuplicateTarget, problem.Code));
    }

    [Fact]
    public void BlockingDomainIssueStopsPlanWithoutDuplicatingDomainValidation()
    {
        var error = new ValidationIssue(
            ValidationIssueCode.EpisodeNumberConflict,
            ValidationIssueSeverity.Error,
            @"private\episode.mkv");
        var warning = new ValidationIssue(
            ValidationIssueCode.NonConformingFilename,
            ValidationIssueSeverity.Warning,
            @"private\other.strm");

        NfoSavePlan blocked = CreateService().CreatePlan(
            @"X:\Concert",
            CreateTarget(
                @"X:\Concert\tvshow.nfo",
                NfoDocumentChangeStatus.Updated),
            [],
            [warning, error]);
        NfoSavePlan warningOnly = CreateService().CreatePlan(
            @"X:\Concert",
            CreateTarget(
                @"X:\Concert\tvshow.nfo",
                NfoDocumentChangeStatus.Updated),
            [],
            [warning]);

        Assert.False(blocked.CanExecute);
        NfoSaveProblem problem = Assert.Single(blocked.Problems);
        Assert.Equal(NfoSaveProblemScope.Batch, problem.Scope);
        Assert.Equal(NfoSaveProblemCode.DomainValidationFailed, problem.Code);
        Assert.True(warningOnly.CanExecute);
    }

    private static NfoSavePlanService CreateService(
        Func<NfoSaveRequest, NfoSavePreflightResult>? validate = null)
    {
        return new NfoSavePlanService(
            new StubRequestValidator(validate),
            new NfoSaveProblemMapper());
    }

    private static NfoSaveTargetCandidate CreateTarget(
        string targetPath,
        NfoDocumentChangeStatus status,
        NfoSaveConflictResolution conflictResolution =
            NfoSaveConflictResolution.CheckForConflict)
    {
        return new NfoSaveTargetCandidate(
            targetPath,
            CreateCandidate(status),
            Snapshot,
            conflictResolution);
    }

    private static NfoDocumentChangeResult CreateCandidate(
        NfoDocumentChangeStatus status)
    {
        return NfoDocumentChangeResult.CreateSuccess(
            status,
            new byte[] { 1, 2, 3 },
            new NfoDocumentFormat(
                NfoTextEncoding.Utf8,
                HasByteOrderMark: false,
                NfoNewLineStyle.None),
            sourceSnapshot: Snapshot);
    }

    private sealed class StubRequestValidator : INfoSaveRequestValidator
    {
        private readonly Func<NfoSaveRequest, NfoSavePreflightResult>? validate;

        public StubRequestValidator(
            Func<NfoSaveRequest, NfoSavePreflightResult>? validate)
        {
            this.validate = validate;
        }

        public NfoSavePreflightResult Validate(NfoSaveRequest request)
        {
            return validate?.Invoke(request) ??
                new NfoSavePreflightResult(NfoSavePreflightStatus.Valid);
        }
    }
}
