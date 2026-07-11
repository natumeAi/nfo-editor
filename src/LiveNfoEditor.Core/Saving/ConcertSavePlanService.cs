using LiveNfoEditor.Core.Images;
using LiveNfoEditor.Core.Models;

namespace LiveNfoEditor.Core.Saving;

public sealed class ConcertSavePlanService : IConcertSavePlanService
{
    private readonly INfoSavePlanService nfoSavePlanService;
    private readonly IImageSavePlanService imageSavePlanService;
    private readonly IImageSaveRequestValidator imageSaveRequestValidator;

    public ConcertSavePlanService(
        INfoSavePlanService nfoSavePlanService,
        IImageSavePlanService imageSavePlanService,
        IImageSaveRequestValidator imageSaveRequestValidator)
    {
        ArgumentNullException.ThrowIfNull(nfoSavePlanService);
        ArgumentNullException.ThrowIfNull(imageSavePlanService);
        ArgumentNullException.ThrowIfNull(imageSaveRequestValidator);

        this.nfoSavePlanService = nfoSavePlanService;
        this.imageSavePlanService = imageSavePlanService;
        this.imageSaveRequestValidator = imageSaveRequestValidator;
    }

    public async Task<ConcertSavePlan> CreatePlanAsync(
        string concertRootPath,
        NfoSaveTargetCandidate showTarget,
        IEnumerable<NfoSaveTargetCandidate> episodeTargets,
        IEnumerable<ValidationIssue> domainIssues,
        ImageSessionState imageSession,
        ImageSaveConflictResolution imageConflictResolution =
            ImageSaveConflictResolution.CheckForConflict,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(concertRootPath);
        ArgumentNullException.ThrowIfNull(showTarget);
        ArgumentNullException.ThrowIfNull(episodeTargets);
        ArgumentNullException.ThrowIfNull(domainIssues);
        ArgumentNullException.ThrowIfNull(imageSession);
        if (!Enum.IsDefined(imageConflictResolution))
        {
            throw new ArgumentOutOfRangeException(nameof(imageConflictResolution));
        }

        NfoSaveTargetCandidate[] episodes = episodeTargets.ToArray();
        ValidationIssue[] issues = domainIssues.ToArray();
        NfoSavePlan nfoPlan = nfoSavePlanService.CreatePlan(
            concertRootPath,
            showTarget,
            episodes,
            issues);
        ImageSavePlan createdImagePlan = imageSavePlanService.CreatePlan(
            concertRootPath,
            imageSession,
            imageConflictResolution);
        var imagePlan = new ImageSavePlan(createdImagePlan.Items.OrderBy(
            static request => request.Purpose == ImageAssetPurpose.Poster ? 0 : 1));

        var problems = new List<ConcertSaveProblem>();
        problems.AddRange(nfoPlan.Problems.Select(
            ConcertSaveProblemMapper.MapNfoProblem));
        foreach (ImageSaveRequest request in imagePlan.Items)
        {
            ImageSavePreflightResult preflight;
            try
            {
                preflight = await imageSaveRequestValidator.ValidateAsync(
                    request,
                    cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                preflight = new ImageSavePreflightResult(
                    ImageSavePreflightStatus.Canceled);
            }

            ConcertSaveProblem? problem = MapImagePreflight(
                request.Purpose,
                preflight);
            if (problem is not null)
            {
                problems.Add(problem);
            }
        }

        ConcertSaveItemKey[] items =
        [
            .. nfoPlan.Items.Select(static item =>
                ConcertSaveItemKey.FromNfo(item.ItemKey)),
            .. imagePlan.Items.Select(static item =>
                ConcertSaveItemKey.FromImage(item.Purpose)),
        ];
        return new ConcertSavePlan(
            Guid.NewGuid(),
            nfoPlan,
            imagePlan,
            items,
            problems);
    }

    private static ConcertSaveProblem? MapImagePreflight(
        ImageAssetPurpose purpose,
        ImageSavePreflightResult preflight)
    {
        ArgumentNullException.ThrowIfNull(preflight);
        if (preflight.IsValid)
        {
            return null;
        }

        ConcertSaveItemKey itemKey = ConcertSaveItemKey.FromImage(purpose);
        return preflight.Status switch
        {
            ImageSavePreflightStatus.InvalidRequest => new ConcertSaveProblem(
                ConcertSaveProblemCode.InvalidImageRequest,
                ConcertSaveProblemScope.Item,
                itemKey,
                [
                    ConcertSaveRecoveryAction.Reload,
                    ConcertSaveRecoveryAction.SelectFolder,
                ]),
            ImageSavePreflightStatus.AccessFailed => new ConcertSaveProblem(
                ConcertSaveProblemCode.AccessFailed,
                ConcertSaveProblemScope.Item,
                itemKey,
                [ConcertSaveRecoveryAction.Reload]),
            ImageSavePreflightStatus.Canceled => new ConcertSaveProblem(
                ConcertSaveProblemCode.Canceled,
                ConcertSaveProblemScope.Item,
                itemKey),
            _ => throw new ArgumentOutOfRangeException(nameof(preflight)),
        };
    }
}
