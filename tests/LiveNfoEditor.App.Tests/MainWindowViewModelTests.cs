using LiveNfoEditor.App.Dialogs;
using LiveNfoEditor.App.Resources;
using LiveNfoEditor.App.SystemIntegration;
using LiveNfoEditor.App.ViewModels;
using LiveNfoEditor.Core.Images;
using LiveNfoEditor.Core.Numbering;
using LiveNfoEditor.Core.Portability;
using LiveNfoEditor.Core.Saving;
using LiveNfoEditor.Core.Workspace;

namespace LiveNfoEditor.App.Tests;

[Trait(TestTraits.TestType, TestTraits.Unit)]
public sealed class MainWindowViewModelTests
{
    [Fact]
    public void InitialStateEnablesOnlyCommandsThatDoNotRequireWorkspace()
    {
        MainWindowViewModel viewModel = CreateViewModel(
            new StubConcertWorkspaceService());

        Assert.False(viewModel.HasSelectedDirectory);
        Assert.False(viewModel.HasWorkspace);
        Assert.False(viewModel.IsBusy);
        Assert.False(viewModel.IsDirty);
        Assert.False(viewModel.CanEditWorkspace);
        Assert.False(viewModel.CanSave);
        Assert.Equal(StatusPresentationKind.Neutral, viewModel.StatusKind);
        Assert.Equal(AppStrings.ReadyMessage, viewModel.StatusMessage);
        Assert.True(viewModel.OpenFolderCommand.CanExecute(null));
        Assert.False(viewModel.ReloadCommand.CanExecute(null));
        Assert.False(viewModel.SaveCommand.CanExecute(null));
        Assert.False(viewModel.CancelCommand.CanExecute(null));
        Assert.False(viewModel.RenumberCommand.CanExecute(null));
        Assert.False(viewModel.LocateShowNfoCommand.CanExecute(null));
        Assert.False(viewModel.RebuildShowNfoCommand.CanExecute(null));
        Assert.True(viewModel.OpenLogsCommand.CanExecute(null));
    }

    [Fact]
    public async Task CancelCommandCancelsActiveLoadAndRestoresCommandState()
    {
        var workspaceService = new StubConcertWorkspaceService();
        MainWindowViewModel viewModel = CreateViewModel(workspaceService);

        Task initialize = viewModel.InitializeAsync(
            @"C:\Concert",
            CancellationToken.None);
        await workspaceService.LoadStarted.Task.WaitAsync(
            TimeSpan.FromSeconds(5),
            TestContext.Current.CancellationToken);

        Assert.True(viewModel.IsBusy);
        Assert.False(viewModel.OpenFolderCommand.CanExecute(null));
        Assert.True(viewModel.CancelCommand.CanExecute(null));

        viewModel.CancelCommand.Execute(null);
        await initialize.WaitAsync(
            TimeSpan.FromSeconds(5),
            TestContext.Current.CancellationToken);

        Assert.True(workspaceService.LoadCancellationToken.IsCancellationRequested);
        Assert.False(viewModel.IsBusy);
        Assert.True(viewModel.OpenFolderCommand.CanExecute(null));
        Assert.False(viewModel.CancelCommand.CanExecute(null));
        Assert.Equal(StatusPresentationKind.Warning, viewModel.StatusKind);
        Assert.Equal(AppStrings.OperationCanceled, viewModel.StatusMessage);
    }

    [Fact]
    public void ShowStartupStatusUpdatesMessageAndStructuredKind()
    {
        MainWindowViewModel viewModel = CreateViewModel(
            new StubConcertWorkspaceService());

        viewModel.ShowStartupStatus(
            "设置使用内存默认值",
            StatusPresentationKind.Warning);

        Assert.Equal("设置使用内存默认值", viewModel.StatusMessage);
        Assert.Equal(StatusPresentationKind.Warning, viewModel.StatusKind);
        UserIssueViewModel issue = Assert.Single(viewModel.Issues);
        Assert.Equal("设置使用内存默认值", issue.Message);
        Assert.False(issue.IsError);
        Assert.False(issue.HasTarget);
    }

    [Fact]
    public async Task CanceledLogOpenUsesWarningInsteadOfError()
    {
        MainWindowViewModel viewModel = new(
            new StubConcertWorkspaceService(),
            new StubAppDialogService(),
            new StubImagePreviewSourceFactory(),
            new StubFileRevealService(),
            new CanceledAppLogDirectoryService());

        await viewModel.OpenLogsCommand.ExecuteAsync(null);

        Assert.Equal(AppStrings.OperationCanceled, viewModel.StatusMessage);
        Assert.Equal(StatusPresentationKind.Warning, viewModel.StatusKind);
        Assert.False(viewModel.IsBusy);
    }

    [Fact]
    public void RetryableSaveItemRequiresBothEligibleStatusAndRecoveryAction()
    {
        Guid itemId = Guid.NewGuid();
        var withoutRetry = new ConcertWorkspaceSaveItemResult(
            itemId,
            ConcertSaveItemKind.EpisodeNfo,
            ConcertSaveItemExecutionStatus.NotAttempted,
            [new ConcertWorkspaceSaveProblem(
                ConcertSaveProblemCode.NotAttempted,
                ConcertSaveProblemScope.Item,
                itemId,
                recoveryActions: [])]);
        var withRetry = new ConcertWorkspaceSaveItemResult(
            itemId,
            ConcertSaveItemKind.EpisodeNfo,
            ConcertSaveItemExecutionStatus.NotAttempted,
            [new ConcertWorkspaceSaveProblem(
                ConcertSaveProblemCode.NotAttempted,
                ConcertSaveProblemScope.Item,
                itemId,
                [ConcertSaveRecoveryAction.Retry])]);

        Assert.False(MainWindowViewModel.CanRetrySaveItem(withoutRetry));
        Assert.True(MainWindowViewModel.CanRetrySaveItem(withRetry));
    }

    private static MainWindowViewModel CreateViewModel(
        IConcertWorkspaceService workspaceService)
    {
        return new MainWindowViewModel(
            workspaceService,
            new StubAppDialogService(),
            new StubImagePreviewSourceFactory(),
            new StubFileRevealService(),
            new StubAppLogDirectoryService());
    }

    private sealed class StubConcertWorkspaceService : IConcertWorkspaceService
    {
        public TaskCompletionSource<object?> LoadStarted { get; } = new(
            TaskCreationOptions.RunContinuationsAsynchronously);

        public CancellationToken LoadCancellationToken { get; private set; }

        public async Task<ConcertWorkspaceLoadResult> LoadAsync(
            string concertDirectory,
            CancellationToken cancellationToken)
        {
            LoadCancellationToken = cancellationToken;
            LoadStarted.TrySetResult(null);
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            throw new InvalidOperationException("The artificial load did not cancel.");
        }

        public void SetShowTitle(ConcertWorkspace workspace, string title) =>
            throw new NotSupportedException();

        public void SetShowYear(ConcertWorkspace workspace, int? year) =>
            throw new NotSupportedException();

        public void SetShowPlot(ConcertWorkspace workspace, string? plot) =>
            throw new NotSupportedException();

        public void SetEpisodeTitle(
            ConcertWorkspace workspace,
            Guid episodeId,
            string title) => throw new NotSupportedException();

        public void SetEpisodePlot(
            ConcertWorkspace workspace,
            Guid episodeId,
            string? plot) => throw new NotSupportedException();

        public void SetDayAiredDate(
            ConcertWorkspace workspace,
            Guid dayGroupId,
            DateOnly? airedDate) => throw new NotSupportedException();

        public void ResetDayAiredDate(
            ConcertWorkspace workspace,
            Guid dayGroupId) => throw new NotSupportedException();

        public void SetUngroupedEpisodeAiredDate(
            ConcertWorkspace workspace,
            Guid episodeId,
            DateOnly? airedDate) => throw new NotSupportedException();

        public EpisodeRenumberingPreview CreateRenumberingPreview(
            ConcertWorkspace workspace) => throw new NotSupportedException();

        public bool TryApplyRenumbering(
            ConcertWorkspace workspace,
            EpisodeRenumberingPreview preview) => throw new NotSupportedException();

        public Task<ImageInspectionResult> SelectImageReplacementAsync(
            ConcertWorkspace workspace,
            ImageAssetPurpose purpose,
            string sourceFilePath,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public void RequestImageDeletion(
            ConcertWorkspace workspace,
            ImageAssetPurpose purpose) => throw new NotSupportedException();

        public void KeepImage(
            ConcertWorkspace workspace,
            ImageAssetPurpose purpose) => throw new NotSupportedException();

        public Task<ImagePreviewResult> CreateImagePreviewAsync(
            ConcertWorkspace workspace,
            ImageAssetPurpose purpose,
            int maximumPixelWidth,
            int maximumPixelHeight,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public bool RequestNfoRebuild(
            ConcertWorkspace workspace,
            Guid documentId) => throw new NotSupportedException();

        public Task<ConcertWorkspaceSaveResult> SaveAsync(
            ConcertWorkspace workspace,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<ConcertWorkspaceSaveResult> RetryAsync(
            ConcertWorkspace workspace,
            IEnumerable<Guid> itemIds,
            IEnumerable<Guid>? forceOverwriteItemIds,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<ConcertWorkspaceLoadResult> ReloadAfterPartialImageSaveAsync(
            ConcertWorkspace workspace,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    private sealed class StubAppDialogService : IAppDialogService
    {
        public string? SelectConcertDirectory(string? initialDirectory) =>
            throw new NotSupportedException();

        public string? SelectImageFile(ImageAssetPurpose purpose) =>
            throw new NotSupportedException();

        public UnsavedChangesChoice ConfirmUnsavedChanges() =>
            throw new NotSupportedException();

        public bool ConfirmRequiredReloadDiscard() =>
            throw new NotSupportedException();

        public bool ConfirmImageDeletion(ImageAssetPurpose purpose) =>
            throw new NotSupportedException();

        public bool ConfirmNfoRebuild(string fileName) =>
            throw new NotSupportedException();

        public bool ConfirmRenumbering(EpisodeRenumberingPreview preview) =>
            throw new NotSupportedException();

        public SaveRecoverySelection? SelectSaveRecovery(
            IReadOnlyList<SaveRecoveryOption> options) =>
            throw new NotSupportedException();

        public bool ConfirmForceOverwrite(IReadOnlyList<string> itemNames) =>
            throw new NotSupportedException();

        public void ShowMessage(string message, AppMessageKind kind) =>
            throw new NotSupportedException();
    }

    private sealed class StubImagePreviewSourceFactory : IImagePreviewSourceFactory
    {
        public ImagePreviewSourceResult Create(ImagePreviewData previewData) =>
            throw new NotSupportedException();
    }

    private sealed class StubFileRevealService : IFileRevealService
    {
        public Task<FileRevealResult> RevealAsync(
            string nfoFilePath,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    private sealed class StubAppLogDirectoryService : IAppLogDirectoryService
    {
        public Task<AppLogDirectoryOpenResult> OpenAsync(
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    private sealed class CanceledAppLogDirectoryService : IAppLogDirectoryService
    {
        public Task<AppLogDirectoryOpenResult> OpenAsync(
            CancellationToken cancellationToken) => Task.FromResult(
                AppLogDirectoryOpenResult.Create(
                    AppLogDirectoryOpenStatus.Canceled));
    }
}
