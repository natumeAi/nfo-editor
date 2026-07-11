using LiveNfoEditor.Core.Images;
using LiveNfoEditor.Core.Nfo;

namespace LiveNfoEditor.Core.Saving;

public sealed class ConcertSaveOrchestrator : IConcertSaveOrchestrator
{
    private readonly INfoSaveOrchestrator nfoSaveOrchestrator;
    private readonly IImageFileSaveService imageFileSaveService;

    public ConcertSaveOrchestrator(
        INfoSaveOrchestrator nfoSaveOrchestrator,
        IImageFileSaveService imageFileSaveService)
    {
        ArgumentNullException.ThrowIfNull(nfoSaveOrchestrator);
        ArgumentNullException.ThrowIfNull(imageFileSaveService);

        this.nfoSaveOrchestrator = nfoSaveOrchestrator;
        this.imageFileSaveService = imageFileSaveService;
    }

    public async Task<ConcertSaveBatchResult> SaveAsync(
        ConcertSavePlan plan,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ConcertSaveAttemptState attemptState = plan.AttemptState;
        await EnterAttemptAsync(attemptState, cancellationToken)
            .ConfigureAwait(false);
        try
        {
            if (attemptState.LatestResult is not null)
            {
                throw new InvalidOperationException(
                    "A concert save plan has already started and must use retry.");
            }

            ConcertSaveBatchResult result = await SaveCoreAsync(
                plan,
                cancellationToken).ConfigureAwait(false);
            attemptState.LatestResult = result;
            return result;
        }
        finally
        {
            attemptState.Gate.Release();
        }
    }

    public async Task<ConcertSaveBatchResult> RetryAsync(
        ConcertSavePlan originalPlan,
        ConcertSaveBatchResult previousResult,
        ConcertSaveRetryRequest retryRequest,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(originalPlan);
        ArgumentNullException.ThrowIfNull(previousResult);
        ArgumentNullException.ThrowIfNull(retryRequest);

        ConcertSaveAttemptState attemptState = originalPlan.AttemptState;
        await EnterAttemptAsync(attemptState, cancellationToken)
            .ConfigureAwait(false);
        try
        {
            if (!ReferenceEquals(attemptState.LatestResult, previousResult))
            {
                throw new ArgumentException(
                    "A retry requires the latest result returned for this plan.",
                    nameof(previousResult));
            }

            ConcertSaveBatchResult result = await RetryCoreAsync(
                originalPlan,
                previousResult,
                retryRequest,
                cancellationToken).ConfigureAwait(false);
            attemptState.LatestResult = result;
            return result;
        }
        finally
        {
            attemptState.Gate.Release();
        }
    }

    private async Task<ConcertSaveBatchResult> SaveCoreAsync(
        ConcertSavePlan plan,
        CancellationToken cancellationToken)
    {
        if (!plan.CanExecute)
        {
            return ConcertSaveBatchResult.Create(
                plan.PlanId,
                attemptNumber: 1,
                plan.Items.Select(static itemKey =>
                    ConcertSaveProblemMapper.CreateNotAttempted(
                        itemKey,
                        retryAvailable: false)),
                plan.Problems,
                nfoResult: null);
        }

        NfoSaveBatchResult nfoResult = await nfoSaveOrchestrator.SaveAsync(
            plan.NfoPlan,
            cancellationToken).ConfigureAwait(false);
        ValidateNfoResult(plan.NfoPlan, nfoResult);

        var results = new Dictionary<ConcertSaveItemKey, ConcertSaveItemResult>();
        foreach (NfoSaveItemResult item in nfoResult.Items)
        {
            ConcertSaveItemResult mapped = ConcertSaveProblemMapper.MapNfoItem(item);
            results.Add(mapped.ItemKey, mapped);
        }

        bool stop = nfoResult.Status is not (
            NfoSaveBatchStatus.Succeeded or NfoSaveBatchStatus.NothingToSave);
        foreach (ImageSaveRequest request in GetOrderedImageRequests(plan.ImagePlan))
        {
            ConcertSaveItemKey itemKey = ConcertSaveItemKey.FromImage(
                request.Purpose);
            ConcertSaveItemResult result;
            if (stop)
            {
                result = ConcertSaveProblemMapper.CreateNotAttempted(
                    itemKey,
                    retryAvailable: true);
            }
            else
            {
                result = await ExecuteImageAsync(
                    itemKey,
                    request,
                    cancellationToken).ConfigureAwait(false);
                stop = result.Status != ConcertSaveItemExecutionStatus.Succeeded;
            }

            results.Add(itemKey, result);
        }

        return CreateResult(
            plan,
            attemptNumber: 1,
            results,
            nfoResult);
    }

    private async Task<ConcertSaveBatchResult> RetryCoreAsync(
        ConcertSavePlan originalPlan,
        ConcertSaveBatchResult previousResult,
        ConcertSaveRetryRequest retryRequest,
        CancellationToken cancellationToken)
    {
        ValidateRetry(originalPlan, previousResult, retryRequest);

        HashSet<ConcertSaveItemKey> selectedKeys = retryRequest.ItemKeys.ToHashSet();
        HashSet<ConcertSaveItemKey> forceKeys = retryRequest
            .ForceOverwriteItemKeys
            .ToHashSet();
        Dictionary<ConcertSaveItemKey, ConcertSaveItemResult> results =
            previousResult.Items.ToDictionary(static item => item.ItemKey);
        NfoSaveBatchResult? nfoResult = previousResult.NfoResult;

        NfoSaveItemKey[] selectedNfoKeys = originalPlan.NfoPlan.Items
            .Where(item => selectedKeys.Contains(
                ConcertSaveItemKey.FromNfo(item.ItemKey)))
            .Select(static item => item.ItemKey)
            .ToArray();
        bool stopSelectedItems = false;
        if (selectedNfoKeys.Length > 0)
        {
            nfoResult = await RetryNfoAsync(
                originalPlan,
                previousResult,
                selectedNfoKeys,
                forceKeys,
                cancellationToken).ConfigureAwait(false);
            ValidateNfoResult(originalPlan.NfoPlan, nfoResult);
            foreach (NfoSaveItemResult item in nfoResult.Items)
            {
                ConcertSaveItemResult mapped =
                    ConcertSaveProblemMapper.MapNfoItem(item);
                results[mapped.ItemKey] = mapped;
            }

            HashSet<NfoSaveItemKey> selectedNfoSet = selectedNfoKeys.ToHashSet();
            stopSelectedItems = nfoResult.Items.Any(item =>
                selectedNfoSet.Contains(item.ItemKey)
                && item.Status != NfoSaveItemExecutionStatus.Succeeded);
        }

        foreach (ImageSaveRequest originalRequest in GetOrderedImageRequests(
            originalPlan.ImagePlan))
        {
            ConcertSaveItemKey itemKey = ConcertSaveItemKey.FromImage(
                originalRequest.Purpose);
            if (!selectedKeys.Contains(itemKey))
            {
                continue;
            }

            if (stopSelectedItems)
            {
                results[itemKey] = ConcertSaveProblemMapper.CreateNotAttempted(
                    itemKey,
                    retryAvailable: true);
                continue;
            }

            ImageSaveRequest request = CreateImageRetryRequest(
                originalRequest,
                forceKeys.Contains(itemKey));
            ConcertSaveItemResult result = await ExecuteImageAsync(
                itemKey,
                request,
                cancellationToken).ConfigureAwait(false);
            results[itemKey] = result;
            stopSelectedItems = result.Status !=
                ConcertSaveItemExecutionStatus.Succeeded;
        }

        return CreateResult(
            originalPlan,
            previousResult.AttemptNumber + 1,
            results,
            nfoResult);
    }

    private async Task<NfoSaveBatchResult> RetryNfoAsync(
        ConcertSavePlan originalPlan,
        ConcertSaveBatchResult previousResult,
        NfoSaveItemKey[] selectedNfoKeys,
        HashSet<ConcertSaveItemKey> forceKeys,
        CancellationToken cancellationToken)
    {
        NfoSaveBatchResult previousNfoResult = previousResult.NfoResult
            ?? throw new ArgumentException(
                "A concert retry requires its latest NFO result.",
                nameof(previousResult));
        Dictionary<NfoSaveItemKey, NfoSaveConflictResolution> overrides =
            selectedNfoKeys
                .ToDictionary(
                    static key => key,
                    key => forceKeys.Contains(ConcertSaveItemKey.FromNfo(key))
                        ? NfoSaveConflictResolution.ForceOverwrite
                        : NfoSaveConflictResolution.CheckForConflict);
        var request = new NfoSaveRetryRequest(
            selectedNfoKeys,
            overrides);
        return await nfoSaveOrchestrator.RetryAsync(
            originalPlan.NfoPlan,
            previousNfoResult,
            request,
            cancellationToken).ConfigureAwait(false);
    }

    private async Task<ConcertSaveItemResult> ExecuteImageAsync(
        ConcertSaveItemKey itemKey,
        ImageSaveRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            ImageSaveResult result = await imageFileSaveService.SaveAsync(
                request,
                cancellationToken).ConfigureAwait(false);
            return ConcertSaveProblemMapper.MapImageResult(itemKey, result);
        }
        catch (OperationCanceledException)
        {
            return ConcertSaveProblemMapper.CreateCanceled(itemKey);
        }
    }

    private static ConcertSaveBatchResult CreateResult(
        ConcertSavePlan plan,
        int attemptNumber,
        Dictionary<ConcertSaveItemKey, ConcertSaveItemResult> results,
        NfoSaveBatchResult? nfoResult)
    {
        ConcertSaveProblem[] batchProblems = nfoResult?.Problems
            .Where(static problem => problem.Scope == NfoSaveProblemScope.Batch)
            .Select(ConcertSaveProblemMapper.MapNfoProblem)
            .ToArray() ?? [];
        return ConcertSaveBatchResult.Create(
            plan.PlanId,
            attemptNumber,
            plan.Items.Select(itemKey => results[itemKey]),
            batchProblems,
            nfoResult);
    }

    private static ImageSaveRequest CreateImageRetryRequest(
        ImageSaveRequest original,
        bool forceOverwrite)
    {
        return new ImageSaveRequest(
            original.ConcertRootPath,
            original.Purpose,
            original.Operation,
            original.ExpectedAssets,
            original.ReplacementSource,
            forceOverwrite
                ? ImageSaveConflictResolution.ForceOverwrite
                : ImageSaveConflictResolution.CheckForConflict);
    }

    private static async Task EnterAttemptAsync(
        ConcertSaveAttemptState attemptState,
        CancellationToken cancellationToken)
    {
        bool enteredImmediately = await attemptState.Gate.WaitAsync(
            millisecondsTimeout: 0,
            CancellationToken.None).ConfigureAwait(false);
        if (!enteredImmediately)
        {
            await attemptState.Gate.WaitAsync(cancellationToken)
                .ConfigureAwait(false);
        }
    }

    private static ImageSaveRequest[] GetOrderedImageRequests(
        ImageSavePlan plan)
    {
        return plan.Items
            .OrderBy(static request => request.Purpose == ImageAssetPurpose.Poster
                ? 0
                : 1)
            .ToArray();
    }

    private static void ValidateNfoResult(
        NfoSavePlan plan,
        NfoSaveBatchResult result)
    {
        NfoSaveItemKey[] planKeys = plan.Items
            .Select(static item => item.ItemKey)
            .ToArray();
        NfoSaveItemKey[] resultKeys = result.Items
            .Select(static item => item.ItemKey)
            .ToArray();
        if (result.PlanId != plan.PlanId || !planKeys.SequenceEqual(resultKeys))
        {
            throw new InvalidOperationException(
                "The NFO orchestrator returned a result for a different plan.");
        }
    }

    private static void ValidateRetry(
        ConcertSavePlan originalPlan,
        ConcertSaveBatchResult previousResult,
        ConcertSaveRetryRequest retryRequest)
    {
        ArgumentNullException.ThrowIfNull(originalPlan);
        ArgumentNullException.ThrowIfNull(previousResult);
        ArgumentNullException.ThrowIfNull(retryRequest);

        if (!originalPlan.CanExecute
            || previousResult.PlanId != originalPlan.PlanId
            || !originalPlan.Items.SequenceEqual(
                previousResult.Items.Select(static item => item.ItemKey)))
        {
            throw new ArgumentException(
                "A retry requires an executable plan and its matching latest result.",
                nameof(previousResult));
        }

        Dictionary<ConcertSaveItemKey, ConcertSaveItemResult> previousByKey =
            previousResult.Items.ToDictionary(static item => item.ItemKey);
        foreach (ConcertSaveItemKey itemKey in retryRequest.ItemKeys)
        {
            if (!previousByKey.TryGetValue(
                    itemKey,
                    out ConcertSaveItemResult? previous)
                || previous.Status is
                    ConcertSaveItemExecutionStatus.Succeeded or
                    ConcertSaveItemExecutionStatus.PartiallySucceeded)
            {
                throw new ArgumentException(
                    "A retry can only select incomplete or unattempted items.",
                    nameof(retryRequest));
            }
        }
    }
}
