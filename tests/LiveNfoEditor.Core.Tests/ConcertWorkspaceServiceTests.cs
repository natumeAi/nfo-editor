using LiveNfoEditor.Core.Images;
using LiveNfoEditor.Core.Models;
using LiveNfoEditor.Core.Nfo;
using LiveNfoEditor.Core.Numbering;
using LiveNfoEditor.Core.Parsing;
using LiveNfoEditor.Core.Saving;
using LiveNfoEditor.Core.Scanning;
using LiveNfoEditor.Core.Validation;
using LiveNfoEditor.Core.Workspace;

namespace LiveNfoEditor.Core.Tests;

public sealed class ConcertWorkspaceServiceTests
{
    private const string RootPath = @"G:\Fixtures\Concert";
    private static readonly NfoDocumentFormat DocumentFormat = new(
        NfoTextEncoding.Utf8,
        HasByteOrderMark: false,
        NfoNewLineStyle.Lf);

    [Fact]
    public async Task LoadAsyncStopsBeforeNfoReadsAndReturnsBothConflictNames()
    {
        TestContext context = new();
        context.Scanner.Enqueue(CreateScan(
            "Concert DAY1 PART1.mkv",
            "concert day1 part1.STRM"));

        ConcertWorkspaceLoadResult result = await context.Service.LoadAsync(
            RootPath,
            CancellationToken.None);

        Assert.Equal(
            ConcertWorkspaceLoadStatus.MediaBasenameConflict,
            result.Status);
        Assert.Equal(
            ["Concert DAY1 PART1.mkv", "concert day1 part1.STRM"],
            result.MediaConflictFileNames);
        Assert.Equal(0, context.NfoDocumentService.ShowLoadCount);
        Assert.Equal(0, context.NfoDocumentService.EpisodeLoadCount);
        Assert.Equal(0, context.ImageScanner.ScanCount);
    }

    [Fact]
    public async Task LoadAsyncReconstructsGroupedMixedDateBaselineBeforeSessionCreation()
    {
        TestContext context = CreateDefaultContext(
            "Concert DAY1 PART1.mkv",
            "Concert DAY1 PART2.strm");
        context.NfoDocumentService.SetEpisodeLoad(
            GetNfoPath("Concert DAY1 PART1.mkv"),
            ValidEpisode(
                "Part 1",
                new DateOnly(2025, 1, 1),
                season: 1,
                episode: 1,
                Snapshot('1')));
        context.NfoDocumentService.SetEpisodeLoad(
            GetNfoPath("Concert DAY1 PART2.strm"),
            ValidEpisode(
                "Part 2",
                new DateOnly(2025, 1, 2),
                season: 1,
                episode: 2,
                Snapshot('2')));

        ConcertWorkspace workspace = await LoadWorkspaceAsync(context);

        WorkspaceDayGroup group = Assert.Single(workspace.DayGroups);
        Assert.Equal(DayDateValueKind.Mixed, group.LoadedValueKind);
        Assert.Equal(DayDateValueKind.Mixed, group.CurrentValueKind);
        Assert.Equal(DayDateEditKind.Unchanged, group.EditKind);
        Assert.All(workspace.Episodes, static episode => Assert.False(episode.IsDirty));
    }

    [Fact]
    public async Task ValidEpisodeWithLoadedNullNumbersIsDirtyAfterAssignment()
    {
        TestContext context = CreateDefaultContext("Concert DAY1.mkv");
        context.NfoDocumentService.SetEpisodeLoad(
            GetNfoPath("Concert DAY1.mkv"),
            ValidEpisode(
                "Episode",
                airedDate: null,
                season: null,
                episode: null,
                Snapshot('3')));

        ConcertWorkspace workspace = await LoadWorkspaceAsync(context);

        WorkspaceEpisode episode = Assert.Single(workspace.Episodes);
        Assert.Equal(1, episode.SeasonNumber);
        Assert.Equal(1, episode.EpisodeNumber);
        Assert.True(episode.IsDirty);
    }

    [Fact]
    public async Task CorruptEpisodeCapturesEditableBaselineAfterNumbering()
    {
        TestContext context = CreateDefaultContext("Concert DAY1.mkv");
        context.NfoDocumentService.SetEpisodeLoad(
            GetNfoPath("Concert DAY1.mkv"),
            NfoDocumentLoadResult.CreateFailure<EpisodeNfoMetadata>(
                NfoDocumentLoadStatus.MalformedXml,
                Snapshot('4')));

        ConcertWorkspace workspace = await LoadWorkspaceAsync(context);

        WorkspaceEpisode episode = Assert.Single(workspace.Episodes);
        Assert.Equal(1, episode.SeasonNumber);
        Assert.Equal(1, episode.EpisodeNumber);
        Assert.False(episode.IsDirty);
        Assert.False(workspace.IsDirty);
    }

    [Theory]
    [InlineData(NfoDocumentLoadStatus.MalformedXml)]
    [InlineData(NfoDocumentLoadStatus.UnexpectedRootElement)]
    [InlineData(NfoDocumentLoadStatus.NamespaceNotSupported)]
    [InlineData(NfoDocumentLoadStatus.UnsupportedEncoding)]
    [InlineData(NfoDocumentLoadStatus.AccessFailed)]
    public async Task UnchangedUnreadableEpisodeDoesNotBlockAnotherEpisodeSave(
        NfoDocumentLoadStatus loadStatus)
    {
        TestContext context = CreateDefaultContext(
            "Concert DAY1.mkv",
            "Concert DAY2.mkv");
        context.NfoDocumentService.SetEpisodeLoad(
            GetNfoPath("Concert DAY1.mkv"),
            NfoDocumentLoadResult.CreateFailure<EpisodeNfoMetadata>(
                loadStatus,
                loadStatus == NfoDocumentLoadStatus.AccessFailed
                    ? null
                    : Snapshot('D')));
        ConcertWorkspace workspace = await LoadWorkspaceAsync(context);
        WorkspaceEpisode editedEpisode = workspace.Episodes[1];
        context.Service.SetEpisodeTitle(
            workspace,
            editedEpisode.Id,
            "Changed second episode");

        ConcertWorkspaceSaveResult result = await context.Service.SaveAsync(
            workspace,
            CancellationToken.None);

        Assert.Equal(ConcertWorkspaceSaveStatus.Succeeded, result.Status);
        ConcertWorkspaceSaveItemResult savedItem = Assert.Single(result.Items);
        Assert.Equal(editedEpisode.Id, savedItem.ItemId);
        Assert.Equal(
            NfoDocumentChangeStatus.Unchanged,
            context.SavePlanService.LastEpisodeTargets[0].Candidate.Status);
        Assert.Equal(
            NfoDocumentChangeStatus.Updated,
            context.SavePlanService.LastEpisodeTargets[1].Candidate.Status);
        Assert.False(workspace.Episodes[0].IsDirty);
    }

    [Fact]
    public async Task UnchangedAccessFailedShowDoesNotBlockEpisodeSave()
    {
        TestContext context = CreateDefaultContext("Concert DAY1.mkv");
        context.NfoDocumentService.ShowLoadResult =
            NfoDocumentLoadResult.CreateFailure<ShowNfoMetadata>(
                NfoDocumentLoadStatus.AccessFailed);
        ConcertWorkspace workspace = await LoadWorkspaceAsync(context);
        WorkspaceEpisode episode = Assert.Single(workspace.Episodes);
        context.Service.SetEpisodeTitle(workspace, episode.Id, "Changed episode");

        ConcertWorkspaceSaveResult result = await context.Service.SaveAsync(
            workspace,
            CancellationToken.None);

        Assert.Equal(ConcertWorkspaceSaveStatus.Succeeded, result.Status);
        Assert.Equal(
            NfoDocumentChangeStatus.Unchanged,
            context.SavePlanService.LastShowTarget!.Candidate.Status);
        Assert.Equal(episode.Id, Assert.Single(result.Items).ItemId);
    }

    [Fact]
    public async Task MissingEpisodeStillCreatesANewNfoTarget()
    {
        TestContext context = CreateDefaultContext("Concert DAY1.mkv");
        context.NfoDocumentService.SetEpisodeLoad(
            GetNfoPath("Concert DAY1.mkv"),
            NfoDocumentLoadResult.CreateFailure<EpisodeNfoMetadata>(
                NfoDocumentLoadStatus.Missing,
                NfoFileSnapshot.Missing));
        ConcertWorkspace workspace = await LoadWorkspaceAsync(context);

        ConcertWorkspaceSaveResult result = await context.Service.SaveAsync(
            workspace,
            CancellationToken.None);

        Assert.Equal(ConcertWorkspaceSaveStatus.Succeeded, result.Status);
        Assert.Equal(
            NfoDocumentChangeStatus.Created,
            Assert.Single(context.SavePlanService.LastEpisodeTargets)
                .Candidate.Status);
        Assert.Equal(
            Assert.Single(workspace.Episodes).Id,
            Assert.Single(result.Items).ItemId);
    }

    [Fact]
    public async Task EditingBackToLoadedValueClearsDirtyState()
    {
        TestContext context = CreateDefaultContext("Concert DAY1.mkv");
        ConcertWorkspace workspace = await LoadWorkspaceAsync(context);
        WorkspaceEpisode episode = Assert.Single(workspace.Episodes);

        context.Service.SetEpisodeTitle(workspace, episode.Id, "Changed");
        Assert.True(episode.IsDirty);
        Assert.True(workspace.IsDirty);

        context.Service.SetEpisodeTitle(workspace, episode.Id, "Episode 1");
        Assert.False(episode.IsDirty);
        Assert.False(workspace.IsDirty);
    }

    [Fact]
    public async Task EpisodePlotUsesLoadedBaselineAndProducesAnUpdateOnlyWhenEdited()
    {
        TestContext context = CreateDefaultContext("Concert DAY1.mkv");
        context.NfoDocumentService.SetEpisodeLoad(
            GetNfoPath("Concert DAY1.mkv"),
            ValidEpisode(
                "Episode 1",
                airedDate: null,
                season: 1,
                episode: 1,
                Snapshot('A'),
                plot: "Loaded plot"));
        ConcertWorkspace workspace = await LoadWorkspaceAsync(context);
        WorkspaceEpisode episode = Assert.Single(workspace.Episodes);

        Assert.Equal("Loaded plot", episode.Plot);
        Assert.False(episode.IsDirty);

        context.Service.SetEpisodePlot(workspace, episode.Id, "Edited plot");
        Assert.True(episode.IsDirty);

        ConcertWorkspaceSaveResult result = await context.Service.SaveAsync(
            workspace,
            CancellationToken.None);

        Assert.Equal(ConcertWorkspaceSaveStatus.Succeeded, result.Status);
        Assert.Equal(NfoFieldEditKind.Set, context.NfoDocumentService.LastEpisodeUpdate?.Plot.Kind);
        Assert.Equal("Edited plot", context.NfoDocumentService.LastEpisodeUpdate?.Plot.Value);
        Assert.False(episode.IsDirty);
    }

    [Fact]
    public async Task SaveAsyncPreservesInitialAndCandidateSourceSnapshotsForUnifiedPlan()
    {
        NfoFileSnapshot initialSnapshot = Snapshot('5');
        NfoFileSnapshot candidateSourceSnapshot = Snapshot('6');
        TestContext context = CreateDefaultContext("Concert DAY1.mkv");
        context.NfoDocumentService.ShowLoadResult = ValidShow(
            "Concert",
            initialSnapshot);
        context.NfoDocumentService.UpdateCandidateSourceSnapshot =
            candidateSourceSnapshot;
        ConcertWorkspace workspace = await LoadWorkspaceAsync(context);
        context.Service.SetShowTitle(workspace, "Changed show");

        ConcertWorkspaceSaveResult result = await context.Service.SaveAsync(
            workspace,
            CancellationToken.None);

        Assert.Equal(ConcertWorkspaceSaveStatus.Succeeded, result.Status);
        Assert.Equal(1, context.SavePlanService.CallCount);
        Assert.Equal(1, context.SaveOrchestrator.SaveCount);
        NfoSaveTargetCandidate target = context.SavePlanService.LastShowTarget!;
        Assert.Same(initialSnapshot, target.InitialSnapshot);
        Assert.Same(candidateSourceSnapshot, target.Candidate.SourceSnapshot);
        Assert.False(workspace.Show.IsDirty);
    }

    [Fact]
    public async Task InvalidEditedMetadataBecomesStructuredUnifiedPlanFailure()
    {
        TestContext context = CreateDefaultContext("Concert DAY1.mkv");
        ConcertWorkspace workspace = await LoadWorkspaceAsync(context);
        context.Service.SetShowTitle(workspace, " ");

        ConcertWorkspaceSaveResult result = await context.Service.SaveAsync(
            workspace,
            CancellationToken.None);

        Assert.Equal(ConcertWorkspaceSaveStatus.Failed, result.Status);
        Assert.Contains(
            result.Problems,
            static problem => problem.Code == ConcertSaveProblemCode.InvalidMetadata);
        Assert.Equal(1, context.SavePlanService.CallCount);
        Assert.Equal(1, context.SaveOrchestrator.SaveCount);

        ConcertWorkspaceSaveResult repeated = await context.Service.SaveAsync(
            workspace,
            CancellationToken.None);

        Assert.Equal(ConcertWorkspaceSaveStatus.Failed, repeated.Status);
        Assert.Equal(2, context.SavePlanService.CallCount);
        Assert.Equal(2, context.SaveOrchestrator.SaveCount);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            context.Service.RetryAsync(
                workspace,
                [workspace.Show.Id],
                forceOverwriteItemIds: null,
                CancellationToken.None));
    }

    [Fact]
    public async Task RebuildRebasesNewCandidateBeforeUnifiedSave()
    {
        NfoFileSnapshot corruptSnapshot = Snapshot('7');
        TestContext context = CreateDefaultContext("Concert DAY1.mkv");
        context.NfoDocumentService.ShowLoadResult =
            NfoDocumentLoadResult.CreateFailure<ShowNfoMetadata>(
                NfoDocumentLoadStatus.MalformedXml,
                corruptSnapshot);
        ConcertWorkspace workspace = await LoadWorkspaceAsync(context);

        Assert.True(context.Service.RequestNfoRebuild(workspace, workspace.Show.Id));
        ConcertWorkspaceSaveResult result = await context.Service.SaveAsync(
            workspace,
            CancellationToken.None);

        Assert.Equal(ConcertWorkspaceSaveStatus.Succeeded, result.Status);
        NfoSaveTargetCandidate target = context.SavePlanService.LastShowTarget!;
        Assert.Same(corruptSnapshot, target.InitialSnapshot);
        Assert.Same(corruptSnapshot, target.Candidate.SourceSnapshot);
        Assert.Equal(NfoDocumentChangeStatus.Created, target.Candidate.Status);
    }

    [Fact]
    public async Task SaveAsyncBlocksOnMediaSetDriftWithoutCreatingPlan()
    {
        TestContext context = CreateDefaultContext("Concert DAY1.mkv");
        ConcertWorkspace workspace = await LoadWorkspaceAsync(context);
        context.Service.SetShowTitle(workspace, "Changed show");
        context.Scanner.ReplacePending(CreateScan(
            "Concert DAY1.mkv",
            "Concert DAY2.strm"));

        ConcertWorkspaceSaveResult result = await context.Service.SaveAsync(
            workspace,
            CancellationToken.None);

        Assert.Equal(ConcertWorkspaceSaveStatus.MediaChanged, result.Status);
        Assert.True(result.RequiresReload);
        Assert.True(workspace.RequiresReload);
        Assert.Equal(0, context.SavePlanService.CallCount);
        Assert.Equal(0, context.SaveOrchestrator.SaveCount);
        Assert.Equal(1, context.NfoDocumentService.EpisodeLoadCount);
    }

    [Fact]
    public async Task RetryUsesExactLatestResultAndAppliesSelectedForceOverwrite()
    {
        TestContext context = CreateDefaultContext("Concert DAY1.mkv");
        context.NfoSaveOrchestrator.FailFirstItemWithConflict = true;
        ConcertWorkspace workspace = await LoadWorkspaceAsync(context);
        context.Service.SetShowTitle(workspace, "Changed show");

        ConcertWorkspaceSaveResult first = await context.Service.SaveAsync(
            workspace,
            CancellationToken.None);
        Assert.Equal(ConcertWorkspaceSaveStatus.Conflict, first.Status);
        Assert.True(workspace.Show.IsDirty);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            context.Service.RetryAsync(
                workspace,
                [workspace.Show.Id],
                forceOverwriteItemIds: null,
                CancellationToken.None));

        ConcertWorkspaceSaveResult retry = await context.Service.RetryAsync(
            workspace,
            [workspace.Show.Id],
            [workspace.Show.Id],
            CancellationToken.None);

        Assert.Equal(ConcertWorkspaceSaveStatus.Succeeded, retry.Status);
        Assert.True(context.SaveOrchestrator.RetryUsedExactLatestResult);
        NfoSaveRetryRequest request = context.NfoSaveOrchestrator.LastRetryRequest!;
        NfoSaveItemKey key = Assert.Single(request.ItemKeys);
        Assert.Equal(
            NfoSaveConflictResolution.ForceOverwrite,
            request.ConflictResolutionOverrides[key]);
        Assert.False(workspace.Show.IsDirty);
    }

    [Fact]
    public async Task NfoPartialSuccessClearsOnlySucceededDirtyAndBlocksFurtherEditing()
    {
        TestContext context = CreateDefaultContext("Concert DAY1.mkv");
        context.NfoSaveOrchestrator.ConflictItemIndex = 1;
        ConcertWorkspace workspace = await LoadWorkspaceAsync(context);
        WorkspaceEpisode episode = Assert.Single(workspace.Episodes);
        context.Service.SetShowTitle(workspace, "Changed show");
        context.Service.SetEpisodeTitle(workspace, episode.Id, "Changed episode");

        ConcertWorkspaceSaveResult first = await context.Service.SaveAsync(
            workspace,
            CancellationToken.None);

        Assert.Equal(ConcertWorkspaceSaveStatus.PartiallySucceeded, first.Status);
        Assert.False(workspace.Show.IsDirty);
        Assert.True(episode.IsDirty);
        Assert.Throws<InvalidOperationException>(
            () => context.Service.SetEpisodeTitle(workspace, episode.Id, "Blocked"));

        ConcertWorkspaceSaveResult retry = await context.Service.RetryAsync(
            workspace,
            [episode.Id],
            [episode.Id],
            CancellationToken.None);
        Assert.Equal(ConcertWorkspaceSaveStatus.Succeeded, retry.Status);
        Assert.False(episode.IsDirty);
        Assert.Equal(
            new NfoSaveItemKey(NfoDocumentKind.Episode, index: 0),
            Assert.Single(context.NfoSaveOrchestrator.LastRetryRequest!.ItemKeys));
    }

    [Fact]
    public async Task EditingAfterZeroSuccessDiscardsAttemptAndCreatesANewPlan()
    {
        TestContext context = CreateDefaultContext("Concert DAY1.mkv");
        context.NfoSaveOrchestrator.FailFirstItemWithConflict = true;
        ConcertWorkspace workspace = await LoadWorkspaceAsync(context);
        context.Service.SetShowTitle(workspace, "First edit");
        ConcertWorkspaceSaveResult first = await context.Service.SaveAsync(
            workspace,
            CancellationToken.None);
        Assert.Equal(ConcertWorkspaceSaveStatus.Conflict, first.Status);

        context.NfoSaveOrchestrator.FailFirstItemWithConflict = false;
        context.Scanner.Enqueue(CreateScan("Concert DAY1.mkv"));
        context.Service.SetShowTitle(workspace, "Second edit");
        ConcertWorkspaceSaveResult second = await context.Service.SaveAsync(
            workspace,
            CancellationToken.None);

        Assert.Equal(ConcertWorkspaceSaveStatus.Succeeded, second.Status);
        Assert.Equal(2, context.SavePlanService.CallCount);
        Assert.Equal(2, context.SaveOrchestrator.SaveCount);
    }

    [Fact]
    public async Task ConcurrentFirstSaveIsSerializedAndQueuedCancellationIsSafe()
    {
        TestContext context = CreateDefaultContext("Concert DAY1.mkv");
        ConcertWorkspace workspace = await LoadWorkspaceAsync(context);
        context.Service.SetShowTitle(workspace, "Changed show");
        context.SaveOrchestrator.BlockNextSave();

        Task<ConcertWorkspaceSaveResult> firstSave = context.Service.SaveAsync(
            workspace,
            CancellationToken.None);
        await context.SaveOrchestrator.WaitForBlockedSaveAsync();

        using var cancellation = new CancellationTokenSource();
        Task<ConcertWorkspaceSaveResult> canceledSave = context.Service.SaveAsync(
            workspace,
            cancellation.Token);
        cancellation.Cancel();
        ConcertWorkspaceSaveResult canceled = await canceledSave;
        Task<ConcertWorkspaceSaveResult> queuedSave = context.Service.SaveAsync(
            workspace,
            CancellationToken.None);

        Assert.Equal(ConcertWorkspaceSaveStatus.Canceled, canceled.Status);
        Assert.Contains(
            canceled.Problems,
            static problem => problem.Code == ConcertSaveProblemCode.Canceled);
        Assert.False(queuedSave.IsCompleted);

        context.SaveOrchestrator.ReleaseBlockedSave();
        ConcertWorkspaceSaveResult first = await firstSave;
        ConcertWorkspaceSaveResult queued = await queuedSave;

        Assert.Equal(ConcertWorkspaceSaveStatus.Succeeded, first.Status);
        Assert.Equal(ConcertWorkspaceSaveStatus.Succeeded, queued.Status);
        Assert.Equal(1, context.SavePlanService.CallCount);
        Assert.Equal(1, context.SaveOrchestrator.SaveCount);
    }

    [Fact]
    public async Task CanceledRetryPreservesPreviousItemsAndLatestRetryState()
    {
        TestContext context = CreateDefaultContext("Concert DAY1.mkv");
        context.NfoSaveOrchestrator.FailFirstItemWithConflict = true;
        ConcertWorkspace workspace = await LoadWorkspaceAsync(context);
        context.Service.SetShowTitle(workspace, "Changed show");
        ConcertWorkspaceSaveResult first = await context.Service.SaveAsync(
            workspace,
            CancellationToken.None);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        ConcertWorkspaceSaveResult canceled = await context.Service.RetryAsync(
            workspace,
            [workspace.Show.Id],
            [workspace.Show.Id],
            cancellation.Token);

        Assert.Equal(ConcertWorkspaceSaveStatus.Canceled, canceled.Status);
        Assert.Equal(first.AttemptNumber, canceled.AttemptNumber);
        Assert.Equal(
            first.Items.Select(static item => (item.ItemId, item.Status)),
            canceled.Items.Select(static item => (item.ItemId, item.Status)));
        Assert.Equal(0, context.SaveOrchestrator.RetryCount);

        ConcertWorkspaceSaveResult retry = await context.Service.RetryAsync(
            workspace,
            [workspace.Show.Id],
            [workspace.Show.Id],
            CancellationToken.None);

        Assert.Equal(ConcertWorkspaceSaveStatus.Succeeded, retry.Status);
        Assert.True(context.SaveOrchestrator.RetryUsedExactLatestResult);
    }

    [Fact]
    public async Task ForceOverwriteRejectsLatestRetryOnlyFailure()
    {
        TestContext context = CreateDefaultContext("Concert DAY1.mkv");
        context.ImageFileSaveService.ReturnAccessFailure = true;
        ConcertWorkspace workspace = await LoadWorkspaceAsync(context);
        await context.Service.SelectImageReplacementAsync(
            workspace,
            ImageAssetPurpose.Poster,
            @"G:\Fixtures\Selected\poster.jpg",
            CancellationToken.None);
        ConcertWorkspaceSaveResult first = await context.Service.SaveAsync(
            workspace,
            CancellationToken.None);

        ConcertWorkspaceSaveItemResult failed = Assert.Single(first.Items);
        Assert.Equal(ConcertSaveItemExecutionStatus.Failed, failed.Status);
        Assert.Contains(
            failed.Problems.SelectMany(static problem => problem.RecoveryActions),
            static action => action == ConcertSaveRecoveryAction.Retry);
        await Assert.ThrowsAsync<ArgumentException>(() =>
            context.Service.RetryAsync(
                workspace,
                [workspace.Poster.Id],
                [workspace.Poster.Id],
                CancellationToken.None));

        context.ImageFileSaveService.ReturnAccessFailure = false;
        ConcertWorkspaceSaveResult retry = await context.Service.RetryAsync(
            workspace,
            [workspace.Poster.Id],
            forceOverwriteItemIds: null,
            CancellationToken.None);
        Assert.Equal(ConcertWorkspaceSaveStatus.Succeeded, retry.Status);
    }

    [Fact]
    public async Task ImagePartialSuccessRequiresReloadAndCannotRetryOrEdit()
    {
        TestContext context = CreateDefaultContext("Concert DAY1.mkv");
        context.ImageFileSaveService.ReturnPartialSuccess = true;
        ConcertWorkspace workspace = await LoadWorkspaceAsync(context);
        ImageInspectionResult inspection = await context.Service
            .SelectImageReplacementAsync(
                workspace,
                ImageAssetPurpose.Poster,
                @"G:\Fixtures\Selected\poster.jpg",
                CancellationToken.None);
        Assert.True(inspection.IsSuccess);

        ConcertWorkspaceSaveResult save = await context.Service.SaveAsync(
            workspace,
            CancellationToken.None);

        Assert.Equal(ConcertWorkspaceSaveStatus.PartiallySucceeded, save.Status);
        Assert.True(save.RequiresReload);
        Assert.True(workspace.RequiresReload);
        Assert.False(workspace.Poster.IsDirty);
        Assert.Throws<InvalidOperationException>(
            () => context.Service.SetShowTitle(workspace, "Blocked"));

        ConcertWorkspaceSaveResult retry = await context.Service.RetryAsync(
            workspace,
            [workspace.Poster.Id],
            forceOverwriteItemIds: null,
            CancellationToken.None);
        Assert.Equal(ConcertWorkspaceSaveStatus.RequiresReload, retry.Status);
        Assert.Equal(0, context.SaveOrchestrator.RetryCount);
    }

    [Theory]
    [InlineData(ImageEditIntentKind.Replace)]
    [InlineData(ImageEditIntentKind.Delete)]
    public async Task ReloadAfterPartialImageSaveCarriesPendingOtherImageIntent(
        ImageEditIntentKind pendingIntent)
    {
        TestContext context = CreateDefaultContext("Concert DAY1.mkv");
        ImageManagedAsset initialFanart = ManagedImage(
            ImageAssetPurpose.Fanart,
            'F');
        context.ImageScanner.Enqueue(new ImageSessionState(
            new ImageEditState(ImageAssetPurpose.Poster, []),
            new ImageEditState(ImageAssetPurpose.Fanart, [initialFanart])));
        context.ImageScanner.Enqueue(new ImageSessionState(
            new ImageEditState(
                ImageAssetPurpose.Poster,
                [ManagedImage(ImageAssetPurpose.Poster, 'C')]),
            new ImageEditState(ImageAssetPurpose.Fanart, [initialFanart])));
        context.ImageFileSaveService.ReturnPartialSuccess = true;
        ConcertWorkspace workspace = await LoadWorkspaceAsync(context);
        await context.Service.SelectImageReplacementAsync(
            workspace,
            ImageAssetPurpose.Poster,
            @"G:\Fixtures\Selected\poster.jpg",
            CancellationToken.None);
        if (pendingIntent == ImageEditIntentKind.Replace)
        {
            await context.Service.SelectImageReplacementAsync(
                workspace,
                ImageAssetPurpose.Fanart,
                @"G:\Fixtures\Selected\fanart.png",
                CancellationToken.None);
        }
        else
        {
            context.Service.RequestImageDeletion(
                workspace,
                ImageAssetPurpose.Fanart);
        }

        ConcertWorkspaceSaveResult first = await context.Service.SaveAsync(
            workspace,
            CancellationToken.None);
        ConcertWorkspaceLoadResult reload = await context.Service
            .ReloadAfterPartialImageSaveAsync(
                workspace,
                CancellationToken.None);

        Assert.Equal(ConcertWorkspaceSaveStatus.PartiallySucceeded, first.Status);
        Assert.Equal(ConcertWorkspaceLoadStatus.Loaded, reload.Status);
        ConcertWorkspace reloaded = Assert.IsType<ConcertWorkspace>(reload.Workspace);
        Assert.NotSame(workspace, reloaded);
        Assert.True(workspace.RequiresReload);
        Assert.Equal(ImageEditIntentKind.Keep, reloaded.Poster.IntentKind);
        Assert.False(reloaded.Poster.IsDirty);
        Assert.Equal(pendingIntent, reloaded.Fanart.IntentKind);
        Assert.True(reloaded.Fanart.IsDirty);

        context.ImageFileSaveService.ReturnPartialSuccess = false;
        ConcertWorkspaceSaveResult second = await context.Service.SaveAsync(
            reloaded,
            CancellationToken.None);

        Assert.Equal(ConcertWorkspaceSaveStatus.Succeeded, second.Status);
        Assert.Equal(
            [ImageAssetPurpose.Poster, ImageAssetPurpose.Fanart],
            context.ImageFileSaveService.Requests.Select(
                static request => request.Purpose));
    }

    [Fact]
    public async Task ReloadAfterPartialImageSaveRejectsOrdinaryWorkspace()
    {
        TestContext context = CreateDefaultContext("Concert DAY1.mkv");
        ConcertWorkspace workspace = await LoadWorkspaceAsync(context);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            context.Service.ReloadAfterPartialImageSaveAsync(
                workspace,
                CancellationToken.None));
    }

    private static TestContext CreateDefaultContext(params string[] mediaFileNames)
    {
        var context = new TestContext();
        ConcertFolderScanResult scan = CreateScan(mediaFileNames);
        context.Scanner.Enqueue(scan);
        context.Scanner.Enqueue(CreateScan(mediaFileNames));
        context.NfoDocumentService.ShowLoadResult = ValidShow(
            "Concert",
            Snapshot('A'));
        for (int index = 0; index < mediaFileNames.Length; index++)
        {
            context.NfoDocumentService.SetEpisodeLoad(
                GetNfoPath(mediaFileNames[index]),
                ValidEpisode(
                    $"Episode {index + 1}",
                    airedDate: null,
                    season: 1,
                    episode: index + 1,
                    Snapshot((char)('B' + index))));
        }

        return context;
    }

    private static async Task<ConcertWorkspace> LoadWorkspaceAsync(
        TestContext context)
    {
        ConcertWorkspaceLoadResult result = await context.Service.LoadAsync(
            RootPath,
            CancellationToken.None);
        Assert.Equal(ConcertWorkspaceLoadStatus.Loaded, result.Status);
        return Assert.IsType<ConcertWorkspace>(result.Workspace);
    }

    private static ConcertFolderScanResult CreateScan(params string[] mediaFileNames)
    {
        var parser = new EpisodeFilenameParser();
        var scanned = new List<ScannedEpisodeFile>();
        foreach (string fileName in mediaFileNames)
        {
            var episode = new EpisodeMetadata(parser.Parse(fileName));
            scanned.Add(new ScannedEpisodeFile(
                episode,
                Path.Combine(RootPath, fileName),
                GetNfoPath(fileName)));
        }

        var session = new ConcertEditSession(
            RootPath,
            new ShowMetadata("Concert"),
            scanned.Select(static file => file.Episode));
        Dictionary<EpisodeMetadata, ScannedEpisodeFile> byEpisode =
            scanned.ToDictionary(static file => file.Episode);
        return ConcertFolderScanResult.CreateSuccess(
            session,
            session.Episodes.Select(episode => byEpisode[episode]));
    }

    private static string GetNfoPath(string mediaFileName)
    {
        return Path.Combine(RootPath, Path.ChangeExtension(mediaFileName, ".nfo"));
    }

    private static NfoFileSnapshot Snapshot(char character)
    {
        return NfoFileSnapshot.CreateExisting(
            length: 10,
            DateTimeOffset.UnixEpoch,
            new string(character, 64));
    }

    private static ImageManagedAsset ManagedImage(
        ImageAssetPurpose purpose,
        char hashCharacter)
    {
        return new ImageManagedAsset(
            purpose == ImageAssetPurpose.Poster ? "poster.jpg" : "fanart.jpg",
            purpose,
            ImageFileSnapshot.CreateExisting(
                length: 100,
                DateTimeOffset.UnixEpoch,
                new string(hashCharacter, 64)),
            ImageInspectionResult.CreateSuccess(
                purpose,
                ImageActualFormat.Jpeg,
                purpose == ImageAssetPurpose.Poster ? 600 : 1600,
                purpose == ImageAssetPurpose.Poster ? 900 : 900));
    }

    private static NfoDocumentLoadResult<ShowNfoMetadata> ValidShow(
        string title,
        NfoFileSnapshot snapshot)
    {
        return NfoDocumentLoadResult.CreateValid(
            new ShowNfoMetadata(title, Year: null, Plot: null),
            DocumentFormat,
            snapshot);
    }

    private static NfoDocumentLoadResult<EpisodeNfoMetadata> ValidEpisode(
        string title,
        DateOnly? airedDate,
        int? season,
        int? episode,
        NfoFileSnapshot snapshot,
        string? plot = null)
    {
        return NfoDocumentLoadResult.CreateValid(
            new EpisodeNfoMetadata(title, airedDate, season, episode, plot),
            DocumentFormat,
            snapshot);
    }

    private sealed class TestContext
    {
        public TestContext()
        {
            Scanner = new RecordingScanner();
            NfoDocumentService = new RecordingNfoDocumentService();
            ImageScanner = new RecordingImageScanner();
            ImageAssetService = new StubImageAssetService();
            NfoSaveOrchestrator = new StubNfoSaveOrchestrator();
            ImageFileSaveService = new StubImageFileSaveService();

            var nfoPlanService = new NfoSavePlanService(
                new StubNfoSaveRequestValidator(),
                new NfoSaveProblemMapper());
            var innerPlanService = new ConcertSavePlanService(
                nfoPlanService,
                new ImageSavePlanService(),
                new StubImageSaveRequestValidator());
            SavePlanService = new RecordingConcertSavePlanService(innerPlanService);

            var innerOrchestrator = new ConcertSaveOrchestrator(
                NfoSaveOrchestrator,
                ImageFileSaveService);
            SaveOrchestrator = new RecordingConcertSaveOrchestrator(
                innerOrchestrator);
            Service = new ConcertWorkspaceService(
                Scanner,
                NfoDocumentService,
                ImageScanner,
                ImageAssetService,
                new EpisodeNumberingService(),
                new MetadataValidationService(),
                SavePlanService,
                SaveOrchestrator);
        }

        public RecordingScanner Scanner { get; }

        public RecordingNfoDocumentService NfoDocumentService { get; }

        public RecordingImageScanner ImageScanner { get; }

        public StubImageAssetService ImageAssetService { get; }

        public StubNfoSaveOrchestrator NfoSaveOrchestrator { get; }

        public StubImageFileSaveService ImageFileSaveService { get; }

        public RecordingConcertSavePlanService SavePlanService { get; }

        public RecordingConcertSaveOrchestrator SaveOrchestrator { get; }

        public ConcertWorkspaceService Service { get; }
    }

    private sealed class RecordingScanner : IConcertFolderScanner
    {
        private readonly Queue<ConcertFolderScanResult> results = new();
        private ConcertFolderScanResult? lastResult;

        public void Enqueue(ConcertFolderScanResult result)
        {
            results.Enqueue(result);
        }

        public void ReplacePending(ConcertFolderScanResult result)
        {
            results.Clear();
            results.Enqueue(result);
        }

        public Task<ConcertFolderScanResult> ScanAsync(
            string concertDirectory,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (results.Count > 0)
            {
                lastResult = results.Dequeue();
            }

            return Task.FromResult(lastResult
                ?? throw new InvalidOperationException("No scan result was configured."));
        }
    }

    private sealed class RecordingNfoDocumentService : INfoDocumentService
    {
        private readonly Dictionary<string, NfoDocumentLoadResult<EpisodeNfoMetadata>>
            episodeLoads = new(StringComparer.OrdinalIgnoreCase);

        public NfoDocumentLoadResult<ShowNfoMetadata> ShowLoadResult { get; set; } =
            ValidShow("Concert", Snapshot('D'));

        public NfoFileSnapshot? UpdateCandidateSourceSnapshot { get; set; }

        public EpisodeNfoUpdate? LastEpisodeUpdate { get; private set; }

        public int ShowLoadCount { get; private set; }

        public int EpisodeLoadCount { get; private set; }

        public void SetEpisodeLoad(
            string path,
            NfoDocumentLoadResult<EpisodeNfoMetadata> result)
        {
            episodeLoads[path] = result;
        }

        public NfoCandidateValidationStatus ValidateCandidate(
            NfoDocumentKind documentKind,
            ReadOnlyMemory<byte> candidateContent)
        {
            return NfoCandidateValidationStatus.Valid;
        }

        public NfoDocumentChangeResult CreateShowCandidate(ShowNfoMetadata metadata)
        {
            return CreatedCandidate();
        }

        public NfoDocumentChangeResult CreateEpisodeCandidate(
            EpisodeNfoMetadata metadata)
        {
            return CreatedCandidate();
        }

        public Task<NfoDocumentLoadResult<ShowNfoMetadata>> LoadShowAsync(
            string nfoFilePath,
            CancellationToken cancellationToken)
        {
            ShowLoadCount++;
            return Task.FromResult(ShowLoadResult);
        }

        public Task<NfoDocumentLoadResult<EpisodeNfoMetadata>> LoadEpisodeAsync(
            string nfoFilePath,
            CancellationToken cancellationToken)
        {
            EpisodeLoadCount++;
            return Task.FromResult(episodeLoads[nfoFilePath]);
        }

        public Task<NfoDocumentChangeResult> CreateShowUpdateCandidateAsync(
            string nfoFilePath,
            ShowNfoUpdate update,
            CancellationToken cancellationToken)
        {
            if (update.Title.Kind == NfoFieldEditKind.Set
                && string.IsNullOrWhiteSpace(update.Title.Value))
            {
                throw new ArgumentException("The title is invalid.", nameof(update));
            }

            bool changed = update.Title.Kind != NfoFieldEditKind.Unchanged
                || update.Year.Kind != NfoFieldEditKind.Unchanged
                || update.Plot.Kind != NfoFieldEditKind.Unchanged;
            return Task.FromResult(UpdateCandidate(changed));
        }

        public Task<NfoDocumentChangeResult> CreateEpisodeUpdateCandidateAsync(
            string nfoFilePath,
            EpisodeNfoUpdate update,
            CancellationToken cancellationToken)
        {
            LastEpisodeUpdate = update;
            bool changed = update.Title.Kind != NfoFieldEditKind.Unchanged
                || update.AiredDate.Kind != NfoFieldEditKind.Unchanged
                || update.SeasonNumber.Kind != NfoFieldEditKind.Unchanged
                || update.EpisodeNumber.Kind != NfoFieldEditKind.Unchanged
                || update.Plot.Kind != NfoFieldEditKind.Unchanged;
            return Task.FromResult(UpdateCandidate(changed));
        }

        private static NfoDocumentChangeResult CreatedCandidate()
        {
            return NfoDocumentChangeResult.CreateSuccess(
                NfoDocumentChangeStatus.Created,
                new byte[] { 1 },
                DocumentFormat,
                sourceSnapshot: NfoFileSnapshot.Missing);
        }

        private NfoDocumentChangeResult UpdateCandidate(bool changed)
        {
            return NfoDocumentChangeResult.CreateSuccess(
                changed
                    ? NfoDocumentChangeStatus.Updated
                    : NfoDocumentChangeStatus.Unchanged,
                new byte[] { 2 },
                DocumentFormat,
                sourceSnapshot: UpdateCandidateSourceSnapshot ?? Snapshot('E'));
        }
    }

    private sealed class RecordingImageScanner : IImageAssetScanner
    {
        private readonly Queue<ImageSessionState> sessions = new();
        private ImageSessionState lastSession = ImageSessionState.Empty;

        public int ScanCount { get; private set; }

        public void Enqueue(ImageSessionState session)
        {
            sessions.Enqueue(session);
        }

        public Task<ImageScanResult> ScanAsync(
            string concertRootPath,
            CancellationToken cancellationToken)
        {
            ScanCount++;
            if (sessions.Count > 0)
            {
                lastSession = sessions.Dequeue();
            }

            return Task.FromResult(ImageScanResult.CreateSuccess(lastSession));
        }
    }

    private sealed class StubImageAssetService : IImageAssetService
    {
        public Task<ImageInspectionResult> InspectAsync(
            ImageReadRequest request,
            CancellationToken cancellationToken)
        {
            return Task.FromResult(ImageInspectionResult.CreateSuccess(
                request.Purpose,
                ImageActualFormat.Jpeg,
                pixelWidth: 600,
                pixelHeight: 900));
        }

        public Task<ImagePreviewResult> CreatePreviewAsync(
            ImageReadRequest request,
            int maximumPixelWidth,
            int maximumPixelHeight,
            CancellationToken cancellationToken)
        {
            return Task.FromResult(
                ImagePreviewResult.CreateFailure(ImageInspectionStatus.FileNotFound));
        }
    }

    private sealed class StubNfoSaveRequestValidator : INfoSaveRequestValidator
    {
        public NfoSavePreflightResult Validate(NfoSaveRequest request)
        {
            if (!request.Candidate.IsSuccess)
            {
                return new NfoSavePreflightResult(
                    NfoSavePreflightStatus.InvalidCandidate);
            }

            return new NfoSavePreflightResult(
                request.Candidate.HasChanges
                    ? NfoSavePreflightStatus.Valid
                    : NfoSavePreflightStatus.NoChanges);
        }
    }

    private sealed class StubImageSaveRequestValidator : IImageSaveRequestValidator
    {
        public Task<ImageSavePreflightResult> ValidateAsync(
            ImageSaveRequest request,
            CancellationToken cancellationToken)
        {
            return Task.FromResult(
                new ImageSavePreflightResult(ImageSavePreflightStatus.Valid));
        }

        public Task<ImageSavePreflightResult> ValidateContentAsync(
            ImageSaveRequest request,
            string imageFilePath,
            ImageSourceKind sourceKind,
            CancellationToken cancellationToken)
        {
            return ValidateAsync(request, cancellationToken);
        }
    }

    private sealed class RecordingConcertSavePlanService : IConcertSavePlanService
    {
        private readonly IConcertSavePlanService inner;

        public RecordingConcertSavePlanService(IConcertSavePlanService inner)
        {
            this.inner = inner;
        }

        public int CallCount { get; private set; }

        public NfoSaveTargetCandidate? LastShowTarget { get; private set; }

        public NfoSaveTargetCandidate[] LastEpisodeTargets
        {
            get;
            private set;
        } = [];

        public Task<ConcertSavePlan> CreatePlanAsync(
            string concertRootPath,
            NfoSaveTargetCandidate showTarget,
            IEnumerable<NfoSaveTargetCandidate> episodeTargets,
            IEnumerable<ValidationIssue> domainIssues,
            ImageSessionState imageSession,
            ImageSaveConflictResolution imageConflictResolution =
                ImageSaveConflictResolution.CheckForConflict,
            CancellationToken cancellationToken = default)
        {
            CallCount++;
            LastShowTarget = showTarget;
            NfoSaveTargetCandidate[] episodeSnapshot = episodeTargets.ToArray();
            LastEpisodeTargets = episodeSnapshot;
            return inner.CreatePlanAsync(
                concertRootPath,
                showTarget,
                episodeSnapshot,
                domainIssues,
                imageSession,
                imageConflictResolution,
                cancellationToken);
        }
    }

    private sealed class StubNfoSaveOrchestrator : INfoSaveOrchestrator
    {
        private readonly NfoSaveProblemMapper problemMapper = new();

        public bool FailFirstItemWithConflict { get; set; }

        public int? ConflictItemIndex { get; set; }

        public NfoSaveRetryRequest? LastRetryRequest { get; private set; }

        public Task<NfoSaveBatchResult> SaveAsync(
            NfoSavePlan plan,
            CancellationToken cancellationToken)
        {
            var items = new List<NfoSaveItemResult>();
            bool stopped = false;
            int itemIndex = 0;
            foreach (NfoSavePlanItem planItem in plan.Items)
            {
                bool shouldConflict = !stopped
                    && (FailFirstItemWithConflict && itemIndex == 0
                        || ConflictItemIndex == itemIndex);
                if (shouldConflict)
                {
                    NfoSaveResult conflict = NfoSaveResult.Create(
                        NfoSaveStatus.Conflict,
                        conflictStatus: NfoFileConflictStatus.ContentChanged);
                    items.Add(NfoSaveItemResult.CreateFailed(
                        planItem.ItemKey,
                        conflict,
                        problemMapper.MapSaveResult(planItem.ItemKey, conflict)));
                    stopped = true;
                }
                else if (stopped)
                {
                    items.Add(NfoSaveItemResult.CreateNotAttempted(
                        planItem.ItemKey,
                        problemMapper.CreateNotAttempted(
                            planItem.ItemKey,
                            retryAvailable: true)));
                }
                else
                {
                    items.Add(CreateSucceeded(planItem.ItemKey));
                }

                itemIndex++;
            }

            return Task.FromResult(NfoSaveBatchResult.Create(
                plan.PlanId,
                attemptNumber: 1,
                items));
        }

        public Task<NfoSaveBatchResult> RetryAsync(
            NfoSavePlan originalPlan,
            NfoSaveBatchResult previousResult,
            NfoSaveRetryRequest retryRequest,
            CancellationToken cancellationToken)
        {
            LastRetryRequest = retryRequest;
            HashSet<NfoSaveItemKey> selected = retryRequest.ItemKeys.ToHashSet();
            Dictionary<NfoSaveItemKey, NfoSaveItemResult> previous =
                previousResult.Items.ToDictionary(static item => item.ItemKey);
            NfoSaveItemResult[] items = originalPlan.Items
                .Select(item => selected.Contains(item.ItemKey)
                    ? CreateSucceeded(item.ItemKey)
                    : previous[item.ItemKey])
                .ToArray();
            return Task.FromResult(NfoSaveBatchResult.Create(
                originalPlan.PlanId,
                previousResult.AttemptNumber + 1,
                items));
        }

        private static NfoSaveItemResult CreateSucceeded(NfoSaveItemKey itemKey)
        {
            NfoSaveResult saved = NfoSaveResult.Create(
                NfoSaveStatus.Saved,
                NfoTargetState.Existing,
                NfoTemporaryFileStage.Closed,
                NfoTargetWriteOutcome.Replaced);
            return NfoSaveItemResult.CreateSucceeded(itemKey, saved);
        }
    }

    private sealed class StubImageFileSaveService : IImageFileSaveService
    {
        public bool ReturnPartialSuccess { get; set; }

        public bool ReturnAccessFailure { get; set; }

        public List<ImageSaveRequest> Requests { get; } = [];

        public Task<ImageSaveResult> SaveAsync(
            ImageSaveRequest request,
            CancellationToken cancellationToken)
        {
            Requests.Add(request);
            if (ReturnAccessFailure)
            {
                return Task.FromResult(ImageSaveResult.Create(
                    ImageSaveStatus.AccessFailed,
                    request.Purpose));
            }

            if (request.Operation == ImageSaveOperation.Delete)
            {
                return Task.FromResult(ImageSaveResult.Create(
                    ImageSaveStatus.Deleted,
                    request.Purpose));
            }

            return Task.FromResult(ImageSaveResult.Create(
                ReturnPartialSuccess
                    ? ImageSaveStatus.SavedWithCleanupFailures
                    : ImageSaveStatus.Saved,
                request.Purpose,
                ImageTemporaryFileStage.Closed,
                ImageTargetWriteOutcome.Replaced));
        }
    }

    private sealed class RecordingConcertSaveOrchestrator : IConcertSaveOrchestrator
    {
        private readonly IConcertSaveOrchestrator inner;
        private ConcertSaveBatchResult? lastReturnedResult;
        private TaskCompletionSource<bool>? blockedSaveEntered;
        private TaskCompletionSource<bool>? blockedSaveRelease;

        public RecordingConcertSaveOrchestrator(IConcertSaveOrchestrator inner)
        {
            this.inner = inner;
        }

        public int SaveCount { get; private set; }

        public int RetryCount { get; private set; }

        public bool RetryUsedExactLatestResult { get; private set; }

        public void BlockNextSave()
        {
            blockedSaveEntered = new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            blockedSaveRelease = new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);
        }

        public Task<bool> WaitForBlockedSaveAsync()
        {
            return blockedSaveEntered?.Task
                ?? throw new InvalidOperationException("No save is blocked.");
        }

        public void ReleaseBlockedSave()
        {
            blockedSaveRelease?.TrySetResult(true);
        }

        public async Task<ConcertSaveBatchResult> SaveAsync(
            ConcertSavePlan plan,
            CancellationToken cancellationToken)
        {
            SaveCount++;
            if (blockedSaveEntered is not null && blockedSaveRelease is not null)
            {
                TaskCompletionSource<bool> entered = blockedSaveEntered;
                TaskCompletionSource<bool> release = blockedSaveRelease;
                entered.TrySetResult(true);
                await release.Task.WaitAsync(cancellationToken);
                blockedSaveEntered = null;
                blockedSaveRelease = null;
            }

            lastReturnedResult = await inner.SaveAsync(
                plan,
                cancellationToken);
            return lastReturnedResult;
        }

        public async Task<ConcertSaveBatchResult> RetryAsync(
            ConcertSavePlan originalPlan,
            ConcertSaveBatchResult previousResult,
            ConcertSaveRetryRequest retryRequest,
            CancellationToken cancellationToken)
        {
            RetryCount++;
            RetryUsedExactLatestResult = ReferenceEquals(
                lastReturnedResult,
                previousResult);
            lastReturnedResult = await inner.RetryAsync(
                originalPlan,
                previousResult,
                retryRequest,
                cancellationToken);
            return lastReturnedResult;
        }
    }
}
