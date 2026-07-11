using System.Security;
using System.Xml;
using LiveNfoEditor.Core.Nfo;
using LiveNfoEditor.Core.Saving;

namespace LiveNfoEditor.Infrastructure.Nfo;

public sealed class NfoSaveOrchestrator : INfoSaveOrchestrator
{
    private readonly INfoFileSaveService fileSaveService;
    private readonly INfoSaveProblemMapper problemMapper;

    public NfoSaveOrchestrator(
        INfoFileSaveService fileSaveService,
        INfoSaveProblemMapper problemMapper)
    {
        ArgumentNullException.ThrowIfNull(fileSaveService);
        ArgumentNullException.ThrowIfNull(problemMapper);

        this.fileSaveService = fileSaveService;
        this.problemMapper = problemMapper;
    }

    public async Task<NfoSaveBatchResult> SaveAsync(
        NfoSavePlan plan,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(plan);
        if (!plan.CanExecute)
        {
            NfoSaveItemResult[] notAttempted = plan.Items
                .Select(item => NfoSaveItemResult.CreateNotAttempted(
                    item.ItemKey,
                    problemMapper.CreateNotAttempted(
                        item.ItemKey,
                        retryAvailable: false)))
                .ToArray();
            return NfoSaveBatchResult.Create(
                plan.PlanId,
                attemptNumber: 1,
                notAttempted,
                plan.Problems);
        }

        var results = new List<NfoSaveItemResult>(plan.Items.Count);
        bool stop = false;
        foreach (NfoSavePlanItem item in plan.Items)
        {
            if (stop)
            {
                results.Add(CreateNotAttempted(item.ItemKey));
                continue;
            }

            NfoSaveItemResult result = await ExecuteAsync(
                item.ItemKey,
                item.Request,
                cancellationToken).ConfigureAwait(false);
            results.Add(result);
            stop = result.Status != NfoSaveItemExecutionStatus.Succeeded;
        }

        return NfoSaveBatchResult.Create(
            plan.PlanId,
            attemptNumber: 1,
            results,
            plan.Problems);
    }

    public async Task<NfoSaveBatchResult> RetryAsync(
        NfoSavePlan originalPlan,
        NfoSaveBatchResult previousResult,
        NfoSaveRetryRequest retryRequest,
        CancellationToken cancellationToken)
    {
        ValidateRetry(originalPlan, previousResult, retryRequest);

        Dictionary<NfoSaveItemKey, NfoSaveItemResult> previousByKey =
            previousResult.Items.ToDictionary(static item => item.ItemKey);
        HashSet<NfoSaveItemKey> selectedKeys = retryRequest.ItemKeys.ToHashSet();
        var results = new List<NfoSaveItemResult>(originalPlan.Items.Count);
        bool stopSelectedItems = false;

        foreach (NfoSavePlanItem item in originalPlan.Items)
        {
            NfoSaveItemResult previous = previousByKey[item.ItemKey];
            if (previous.Status == NfoSaveItemExecutionStatus.Succeeded
                || !selectedKeys.Contains(item.ItemKey))
            {
                results.Add(previous);
                continue;
            }

            if (stopSelectedItems)
            {
                results.Add(CreateNotAttempted(item.ItemKey));
                continue;
            }

            NfoSaveRequest request = CreateRetryRequest(
                item.Request,
                item.ItemKey,
                retryRequest.ConflictResolutionOverrides);
            NfoSaveItemResult result = await ExecuteAsync(
                item.ItemKey,
                request,
                cancellationToken).ConfigureAwait(false);
            results.Add(result);
            stopSelectedItems = result.Status != NfoSaveItemExecutionStatus.Succeeded;
        }

        return NfoSaveBatchResult.Create(
            originalPlan.PlanId,
            previousResult.AttemptNumber + 1,
            results,
            originalPlan.Problems);
    }

    private async Task<NfoSaveItemResult> ExecuteAsync(
        NfoSaveItemKey itemKey,
        NfoSaveRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            NfoSaveResult fileResult = await fileSaveService.SaveAsync(
                request,
                cancellationToken).ConfigureAwait(false);
            return fileResult.IsSuccess
                ? NfoSaveItemResult.CreateSucceeded(itemKey, fileResult)
                : NfoSaveItemResult.CreateFailed(
                    itemKey,
                    fileResult,
                    problemMapper.MapSaveResult(itemKey, fileResult));
        }
        catch (OperationCanceledException)
        {
            NfoSaveResult canceled = NfoSaveResult.Create(NfoSaveStatus.Canceled);
            return NfoSaveItemResult.CreateFailed(
                itemKey,
                canceled,
                problemMapper.MapSaveResult(itemKey, canceled));
        }
        catch (XmlException)
        {
            return CreateBoundaryFailure(
                itemKey,
                NfoSaveProblemCode.MalformedXml,
                [NfoSaveRecoveryAction.Reload, NfoSaveRecoveryAction.Rebuild]);
        }
        catch (Exception exception) when (IsFileSystemException(exception))
        {
            return CreateBoundaryFailure(
                itemKey,
                NfoSaveProblemCode.AccessFailed,
                [NfoSaveRecoveryAction.Retry]);
        }
    }

    private NfoSaveItemResult CreateNotAttempted(NfoSaveItemKey itemKey)
    {
        return NfoSaveItemResult.CreateNotAttempted(
            itemKey,
            problemMapper.CreateNotAttempted(itemKey, retryAvailable: true));
    }

    private static NfoSaveItemResult CreateBoundaryFailure(
        NfoSaveItemKey itemKey,
        NfoSaveProblemCode code,
        IEnumerable<NfoSaveRecoveryAction> recoveryActions)
    {
        var problem = new NfoSaveProblem(
            code,
            NfoSaveProblemScope.Item,
            itemKey,
            recoveryActions);
        return NfoSaveItemResult.CreateFailed(
            itemKey,
            fileResult: null,
            [problem]);
    }

    private static NfoSaveRequest CreateRetryRequest(
        NfoSaveRequest original,
        NfoSaveItemKey itemKey,
        IReadOnlyDictionary<NfoSaveItemKey, NfoSaveConflictResolution> overrides)
    {
        NfoSaveConflictResolution resolution = overrides.TryGetValue(
            itemKey,
            out NfoSaveConflictResolution value)
            ? value
            : original.ConflictResolution;
        return new NfoSaveRequest(
            original.ConcertRootPath,
            original.TargetFilePath,
            original.DocumentKind,
            original.Candidate,
            original.ExpectedSnapshot,
            resolution);
    }

    private static void ValidateRetry(
        NfoSavePlan originalPlan,
        NfoSaveBatchResult previousResult,
        NfoSaveRetryRequest retryRequest)
    {
        ArgumentNullException.ThrowIfNull(originalPlan);
        ArgumentNullException.ThrowIfNull(previousResult);
        ArgumentNullException.ThrowIfNull(retryRequest);

        if (!originalPlan.CanExecute || previousResult.PlanId != originalPlan.PlanId)
        {
            throw new ArgumentException(
                "A retry requires an executable plan and its matching result.",
                nameof(previousResult));
        }

        NfoSaveItemKey[] planKeys = originalPlan.Items
            .Select(static item => item.ItemKey)
            .ToArray();
        NfoSaveItemKey[] resultKeys = previousResult.Items
            .Select(static item => item.ItemKey)
            .ToArray();
        if (!planKeys.SequenceEqual(resultKeys))
        {
            throw new ArgumentException(
                "A retry result must contain the original plan item order.",
                nameof(previousResult));
        }

        Dictionary<NfoSaveItemKey, NfoSaveItemResult> previousByKey =
            previousResult.Items.ToDictionary(static item => item.ItemKey);
        foreach (NfoSaveItemKey key in retryRequest.ItemKeys)
        {
            if (!previousByKey.TryGetValue(key, out NfoSaveItemResult? previous)
                || previous.Status == NfoSaveItemExecutionStatus.Succeeded)
            {
                throw new ArgumentException(
                    "A retry can only select failed or unattempted items.",
                    nameof(retryRequest));
            }
        }
    }

    private static bool IsFileSystemException(Exception exception)
    {
        return exception is UnauthorizedAccessException or
            SecurityException or
            IOException or
            NotSupportedException;
    }
}
