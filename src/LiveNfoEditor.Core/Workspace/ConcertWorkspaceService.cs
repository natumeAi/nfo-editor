using System.Collections.ObjectModel;
using LiveNfoEditor.Core.Images;
using LiveNfoEditor.Core.Models;
using LiveNfoEditor.Core.Nfo;
using LiveNfoEditor.Core.Numbering;
using LiveNfoEditor.Core.Saving;
using LiveNfoEditor.Core.Scanning;
using LiveNfoEditor.Core.Validation;

namespace LiveNfoEditor.Core.Workspace;

public sealed class ConcertWorkspaceService : IConcertWorkspaceService
{
    private readonly Guid serviceId = Guid.NewGuid();
    private readonly IConcertFolderScanner folderScanner;
    private readonly INfoDocumentService nfoDocumentService;
    private readonly IImageAssetScanner imageAssetScanner;
    private readonly IImageAssetService imageAssetService;
    private readonly IEpisodeNumberingService numberingService;
    private readonly IMetadataValidationService metadataValidationService;
    private readonly IConcertSavePlanService savePlanService;
    private readonly IConcertSaveOrchestrator saveOrchestrator;

    public ConcertWorkspaceService(
        IConcertFolderScanner folderScanner,
        INfoDocumentService nfoDocumentService,
        IImageAssetScanner imageAssetScanner,
        IImageAssetService imageAssetService,
        IEpisodeNumberingService numberingService,
        IMetadataValidationService metadataValidationService,
        IConcertSavePlanService savePlanService,
        IConcertSaveOrchestrator saveOrchestrator)
    {
        this.folderScanner = folderScanner
            ?? throw new ArgumentNullException(nameof(folderScanner));
        this.nfoDocumentService = nfoDocumentService
            ?? throw new ArgumentNullException(nameof(nfoDocumentService));
        this.imageAssetScanner = imageAssetScanner
            ?? throw new ArgumentNullException(nameof(imageAssetScanner));
        this.imageAssetService = imageAssetService
            ?? throw new ArgumentNullException(nameof(imageAssetService));
        this.numberingService = numberingService
            ?? throw new ArgumentNullException(nameof(numberingService));
        this.metadataValidationService = metadataValidationService
            ?? throw new ArgumentNullException(nameof(metadataValidationService));
        this.savePlanService = savePlanService
            ?? throw new ArgumentNullException(nameof(savePlanService));
        this.saveOrchestrator = saveOrchestrator
            ?? throw new ArgumentNullException(nameof(saveOrchestrator));
    }

    public async Task<ConcertWorkspaceLoadResult> LoadAsync(
        string concertDirectory,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(concertDirectory);

        ConcertFolderScanResult scanResult = await folderScanner.ScanAsync(
            concertDirectory,
            cancellationToken).ConfigureAwait(false);
        if (!scanResult.IsSuccess)
        {
            return CreateScanFailure(scanResult.Status);
        }

        ConcertEditSession scannedSession = scanResult.Session!;
        ValidationIssue[] basenameConflicts = scannedSession.ValidationIssues
            .Where(static issue =>
                issue.Code == ValidationIssueCode.MediaBasenameConflict)
            .ToArray();
        if (basenameConflicts.Length > 0)
        {
            return ConcertWorkspaceLoadResult.Failed(
                ConcertWorkspaceLoadStatus.MediaBasenameConflict,
                [
                    new ConcertWorkspaceProblem(
                        ConcertWorkspaceProblemCode.MediaBasenameConflict,
                        ConcertWorkspaceProblemScope.Workspace,
                        recoveryActions:
                        [
                            ConcertWorkspaceRecoveryAction.Reload,
                            ConcertWorkspaceRecoveryAction.SelectFolder,
                        ]),
                ],
                basenameConflicts
                    .Select(static issue => issue.TargetFileName!)
                    .Distinct(StringComparer.OrdinalIgnoreCase));
        }

        string rootPath = scannedSession.ConcertDirectory;
        string showNfoPath;
        try
        {
            showNfoPath = CreateDirectChildPath(rootPath, "tvshow.nfo");
        }
        catch (Exception exception) when (
            exception is ArgumentException or NotSupportedException or IOException)
        {
            return ConcertWorkspaceLoadResult.Failed(
                ConcertWorkspaceLoadStatus.ScanFailed,
                [CreateWorkspaceProblem(
                    ConcertWorkspaceProblemCode.DirectoryAccessFailed,
                    ConcertWorkspaceRecoveryAction.SelectFolder)]);
        }

        Task<NfoDocumentLoadResult<ShowNfoMetadata>> showLoadTask =
            nfoDocumentService.LoadShowAsync(showNfoPath, cancellationToken);
        Task<NfoDocumentLoadResult<EpisodeNfoMetadata>>[] episodeLoadTasks =
            scanResult.EpisodeFiles.Select(file =>
                nfoDocumentService.LoadEpisodeAsync(
                    file.NfoFilePath,
                    cancellationToken)).ToArray();
        Task<ImageScanResult> imageScanTask = imageAssetScanner.ScanAsync(
            rootPath,
            cancellationToken);

        try
        {
            Task[] allTasks =
            [
                showLoadTask,
                .. episodeLoadTasks,
                imageScanTask,
            ];
            await Task.WhenAll(allTasks).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return CreateCanceledLoadResult();
        }
        catch (Exception)
        {
            return ConcertWorkspaceLoadResult.Failed(
                ConcertWorkspaceLoadStatus.ScanFailed,
                [CreateWorkspaceProblem(
                    ConcertWorkspaceProblemCode.DirectoryAccessFailed,
                    ConcertWorkspaceRecoveryAction.Reload)]);
        }

        NfoDocumentLoadResult<ShowNfoMetadata> showLoad =
            await showLoadTask.ConfigureAwait(false);
        NfoDocumentLoadResult<EpisodeNfoMetadata>[] episodeLoads =
            await Task.WhenAll(episodeLoadTasks).ConfigureAwait(false);
        ImageScanResult imageScan = await imageScanTask.ConfigureAwait(false);
        if (showLoad.Status == NfoDocumentLoadStatus.Canceled
            || episodeLoads.Any(static load =>
                load.Status == NfoDocumentLoadStatus.Canceled)
            || imageScan.Status == ImageScanStatus.Canceled)
        {
            return CreateCanceledLoadResult();
        }

        ShowMetadata showMetadata = CreateShowMetadata(
            rootPath,
            showLoad);
        var show = new WorkspaceShow(showMetadata, showNfoPath, showLoad);
        var loadedEpisodes = new List<WorkspaceEpisode>(episodeLoads.Length);
        for (int index = 0; index < episodeLoads.Length; index++)
        {
            ScannedEpisodeFile scannedFile = scanResult.EpisodeFiles[index];
            NfoDocumentLoadResult<EpisodeNfoMetadata> load = episodeLoads[index];
            EpisodeMetadata metadata = CreateEpisodeMetadata(
                scannedFile.Episode,
                load);
            loadedEpisodes.Add(new WorkspaceEpisode(
                metadata,
                scannedFile.MediaFilePath,
                scannedFile.NfoFilePath,
                load));
        }

        ImageSessionState imageSession = imageScan.Session ?? ImageSessionState.Empty;
        var session = new ConcertEditSession(
            rootPath,
            showMetadata,
            loadedEpisodes.Select(static episode => episode.Metadata),
            images: imageSession);
        Dictionary<EpisodeMetadata, WorkspaceEpisode> episodeByMetadata =
            loadedEpisodes.ToDictionary(static episode => episode.Metadata);
        WorkspaceEpisode[] orderedEpisodes = session.Episodes
            .Select(episode => episodeByMetadata[episode])
            .ToArray();

        EpisodeNumberingResult numbering = numberingService.AssignMissingNumbers(session);
        foreach (WorkspaceEpisode episode in orderedEpisodes)
        {
            episode.CaptureEditableBaseline();
        }

        ValidationIssue[] persistentNumberingIssues = numbering.ValidationIssues
            .Where(static issue =>
                issue.Code != ValidationIssueCode.EpisodeNumberConflict)
            .ToArray();
        ReadOnlyCollection<ValidationIssue> validationIssues = BuildValidationIssues(
            session,
            persistentNumberingIssues);
        List<ConcertWorkspaceProblem> problems = BuildLoadProblems(
            show,
            orderedEpisodes,
            imageScan.Status);

        var workspace = new ConcertWorkspace(
            serviceId,
            rootPath,
            session,
            show,
            orderedEpisodes,
            imageSession,
            orderedEpisodes.Select(static episode => episode.MediaFileName),
            persistentNumberingIssues,
            validationIssues,
            problems);
        return ConcertWorkspaceLoadResult.Loaded(workspace, problems);
    }

    public void SetShowTitle(ConcertWorkspace workspace, string title)
    {
        ArgumentNullException.ThrowIfNull(title);
        PrepareEdit(workspace);
        workspace.Show.Metadata.Title = title;
        RefreshValidation(workspace);
    }

    public void SetShowYear(ConcertWorkspace workspace, int? year)
    {
        PrepareEdit(workspace);
        workspace.Show.Metadata.Year = year;
        RefreshValidation(workspace);
    }

    public void SetShowPlot(ConcertWorkspace workspace, string? plot)
    {
        PrepareEdit(workspace);
        workspace.Show.Metadata.Plot = plot;
        RefreshValidation(workspace);
    }

    public void SetEpisodeTitle(
        ConcertWorkspace workspace,
        Guid episodeId,
        string title)
    {
        ArgumentNullException.ThrowIfNull(title);
        PrepareEdit(workspace);
        workspace.GetEpisode(episodeId).Metadata.Title = title;
        RefreshValidation(workspace);
    }

    public void SetEpisodePlot(
        ConcertWorkspace workspace,
        Guid episodeId,
        string? plot)
    {
        PrepareEdit(workspace);
        workspace.GetEpisode(episodeId).Metadata.Plot = plot;
        RefreshValidation(workspace);
    }

    public void SetDayAiredDate(
        ConcertWorkspace workspace,
        Guid dayGroupId,
        DateOnly? airedDate)
    {
        PrepareEdit(workspace);
        WorkspaceDayGroup group = workspace.GetDayGroup(dayGroupId);
        if (airedDate.HasValue)
        {
            group.Group.SetAiredDate(airedDate.Value);
        }
        else
        {
            group.Group.ClearAiredDate();
        }

        RefreshValidation(workspace);
    }

    public void ResetDayAiredDate(ConcertWorkspace workspace, Guid dayGroupId)
    {
        PrepareEdit(workspace);
        workspace.GetDayGroup(dayGroupId).Group.ResetAiredDate();
        RefreshValidation(workspace);
    }

    public void SetUngroupedEpisodeAiredDate(
        ConcertWorkspace workspace,
        Guid episodeId,
        DateOnly? airedDate)
    {
        PrepareEdit(workspace);
        WorkspaceEpisode episode = workspace.GetEpisode(episodeId);
        episode.Metadata.SetUngroupedAiredDate(airedDate);
        RefreshValidation(workspace);
    }

    public EpisodeRenumberingPreview CreateRenumberingPreview(
        ConcertWorkspace workspace)
    {
        EnsureOwned(workspace);
        return numberingService.CreateRenumberingPreview(workspace.Session);
    }

    public bool TryApplyRenumbering(
        ConcertWorkspace workspace,
        EpisodeRenumberingPreview preview)
    {
        ArgumentNullException.ThrowIfNull(preview);
        EnsureCanEdit(workspace);
        if (!numberingService.TryApplyRenumbering(workspace.Session, preview))
        {
            return false;
        }

        InvalidateAttempt(workspace);
        workspace.NumberingIssues = Array.Empty<ValidationIssue>();
        RefreshValidation(workspace);
        return true;
    }

    public async Task<ImageInspectionResult> SelectImageReplacementAsync(
        ConcertWorkspace workspace,
        ImageAssetPurpose purpose,
        string sourceFilePath,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceFilePath);
        EnsureCanEdit(workspace);
        ImageInspectionResult inspection = await imageAssetService.InspectAsync(
            new ImageReadRequest(
                workspace.RootPath,
                sourceFilePath,
                purpose,
                ImageSourceKind.ExplicitUserSelection),
            cancellationToken).ConfigureAwait(false);
        if (!inspection.IsSuccess)
        {
            return inspection;
        }

        PrepareEdit(workspace);
        WorkspaceImage image = workspace.GetImage(purpose);
        ImageEditIntent intent = IsCurrentImageSource(
            workspace.RootPath,
            image.State,
            sourceFilePath,
            inspection)
            ? ImageEditIntent.Keep
            : ImageEditIntent.Replace(
                new ImageReplacementSource(sourceFilePath, inspection));
        image.State = image.State.WithIntent(intent);
        return inspection;
    }

    public void RequestImageDeletion(
        ConcertWorkspace workspace,
        ImageAssetPurpose purpose)
    {
        PrepareEdit(workspace);
        WorkspaceImage image = workspace.GetImage(purpose);
        image.State = image.State.WithIntent(
            image.State.CurrentAssets.Count == 0
                ? ImageEditIntent.Keep
                : ImageEditIntent.Delete());
    }

    public void KeepImage(
        ConcertWorkspace workspace,
        ImageAssetPurpose purpose)
    {
        PrepareEdit(workspace);
        WorkspaceImage image = workspace.GetImage(purpose);
        image.State = image.State.WithIntent(ImageEditIntent.Keep);
    }

    public Task<ImagePreviewResult> CreateImagePreviewAsync(
        ConcertWorkspace workspace,
        ImageAssetPurpose purpose,
        int maximumPixelWidth,
        int maximumPixelHeight,
        CancellationToken cancellationToken)
    {
        EnsureOwned(workspace);
        WorkspaceImage image = workspace.GetImage(purpose);
        string sourceFilePath;
        ImageSourceKind sourceKind;
        if (image.State.Intent.Kind == ImageEditIntentKind.Replace)
        {
            sourceFilePath = image.State.Intent.Replacement!.SourceFilePath;
            sourceKind = ImageSourceKind.ExplicitUserSelection;
        }
        else if (image.State.CurrentAssets.Count > 0)
        {
            sourceFilePath = Path.Combine(
                workspace.RootPath,
                image.State.CurrentAssets[0].FileName);
            sourceKind = ImageSourceKind.ManagedAsset;
        }
        else
        {
            return Task.FromResult(
                ImagePreviewResult.CreateFailure(ImageInspectionStatus.FileNotFound));
        }

        return imageAssetService.CreatePreviewAsync(
            new ImageReadRequest(
                workspace.RootPath,
                sourceFilePath,
                purpose,
                sourceKind),
            maximumPixelWidth,
            maximumPixelHeight,
            cancellationToken);
    }

    public bool RequestNfoRebuild(
        ConcertWorkspace workspace,
        Guid documentId)
    {
        EnsureCanEdit(workspace);
        if (documentId == workspace.Show.Id)
        {
            if (!CanRebuild(
                workspace.Show.LoadStatus,
                workspace.Show.InitialSnapshot))
            {
                return false;
            }

            InvalidateAttempt(workspace);
            workspace.Show.IsRebuildRequested = true;
            return true;
        }

        WorkspaceEpisode? episode = workspace.Episodes.FirstOrDefault(
            item => item.Id == documentId);
        if (episode is null
            || !CanRebuild(episode.LoadStatus, episode.InitialSnapshot))
        {
            return false;
        }

        InvalidateAttempt(workspace);
        episode.IsRebuildRequested = true;
        return true;
    }

    public async Task<ConcertWorkspaceSaveResult> SaveAsync(
        ConcertWorkspace workspace,
        CancellationToken cancellationToken)
    {
        EnsureOwned(workspace);
        ConcertSaveBatchResult? previousResult = workspace.LatestSaveResult;
        bool previousRequiresReload = workspace.RequiresReload;
        bool entered = false;
        try
        {
            await workspace.OperationGate.WaitAsync(cancellationToken)
                .ConfigureAwait(false);
            entered = true;
            return await SaveCoreAsync(workspace, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return CreateCanceledSaveResult(
                workspace,
                previousResult,
                previousRequiresReload);
        }
        finally
        {
            if (entered)
            {
                workspace.OperationGate.Release();
            }
        }
    }

    private async Task<ConcertWorkspaceSaveResult> SaveCoreAsync(
        ConcertWorkspace workspace,
        CancellationToken cancellationToken)
    {
        if (workspace.RequiresReload)
        {
            return CreateSimpleSaveResult(
                ConcertWorkspaceSaveStatus.RequiresReload,
                workspace.LatestSaveAttemptNumber,
                requiresReload: true);
        }

        if (workspace.LatestSaveResult is not null)
        {
            return MapSaveResult(workspace, workspace.LatestSaveResult);
        }

        ConcertWorkspaceSaveResult? mediaCheck = await CheckMediaSetAsync(
            workspace,
            cancellationToken).ConfigureAwait(false);
        if (mediaCheck is not null)
        {
            return mediaCheck;
        }

        NfoSaveTargetCandidate showTarget = await CreateShowTargetAsync(
            workspace.Show,
            cancellationToken).ConfigureAwait(false);
        var episodeTargets = new List<NfoSaveTargetCandidate>(
            workspace.Episodes.Count);
        foreach (WorkspaceEpisode episode in workspace.Episodes)
        {
            episodeTargets.Add(await CreateEpisodeTargetAsync(
                episode,
                cancellationToken).ConfigureAwait(false));
        }

        ConcertSavePlan plan = await savePlanService.CreatePlanAsync(
            workspace.RootPath,
            showTarget,
            episodeTargets,
            workspace.ValidationIssues,
            workspace.CreateImageSession(),
            cancellationToken: cancellationToken).ConfigureAwait(false);
        ConcertSaveBatchResult batchResult = await saveOrchestrator.SaveAsync(
            plan,
            cancellationToken).ConfigureAwait(false);
        if (plan.CanExecute)
        {
            workspace.CurrentSavePlan = plan;
            workspace.LatestSaveResult = batchResult;
            ApplyCompletedItems(workspace, batchResult);
        }

        return MapSaveResult(workspace, batchResult);
    }

    public async Task<ConcertWorkspaceSaveResult> RetryAsync(
        ConcertWorkspace workspace,
        IEnumerable<Guid> itemIds,
        IEnumerable<Guid>? forceOverwriteItemIds,
        CancellationToken cancellationToken)
    {
        EnsureOwned(workspace);
        ArgumentNullException.ThrowIfNull(itemIds);
        ConcertSaveBatchResult? previousResult = workspace.LatestSaveResult;
        bool previousRequiresReload = workspace.RequiresReload;
        bool entered = false;
        try
        {
            await workspace.OperationGate.WaitAsync(cancellationToken)
                .ConfigureAwait(false);
            entered = true;
            return await RetryCoreAsync(
                workspace,
                itemIds,
                forceOverwriteItemIds,
                cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return CreateCanceledSaveResult(
                workspace,
                previousResult,
                previousRequiresReload);
        }
        finally
        {
            if (entered)
            {
                workspace.OperationGate.Release();
            }
        }
    }

    private async Task<ConcertWorkspaceSaveResult> RetryCoreAsync(
        ConcertWorkspace workspace,
        IEnumerable<Guid> itemIds,
        IEnumerable<Guid>? forceOverwriteItemIds,
        CancellationToken cancellationToken)
    {
        if (workspace.RequiresReload)
        {
            return CreateSimpleSaveResult(
                ConcertWorkspaceSaveStatus.RequiresReload,
                workspace.LatestSaveAttemptNumber,
                requiresReload: true);
        }

        ConcertSavePlan plan = workspace.CurrentSavePlan
            ?? throw new InvalidOperationException(
                "The workspace does not have a save plan to retry.");
        ConcertSaveBatchResult latest = workspace.LatestSaveResult
            ?? throw new InvalidOperationException(
                "The workspace does not have a save result to retry.");

        Guid[] selectedIds = itemIds.ToArray();
        Guid[] forceIds = [.. forceOverwriteItemIds ?? []];
        if (selectedIds.Length == 0
            || selectedIds.Distinct().Count() != selectedIds.Length
            || forceIds.Distinct().Count() != forceIds.Length
            || forceIds.Any(id => !selectedIds.Contains(id)))
        {
            throw new ArgumentException(
                "Retry and force-overwrite identities must be unique and selected.",
                nameof(itemIds));
        }

        ConcertSaveItemKey[] selectedKeys = selectedIds
            .Select(id => GetSaveItemKey(workspace, id))
            .ToArray();
        HashSet<ConcertSaveItemKey> forceKeys = forceIds
            .Select(id => GetSaveItemKey(workspace, id))
            .ToHashSet();
        Dictionary<ConcertSaveItemKey, ConcertSaveItemResult> latestItems =
            latest.Items.ToDictionary(static item => item.ItemKey);
        foreach (ConcertSaveItemKey key in selectedKeys)
        {
            if (!latestItems.TryGetValue(key, out ConcertSaveItemResult? item))
            {
                throw new ArgumentException(
                    "A retry item must belong to the latest save result.",
                    nameof(itemIds));
            }

            bool forceOverwrite = forceKeys.Contains(key);
            bool hasRequiredRecovery = item.Problems
                .SelectMany(static problem => problem.RecoveryActions)
                .Contains(forceOverwrite
                    ? ConcertSaveRecoveryAction.ForceOverwrite
                    : ConcertSaveRecoveryAction.Retry);
            if (forceOverwrite
                ? item.Status != ConcertSaveItemExecutionStatus.Conflict
                    || !hasRequiredRecovery
                : !hasRequiredRecovery)
            {
                throw new ArgumentException(
                    forceOverwrite
                        ? "Force overwrite requires a latest conflict with that recovery action."
                        : "A selected item must expose the retry recovery action.",
                    nameof(itemIds));
            }
        }

        ConcertWorkspaceSaveResult? mediaCheck = await CheckMediaSetAsync(
            workspace,
            cancellationToken).ConfigureAwait(false);
        if (mediaCheck is not null)
        {
            return mediaCheck;
        }

        var request = new ConcertSaveRetryRequest(selectedKeys, forceKeys);
        ConcertSaveBatchResult retryResult = await saveOrchestrator.RetryAsync(
            plan,
            latest,
            request,
            cancellationToken).ConfigureAwait(false);

        workspace.LatestSaveResult = retryResult;
        ApplyCompletedItems(workspace, retryResult);
        return MapSaveResult(workspace, retryResult);
    }

    public async Task<ConcertWorkspaceLoadResult> ReloadAfterPartialImageSaveAsync(
        ConcertWorkspace workspace,
        CancellationToken cancellationToken)
    {
        EnsureOwned(workspace);
        bool entered = false;
        try
        {
            await workspace.OperationGate.WaitAsync(cancellationToken)
                .ConfigureAwait(false);
            entered = true;
            return await ReloadAfterPartialImageSaveCoreAsync(
                workspace,
                cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return CreateCanceledLoadResult();
        }
        finally
        {
            if (entered)
            {
                workspace.OperationGate.Release();
            }
        }
    }

    private async Task<ConcertWorkspaceLoadResult>
        ReloadAfterPartialImageSaveCoreAsync(
            ConcertWorkspace workspace,
            CancellationToken cancellationToken)
    {
        ConcertSaveBatchResult latest = workspace.LatestSaveResult
            ?? throw new InvalidOperationException(
                "A partial image reload requires the latest save result.");
        ConcertSaveItemResult[] partialImages = latest.Items
            .Where(static item =>
                item.Status == ConcertSaveItemExecutionStatus.PartiallySucceeded
                && item.Kind is
                    ConcertSaveItemKind.Poster or ConcertSaveItemKind.Fanart)
            .ToArray();
        if (!workspace.RequiresReload || partialImages.Length == 0)
        {
            throw new InvalidOperationException(
                "Only a partial image save that requires reload can use this operation.");
        }

        HashSet<ConcertSaveItemKey> partialKeys = partialImages
            .Select(static item => item.ItemKey)
            .ToHashSet();
        Dictionary<ConcertSaveItemKey, ConcertSaveItemResult> latestByKey =
            latest.Items.ToDictionary(static item => item.ItemKey);
        (ImageAssetPurpose Purpose, ImageEditIntent Intent)[] pendingIntents =
            new[] { workspace.Poster, workspace.Fanart }
                .Where(image => image.IsDirty)
                .Select(image => (
                    Image: image,
                    Key: ConcertSaveItemKey.FromImage(image.Purpose)))
                .Where(item =>
                    !partialKeys.Contains(item.Key)
                    && latestByKey.TryGetValue(
                        item.Key,
                        out ConcertSaveItemResult? result)
                    && result.Status is not (
                        ConcertSaveItemExecutionStatus.Succeeded or
                        ConcertSaveItemExecutionStatus.PartiallySucceeded))
                .Select(static item => (item.Image.Purpose, item.Image.State.Intent))
                .ToArray();

        ConcertWorkspaceLoadResult reload = await LoadAsync(
            workspace.RootPath,
            cancellationToken).ConfigureAwait(false);
        if (reload.Workspace is not { } reloadedWorkspace)
        {
            return reload;
        }

        foreach ((ImageAssetPurpose purpose, ImageEditIntent intent) in pendingIntents)
        {
            WorkspaceImage image = reloadedWorkspace.GetImage(purpose);
            image.State = image.State.WithIntent(intent);
        }

        return reload;
    }

    private async Task<ConcertWorkspaceSaveResult?> CheckMediaSetAsync(
        ConcertWorkspace workspace,
        CancellationToken cancellationToken)
    {
        ConcertFolderScanResult scan = await folderScanner.ScanAsync(
            workspace.RootPath,
            cancellationToken).ConfigureAwait(false);
        if (scan.Status == ConcertFolderScanStatus.Canceled)
        {
            return CreateCanceledSaveResult(
                workspace,
                workspace.LatestSaveResult,
                workspace.RequiresReload);
        }

        if (!scan.IsSuccess)
        {
            return CreateSimpleSaveResult(
                ConcertWorkspaceSaveStatus.Failed,
                attemptNumber: 0,
                requiresReload: false);
        }

        bool hasConflict = scan.Session!.ValidationIssues.Any(static issue =>
            issue.Code == ValidationIssueCode.MediaBasenameConflict);
        string[] currentNames = scan.EpisodeFiles
            .Select(static file => file.Episode.VideoFileName)
            .ToArray();
        if (hasConflict
            || currentNames.Length != workspace.InitialMediaFileNames.Count
            || !workspace.InitialMediaFileNames.SetEquals(currentNames))
        {
            workspace.RequiresReload = true;
            return CreateSimpleSaveResult(
                ConcertWorkspaceSaveStatus.MediaChanged,
                attemptNumber: 0,
                requiresReload: true);
        }

        return null;
    }

    private async Task<NfoSaveTargetCandidate> CreateShowTargetAsync(
        WorkspaceShow show,
        CancellationToken cancellationToken)
    {
        NfoDocumentChangeResult candidate;
        try
        {
            if (show.LoadStatus == NfoDocumentLoadStatus.Valid)
            {
                ShowNfoMetadata baseline = show.LoadedBaseline!;
                candidate = await nfoDocumentService.CreateShowUpdateCandidateAsync(
                    show.NfoFilePath,
                    new ShowNfoUpdate(
                        CreateRequiredStringEdit(show.Metadata.Title, baseline.Title),
                        CreateOptionalValueEdit(show.Metadata.Year, baseline.Year),
                        CreateOptionalStringEdit(show.Metadata.Plot, baseline.Plot)),
                    cancellationToken).ConfigureAwait(false);
            }
            else if (show.LoadStatus == NfoDocumentLoadStatus.Missing)
            {
                candidate = CreateShowCandidate(show.Metadata);
            }
            else if (show.IsRebuildRequested && show.InitialSnapshot?.Exists == true)
            {
                candidate = RebaseCandidate(
                    CreateShowCandidate(show.Metadata),
                    show.InitialSnapshot);
            }
            else if (!show.IsDirty)
            {
                candidate = CreateUnchangedCandidate(
                    CreateShowCandidate(show.Metadata));
            }
            else
            {
                candidate = NfoDocumentChangeResult.CreateFailure(
                    MapChangeStatus(show.LoadStatus));
            }
        }
        catch (OperationCanceledException)
        {
            candidate = NfoDocumentChangeResult.CreateFailure(
                NfoDocumentChangeStatus.Canceled);
        }
        catch (ArgumentException)
        {
            candidate = NfoDocumentChangeResult.CreateFailure(
                NfoDocumentChangeStatus.InvalidMetadata);
        }

        return new NfoSaveTargetCandidate(
            show.NfoFilePath,
            candidate,
            show.InitialSnapshot);
    }

    private async Task<NfoSaveTargetCandidate> CreateEpisodeTargetAsync(
        WorkspaceEpisode episode,
        CancellationToken cancellationToken)
    {
        NfoDocumentChangeResult candidate;
        try
        {
            if (episode.LoadStatus == NfoDocumentLoadStatus.Valid)
            {
                EpisodeNfoMetadata baseline = episode.LoadedBaseline!;
                candidate = await nfoDocumentService.CreateEpisodeUpdateCandidateAsync(
                    episode.NfoFilePath,
                    new EpisodeNfoUpdate(
                        CreateRequiredStringEdit(
                            episode.Metadata.Title,
                            baseline.Title),
                        CreateOptionalValueEdit(
                            episode.Metadata.AiredDate,
                            baseline.AiredDate),
                        CreateRequiredNumberEdit(
                            episode.Metadata.SeasonNumber,
                            baseline.SeasonNumber),
                        CreateRequiredNumberEdit(
                            episode.Metadata.EpisodeNumber,
                            baseline.EpisodeNumber),
                        CreateOptionalStringEdit(
                            episode.Metadata.Plot,
                            baseline.Plot)),
                    cancellationToken).ConfigureAwait(false);
            }
            else if (episode.LoadStatus == NfoDocumentLoadStatus.Missing)
            {
                candidate = CreateEpisodeCandidate(episode.Metadata);
            }
            else if (episode.IsRebuildRequested
                && episode.InitialSnapshot?.Exists == true)
            {
                candidate = RebaseCandidate(
                    CreateEpisodeCandidate(episode.Metadata),
                    episode.InitialSnapshot);
            }
            else if (!episode.IsDirty)
            {
                candidate = CreateUnchangedCandidate(
                    CreateEpisodeCandidate(episode.Metadata));
            }
            else
            {
                candidate = NfoDocumentChangeResult.CreateFailure(
                    MapChangeStatus(episode.LoadStatus));
            }
        }
        catch (OperationCanceledException)
        {
            candidate = NfoDocumentChangeResult.CreateFailure(
                NfoDocumentChangeStatus.Canceled);
        }
        catch (ArgumentException)
        {
            candidate = NfoDocumentChangeResult.CreateFailure(
                NfoDocumentChangeStatus.InvalidMetadata);
        }

        return new NfoSaveTargetCandidate(
            episode.NfoFilePath,
            candidate,
            episode.InitialSnapshot);
    }

    private NfoDocumentChangeResult CreateShowCandidate(ShowMetadata metadata)
    {
        try
        {
            return nfoDocumentService.CreateShowCandidate(
                new ShowNfoMetadata(metadata.Title, metadata.Year, metadata.Plot));
        }
        catch (ArgumentException)
        {
            return NfoDocumentChangeResult.CreateFailure(
                NfoDocumentChangeStatus.InvalidMetadata);
        }
    }

    private NfoDocumentChangeResult CreateEpisodeCandidate(EpisodeMetadata metadata)
    {
        try
        {
            return nfoDocumentService.CreateEpisodeCandidate(
                new EpisodeNfoMetadata(
                    metadata.Title,
                    metadata.AiredDate,
                    metadata.SeasonNumber,
                    metadata.EpisodeNumber,
                    metadata.Plot));
        }
        catch (ArgumentException)
        {
            return NfoDocumentChangeResult.CreateFailure(
                NfoDocumentChangeStatus.InvalidMetadata);
        }
    }

    private static NfoDocumentChangeResult RebaseCandidate(
        NfoDocumentChangeResult candidate,
        NfoFileSnapshot sourceSnapshot)
    {
        if (!candidate.IsSuccess)
        {
            return candidate;
        }

        return NfoDocumentChangeResult.CreateSuccess(
            candidate.Status,
            candidate.CandidateContent,
            candidate.CandidateFormat!,
            candidate.Warnings,
            sourceSnapshot);
    }

    private static NfoDocumentChangeResult CreateUnchangedCandidate(
        NfoDocumentChangeResult candidate)
    {
        if (!candidate.IsSuccess)
        {
            return candidate;
        }

        return NfoDocumentChangeResult.CreateSuccess(
            NfoDocumentChangeStatus.Unchanged,
            candidate.CandidateContent,
            candidate.CandidateFormat!,
            candidate.Warnings,
            candidate.SourceSnapshot);
    }

    private void PrepareEdit(ConcertWorkspace workspace)
    {
        EnsureCanEdit(workspace);
        InvalidateAttempt(workspace);
    }

    private void EnsureCanEdit(ConcertWorkspace workspace)
    {
        EnsureOwned(workspace);
        if (!workspace.CanEdit)
        {
            throw new InvalidOperationException(
                "The workspace must reload before further editing.");
        }
    }

    private void EnsureOwned(ConcertWorkspace workspace)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        if (!workspace.IsOwnedBy(serviceId))
        {
            throw new ArgumentException(
                "The workspace was created by a different service.",
                nameof(workspace));
        }
    }

    private static void InvalidateAttempt(ConcertWorkspace workspace)
    {
        if (workspace.HasCommittedItems)
        {
            throw new InvalidOperationException(
                "A workspace with committed items must reload before editing.");
        }

        workspace.CurrentSavePlan = null;
        workspace.LatestSaveResult = null;
    }

    private void RefreshValidation(ConcertWorkspace workspace)
    {
        workspace.SetValidationIssues(BuildValidationIssues(
            workspace.Session,
            workspace.NumberingIssues));
    }

    private ReadOnlyCollection<ValidationIssue> BuildValidationIssues(
        ConcertEditSession session,
        IEnumerable<ValidationIssue> numberingIssues)
    {
        ValidationIssue[] issues =
        [
            .. session.ValidationIssues,
            .. numberingIssues,
            .. numberingService.FindNumberConflicts(session),
            .. metadataValidationService.Validate(session),
        ];
        return Array.AsReadOnly(issues.Distinct().ToArray());
    }

    private static ConcertWorkspaceLoadResult CreateScanFailure(
        ConcertFolderScanStatus status)
    {
        if (status == ConcertFolderScanStatus.Canceled)
        {
            return CreateCanceledLoadResult();
        }

        ConcertWorkspaceProblemCode code = status switch
        {
            ConcertFolderScanStatus.DirectoryNotFound =>
                ConcertWorkspaceProblemCode.DirectoryNotFound,
            ConcertFolderScanStatus.PathIsNotDirectory =>
                ConcertWorkspaceProblemCode.PathIsNotDirectory,
            _ => ConcertWorkspaceProblemCode.DirectoryAccessFailed,
        };
        return ConcertWorkspaceLoadResult.Failed(
            ConcertWorkspaceLoadStatus.ScanFailed,
            [CreateWorkspaceProblem(code, ConcertWorkspaceRecoveryAction.SelectFolder)]);
    }

    private static ConcertWorkspaceLoadResult CreateCanceledLoadResult()
    {
        return ConcertWorkspaceLoadResult.Failed(
            ConcertWorkspaceLoadStatus.Canceled,
            [CreateWorkspaceProblem(
                ConcertWorkspaceProblemCode.Canceled,
                ConcertWorkspaceRecoveryAction.Reload)]);
    }

    private static ConcertWorkspaceProblem CreateWorkspaceProblem(
        ConcertWorkspaceProblemCode code,
        ConcertWorkspaceRecoveryAction action)
    {
        return new ConcertWorkspaceProblem(
            code,
            ConcertWorkspaceProblemScope.Workspace,
            recoveryActions: [action]);
    }

    private static ShowMetadata CreateShowMetadata(
        string rootPath,
        NfoDocumentLoadResult<ShowNfoMetadata> load)
    {
        ShowNfoMetadata? loaded = load.Metadata;
        string title = load.IsValid
            ? loaded!.Title ?? string.Empty
            : Path.GetFileName(rootPath);
        return new ShowMetadata(title)
        {
            Year = load.IsValid ? loaded!.Year : null,
            Plot = load.IsValid ? loaded!.Plot : null,
        };
    }

    private static EpisodeMetadata CreateEpisodeMetadata(
        EpisodeMetadata scannedEpisode,
        NfoDocumentLoadResult<EpisodeNfoMetadata> load)
    {
        EpisodeNfoMetadata? loaded = load.Metadata;
        var metadata = load.IsValid
            ? new EpisodeMetadata(
                scannedEpisode.FilenameInfo,
                loaded!.Title ?? string.Empty,
                loaded.AiredDate)
            : new EpisodeMetadata(scannedEpisode.FilenameInfo);
        if (load.IsValid)
        {
            metadata.SeasonNumber = loaded!.SeasonNumber;
            metadata.EpisodeNumber = loaded.EpisodeNumber;
            metadata.Plot = loaded.Plot;
        }

        return metadata;
    }

    private static List<ConcertWorkspaceProblem> BuildLoadProblems(
        WorkspaceShow show,
        IEnumerable<WorkspaceEpisode> episodes,
        ImageScanStatus imageStatus)
    {
        var problems = new List<ConcertWorkspaceProblem>();
        AddNfoProblems(
            problems,
            show.Id,
            ConcertWorkspaceProblemScope.Show,
            show.LoadStatus,
            show.Warnings);
        foreach (WorkspaceEpisode episode in episodes)
        {
            AddNfoProblems(
                problems,
                episode.Id,
                ConcertWorkspaceProblemScope.Episode,
                episode.LoadStatus,
                episode.Warnings);
        }

        ConcertWorkspaceProblemCode? imageCode = imageStatus switch
        {
            ImageScanStatus.Success => null,
            ImageScanStatus.PathNotAllowed =>
                ConcertWorkspaceProblemCode.ImagePathNotAllowed,
            ImageScanStatus.DirectoryNotFound =>
                ConcertWorkspaceProblemCode.ImageDirectoryNotFound,
            ImageScanStatus.AccessDenied =>
                ConcertWorkspaceProblemCode.ImageAccessDenied,
            _ => ConcertWorkspaceProblemCode.ImageAccessFailed,
        };
        if (imageCode.HasValue)
        {
            problems.Add(CreateWorkspaceProblem(
                imageCode.Value,
                ConcertWorkspaceRecoveryAction.Reload));
        }

        return problems;
    }

    private static void AddNfoProblems(
        List<ConcertWorkspaceProblem> problems,
        Guid itemId,
        ConcertWorkspaceProblemScope scope,
        NfoDocumentLoadStatus status,
        IEnumerable<NfoLoadWarning> warnings)
    {
        ConcertWorkspaceProblemCode? code = status switch
        {
            NfoDocumentLoadStatus.Valid or NfoDocumentLoadStatus.Missing => null,
            NfoDocumentLoadStatus.MalformedXml =>
                ConcertWorkspaceProblemCode.NfoMalformedXml,
            NfoDocumentLoadStatus.UnexpectedRootElement =>
                ConcertWorkspaceProblemCode.NfoUnexpectedRootElement,
            NfoDocumentLoadStatus.NamespaceNotSupported =>
                ConcertWorkspaceProblemCode.NfoNamespaceNotSupported,
            NfoDocumentLoadStatus.UnsupportedEncoding =>
                ConcertWorkspaceProblemCode.NfoUnsupportedEncoding,
            _ => ConcertWorkspaceProblemCode.NfoAccessFailed,
        };
        if (code.HasValue)
        {
            bool canRebuild = status is
                NfoDocumentLoadStatus.MalformedXml or
                NfoDocumentLoadStatus.UnexpectedRootElement or
                NfoDocumentLoadStatus.NamespaceNotSupported or
                NfoDocumentLoadStatus.UnsupportedEncoding;
            problems.Add(new ConcertWorkspaceProblem(
                code.Value,
                scope,
                itemId,
                canRebuild
                    ? [
                        ConcertWorkspaceRecoveryAction.Rebuild,
                        ConcertWorkspaceRecoveryAction.Reload,
                    ]
                    : [ConcertWorkspaceRecoveryAction.Reload]));
        }

        foreach (NfoLoadWarning warning in warnings)
        {
            problems.Add(new ConcertWorkspaceProblem(
                warning.Code == NfoLoadWarningCode.DuplicateManagedElement
                    ? ConcertWorkspaceProblemCode.DuplicateManagedElement
                    : ConcertWorkspaceProblemCode.InvalidManagedValue,
                scope,
                itemId));
        }
    }

    private static bool CanRebuild(
        NfoDocumentLoadStatus status,
        NfoFileSnapshot? snapshot)
    {
        return snapshot?.Exists == true && status is
            NfoDocumentLoadStatus.MalformedXml or
            NfoDocumentLoadStatus.UnexpectedRootElement or
            NfoDocumentLoadStatus.NamespaceNotSupported or
            NfoDocumentLoadStatus.UnsupportedEncoding;
    }

    private static bool IsCurrentImageSource(
        string rootPath,
        ImageEditState state,
        string sourceFilePath,
        ImageInspectionResult inspection)
    {
        if (state.CurrentAssets.Count != 1
            || !string.Equals(
                state.CurrentAssets[0].FileName,
                inspection.CanonicalFileName,
                StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        try
        {
            string currentPath = Path.GetFullPath(
                Path.Combine(rootPath, state.CurrentAssets[0].FileName));
            return string.Equals(
                currentPath,
                Path.GetFullPath(sourceFilePath),
                StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception exception) when (
            exception is ArgumentException or NotSupportedException or IOException)
        {
            return false;
        }
    }

    private static string CreateDirectChildPath(string rootPath, string fileName)
    {
        string normalizedRoot = Path.TrimEndingDirectorySeparator(
            Path.GetFullPath(rootPath));
        string path = Path.GetFullPath(Path.Combine(normalizedRoot, fileName));
        string? directory = Path.GetDirectoryName(path);
        if (directory is null
            || !string.Equals(
                normalizedRoot,
                Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory)),
                StringComparison.OrdinalIgnoreCase))
        {
            throw new IOException("The derived NFO path is outside the workspace root.");
        }

        return path;
    }

    private static NfoFieldEdit<string> CreateRequiredStringEdit(
        string current,
        string? baseline)
    {
        return string.Equals(current, baseline, StringComparison.Ordinal)
            ? NfoFieldEdit.Unchanged<string>()
            : NfoFieldEdit.Set(current);
    }

    private static NfoFieldEdit<string> CreateOptionalStringEdit(
        string? current,
        string? baseline)
    {
        if (string.Equals(current, baseline, StringComparison.Ordinal))
        {
            return NfoFieldEdit.Unchanged<string>();
        }

        return string.IsNullOrEmpty(current)
            ? NfoFieldEdit.Clear<string>()
            : NfoFieldEdit.Set(current);
    }

    private static NfoFieldEdit<T> CreateOptionalValueEdit<T>(
        T? current,
        T? baseline)
        where T : struct
    {
        if (EqualityComparer<T?>.Default.Equals(current, baseline))
        {
            return NfoFieldEdit.Unchanged<T>();
        }

        return current.HasValue
            ? NfoFieldEdit.Set(current.Value)
            : NfoFieldEdit.Clear<T>();
    }

    private static NfoFieldEdit<int> CreateRequiredNumberEdit(
        int? current,
        int? baseline)
    {
        if (current == baseline || !current.HasValue)
        {
            return NfoFieldEdit.Unchanged<int>();
        }

        return NfoFieldEdit.Set(current.Value);
    }

    private static NfoDocumentChangeStatus MapChangeStatus(
        NfoDocumentLoadStatus status)
    {
        return status switch
        {
            NfoDocumentLoadStatus.Missing => NfoDocumentChangeStatus.Missing,
            NfoDocumentLoadStatus.MalformedXml =>
                NfoDocumentChangeStatus.MalformedXml,
            NfoDocumentLoadStatus.UnexpectedRootElement =>
                NfoDocumentChangeStatus.UnexpectedRootElement,
            NfoDocumentLoadStatus.NamespaceNotSupported =>
                NfoDocumentChangeStatus.NamespaceNotSupported,
            NfoDocumentLoadStatus.UnsupportedEncoding =>
                NfoDocumentChangeStatus.UnsupportedEncoding,
            NfoDocumentLoadStatus.Canceled => NfoDocumentChangeStatus.Canceled,
            _ => NfoDocumentChangeStatus.AccessFailed,
        };
    }

    private static void ApplyCompletedItems(
        ConcertWorkspace workspace,
        ConcertSaveBatchResult batchResult)
    {
        foreach (ConcertSaveItemResult item in batchResult.Items)
        {
            if (item.Status is not (
                ConcertSaveItemExecutionStatus.Succeeded or
                ConcertSaveItemExecutionStatus.PartiallySucceeded))
            {
                continue;
            }

            workspace.MarkSaved(item.ItemKey);
            workspace.HasCommittedItems = true;
            if (item.Status == ConcertSaveItemExecutionStatus.PartiallySucceeded
                && item.Kind is
                    ConcertSaveItemKind.Poster or ConcertSaveItemKind.Fanart)
            {
                workspace.RequiresReload = true;
            }
        }
    }

    private static ConcertWorkspaceSaveResult MapSaveResult(
        ConcertWorkspace workspace,
        ConcertSaveBatchResult batchResult)
    {
        ConcertWorkspaceSaveItemResult[] items = batchResult.Items
            .Select(item => new ConcertWorkspaceSaveItemResult(
                workspace.GetItemId(item.ItemKey),
                item.Kind,
                item.Status,
                item.Problems.Select(problem => MapProblem(workspace, problem))))
            .ToArray();
        ConcertWorkspaceSaveProblem[] problems = batchResult.Problems
            .Select(problem => MapProblem(workspace, problem))
            .ToArray();
        return new ConcertWorkspaceSaveResult(
            MapSaveStatus(batchResult.Status),
            batchResult.AttemptNumber,
            items,
            problems,
            workspace.RequiresReload);
    }

    private static ConcertWorkspaceSaveProblem MapProblem(
        ConcertWorkspace workspace,
        ConcertSaveProblem problem)
    {
        return new ConcertWorkspaceSaveProblem(
            problem.Code,
            problem.Scope,
            problem.ItemKey.HasValue
                ? workspace.GetItemId(problem.ItemKey.Value)
                : null,
            problem.RecoveryActions);
    }

    private static ConcertWorkspaceSaveStatus MapSaveStatus(
        ConcertSaveBatchStatus status)
    {
        return status switch
        {
            ConcertSaveBatchStatus.NothingToSave =>
                ConcertWorkspaceSaveStatus.NothingToSave,
            ConcertSaveBatchStatus.Succeeded => ConcertWorkspaceSaveStatus.Succeeded,
            ConcertSaveBatchStatus.PartiallySucceeded =>
                ConcertWorkspaceSaveStatus.PartiallySucceeded,
            ConcertSaveBatchStatus.Conflict => ConcertWorkspaceSaveStatus.Conflict,
            ConcertSaveBatchStatus.Canceled => ConcertWorkspaceSaveStatus.Canceled,
            _ => ConcertWorkspaceSaveStatus.Failed,
        };
    }

    private static ConcertWorkspaceSaveResult CreateSimpleSaveResult(
        ConcertWorkspaceSaveStatus status,
        int attemptNumber,
        bool requiresReload)
    {
        return new ConcertWorkspaceSaveResult(
            status,
            attemptNumber,
            items: [],
            problems: [],
            requiresReload);
    }

    private static ConcertWorkspaceSaveResult CreateCanceledSaveResult(
        ConcertWorkspace workspace,
        ConcertSaveBatchResult? previousResult,
        bool requiresReload)
    {
        ConcertWorkspaceSaveItemResult[] items = previousResult?.Items
            .Select(item => new ConcertWorkspaceSaveItemResult(
                workspace.GetItemId(item.ItemKey),
                item.Kind,
                item.Status,
                item.Problems.Select(problem => MapProblem(workspace, problem))))
            .ToArray() ?? [];
        ConcertWorkspaceSaveProblem[] previousProblems = previousResult?.Problems
            .Select(problem => MapProblem(workspace, problem))
            .ToArray() ?? [];
        ConcertWorkspaceSaveProblem[] problems =
        [
            .. previousProblems,
            new ConcertWorkspaceSaveProblem(
                ConcertSaveProblemCode.Canceled,
                ConcertSaveProblemScope.Batch,
                itemId: null,
                recoveryActions: []),
        ];
        return new ConcertWorkspaceSaveResult(
            ConcertWorkspaceSaveStatus.Canceled,
            previousResult?.AttemptNumber ?? 0,
            items,
            problems,
            requiresReload);
    }

    private static ConcertSaveItemKey GetSaveItemKey(
        ConcertWorkspace workspace,
        Guid itemId)
    {
        if (!workspace.TryGetSaveItemKey(itemId, out ConcertSaveItemKey itemKey))
        {
            throw new ArgumentException(
                "The save item identity does not belong to this workspace.",
                nameof(itemId));
        }

        return itemKey;
    }
}
