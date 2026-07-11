using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LiveNfoEditor.App.Dialogs;
using LiveNfoEditor.App.Resources;
using LiveNfoEditor.App.SystemIntegration;
using LiveNfoEditor.Core.Images;
using LiveNfoEditor.Core.Models;
using LiveNfoEditor.Core.Nfo;
using LiveNfoEditor.Core.Portability;
using LiveNfoEditor.Core.Saving;
using LiveNfoEditor.Core.Workspace;

namespace LiveNfoEditor.App.ViewModels;

public sealed class MainWindowViewModel : ObservableObject
{
    private static readonly CompositeFormat DirectoryLoadedFormat =
        CompositeFormat.Parse(AppStrings.DirectoryLoadedFormat);
    private static readonly CompositeFormat MediaConflictFormat =
        CompositeFormat.Parse(AppStrings.MediaConflictFormat);
    private readonly IConcertWorkspaceService workspaceService;
    private readonly IAppDialogService dialogService;
    private readonly IImagePreviewSourceFactory previewSourceFactory;
    private readonly IFileRevealService fileRevealService;
    private readonly IAppLogDirectoryService logDirectoryService;
    private readonly ObservableCollection<DayGroupViewModel> dayGroups = [];
    private readonly ObservableCollection<EpisodeItemViewModel> ungroupedEpisodes = [];
    private readonly ObservableCollection<UserIssueViewModel> issues = [];
    private readonly List<UserIssueViewModel> persistentIssues = [];
    private readonly ReadOnlyObservableCollection<DayGroupViewModel> dayGroupsView;
    private readonly ReadOnlyObservableCollection<EpisodeItemViewModel>
        ungroupedEpisodesView;
    private readonly ReadOnlyObservableCollection<UserIssueViewModel> issuesView;
    private CancellationTokenSource? operationCancellation;
    private ConcertWorkspace? workspace;
    private ConcertWorkspaceSaveResult? latestSaveResult;
    private bool isSynchronizing;
    private bool isBusy;
    private string currentDirectory;
    private string showTitle = string.Empty;
    private string showYear = string.Empty;
    private string showPlot = string.Empty;
    private EpisodeItemViewModel? selectedEpisode;
    private EpisodeItemViewModel? ungroupedSelectedEpisode;
    private bool isSynchronizingEpisodeSelection;
    private string statusMessage;
    private StatusPresentationKind statusKind;

    public MainWindowViewModel(
        IConcertWorkspaceService workspaceService,
        IAppDialogService dialogService,
        IImagePreviewSourceFactory previewSourceFactory,
        IFileRevealService fileRevealService,
        IAppLogDirectoryService logDirectoryService)
    {
        this.workspaceService = workspaceService
            ?? throw new ArgumentNullException(nameof(workspaceService));
        this.dialogService = dialogService
            ?? throw new ArgumentNullException(nameof(dialogService));
        this.previewSourceFactory = previewSourceFactory
            ?? throw new ArgumentNullException(nameof(previewSourceFactory));
        this.fileRevealService = fileRevealService
            ?? throw new ArgumentNullException(nameof(fileRevealService));
        this.logDirectoryService = logDirectoryService
            ?? throw new ArgumentNullException(nameof(logDirectoryService));

        currentDirectory = AppStrings.NoDirectorySelected;
        statusMessage = AppStrings.ReadyMessage;
        statusKind = StatusPresentationKind.Neutral;
        WindowTitle = AppStrings.WindowTitle;
        dayGroupsView = new ReadOnlyObservableCollection<DayGroupViewModel>(dayGroups);
        ungroupedEpisodesView =
            new ReadOnlyObservableCollection<EpisodeItemViewModel>(
                ungroupedEpisodes);
        issuesView = new ReadOnlyObservableCollection<UserIssueViewModel>(issues);
        Poster = new ImagePanelViewModel(this, ImageAssetPurpose.Poster);
        Fanart = new ImagePanelViewModel(this, ImageAssetPurpose.Fanart);

        OpenFolderCommand = new AsyncRelayCommand(OpenFolderAsync, CanStartOperation);
        ReloadCommand = new AsyncRelayCommand(
            ReloadAsync,
            () => CanStartOperation() && HasSelectedDirectory);
        SaveCommand = new AsyncRelayCommand(
            SaveAsync,
            () => CanStartOperation() && CanSave);
        CancelCommand = new RelayCommand(
            CancelCurrentOperation,
            () => IsBusy && operationCancellation is not null);
        RenumberCommand = new RelayCommand(
            RenumberEpisodes,
            () => CanEditWorkspace && workspace!.Episodes.Count > 0);
        LocateShowNfoCommand = new AsyncRelayCommand(
            () => workspace is null
                ? Task.CompletedTask
                : LocateNfoAsync(workspace.Show.NfoFilePath),
            () => CanUseWorkspaceCommands && ShowNfoCanLocate);
        RebuildShowNfoCommand = new RelayCommand(
            RequestShowNfoRebuild,
            () => CanEditWorkspace && ShowNfoCanRebuild);
        OpenLogsCommand = new AsyncRelayCommand(OpenLogsAsync, CanStartOperation);
    }

    public string WindowTitle { get; }

    public string CurrentDirectory
    {
        get => currentDirectory;
        private set
        {
            if (SetProperty(ref currentDirectory, value))
            {
                OnPropertyChanged(nameof(HasSelectedDirectory));
            }
        }
    }

    public bool HasSelectedDirectory => workspace is not null
        || !string.Equals(
            CurrentDirectory,
            AppStrings.NoDirectorySelected,
            StringComparison.Ordinal);

    public bool HasWorkspace => workspace is not null;

    public bool IsBusy
    {
        get => isBusy;
        private set
        {
            if (SetProperty(ref isBusy, value))
            {
                OnPropertyChanged(nameof(CanUseWorkspaceCommands));
                OnPropertyChanged(nameof(CanEditWorkspace));
                OnPropertyChanged(nameof(CanSave));
                NotifyCommandStates();
            }
        }
    }

    public bool CanUseWorkspaceCommands => workspace is not null && !IsBusy;

    public bool CanEditWorkspace => workspace?.CanEdit == true && !IsBusy;

    public bool CanSave => workspace?.IsDirty == true
        && workspace.RequiresReload == false
        && !IsBusy;

    public bool IsDirty => workspace?.IsDirty == true;

    public bool RequiresReload => workspace?.RequiresReload == true;

    public string ShowTitle
    {
        get => showTitle;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            if (SetProperty(ref showTitle, value) && !isSynchronizing)
            {
                ApplyWorkspaceEdit(() => workspaceService.SetShowTitle(
                    workspace!,
                    value));
            }
        }
    }

    public string ShowYear
    {
        get => showYear;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            if (!SetProperty(ref showYear, value) || isSynchronizing)
            {
                return;
            }

            int? year = string.IsNullOrEmpty(value)
                ? null
                : int.TryParse(
                    value,
                    NumberStyles.None,
                    CultureInfo.InvariantCulture,
                    out int parsed)
                    ? parsed
                    : null;
            ApplyWorkspaceEdit(() => workspaceService.SetShowYear(workspace!, year));
        }
    }

    public string ShowPlot
    {
        get => showPlot;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            if (SetProperty(ref showPlot, value) && !isSynchronizing)
            {
                ApplyWorkspaceEdit(() => workspaceService.SetShowPlot(
                    workspace!,
                    string.IsNullOrEmpty(value) ? null : value));
            }
        }
    }

    public string ShowNfoStatusText => workspace is null
        ? string.Empty
        : workspace.Show.IsRebuildRequested
            ? AppStrings.NfoPendingRebuild
            : UiText.FormatNfoStatus(workspace.Show.LoadStatus);

    public bool ShowNfoCanLocate => workspace is not null
        && workspace.Show.LoadStatus != NfoDocumentLoadStatus.Missing;

    public bool ShowNfoCanRebuild => workspace is not null
        && !workspace.Show.IsRebuildRequested
        && UiText.CanRebuild(workspace.Show.LoadStatus);

    public ReadOnlyObservableCollection<DayGroupViewModel> DayGroups => dayGroupsView;

    public ReadOnlyObservableCollection<EpisodeItemViewModel> UngroupedEpisodes =>
        ungroupedEpisodesView;

    public EpisodeItemViewModel? SelectedEpisode
    {
        get => selectedEpisode;
        set
        {
            if (SetProperty(ref selectedEpisode, value))
            {
                OnPropertyChanged(nameof(HasEpisodes));
            }
        }
    }

    public EpisodeItemViewModel? UngroupedSelectedEpisode
    {
        get => ungroupedSelectedEpisode;
        set
        {
            if (SetProperty(ref ungroupedSelectedEpisode, value)
                && !isSynchronizingEpisodeSelection)
            {
                SelectEpisode(value);
            }
        }
    }

    public bool HasEpisodes => selectedEpisode is not null;

    public ReadOnlyObservableCollection<UserIssueViewModel> Issues => issuesView;

    public bool HasIssues => issues.Count > 0;

    public ImagePanelViewModel Poster { get; }

    public ImagePanelViewModel Fanart { get; }

    public string StatusMessage
    {
        get => statusMessage;
        private set => SetProperty(ref statusMessage, value);
    }

    public StatusPresentationKind StatusKind
    {
        get => statusKind;
        private set => SetProperty(ref statusKind, value);
    }

    public IAsyncRelayCommand OpenFolderCommand { get; }

    public IAsyncRelayCommand ReloadCommand { get; }

    public IAsyncRelayCommand SaveCommand { get; }

    public IRelayCommand CancelCommand { get; }

    public IRelayCommand RenumberCommand { get; }

    public IAsyncRelayCommand LocateShowNfoCommand { get; }

    public IRelayCommand RebuildShowNfoCommand { get; }

    public IAsyncRelayCommand OpenLogsCommand { get; }

    internal ConcertWorkspace? Workspace => workspace;

    public async Task InitializeAsync(
        string? recentConcertDirectory,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(recentConcertDirectory))
        {
            return;
        }

        await RunOperationAsync(
            AppStrings.LoadingDirectory,
            token => LoadDirectoryCoreAsync(recentConcertDirectory, token),
            cancellationToken).ConfigureAwait(true);
    }

    public async Task<bool> CanCloseAsync()
    {
        if (IsBusy)
        {
            return false;
        }

        return await ConfirmUnsavedChangesAsync().ConfigureAwait(true);
    }

    public void ShowStartupStatus(string message, StatusPresentationKind kind)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        StatusMessage = message;
        StatusKind = kind;
        if (kind is StatusPresentationKind.Warning or StatusPresentationKind.Error)
        {
            var issue = new UserIssueViewModel(
                message,
                kind == StatusPresentationKind.Error,
                string.Empty);
            if (!persistentIssues.Contains(issue))
            {
                persistentIssues.Add(issue);
            }

            AddIssue(issue);
            OnPropertyChanged(nameof(HasIssues));
        }
    }

    internal void SelectEpisode(EpisodeItemViewModel? episode)
    {
        if (episode is null || isSynchronizingEpisodeSelection)
        {
            return;
        }

        isSynchronizingEpisodeSelection = true;
        try
        {
            SelectedEpisode = episode;
            foreach (DayGroupViewModel group in dayGroups)
            {
                group.SynchronizeSelection(episode);
            }

            UngroupedSelectedEpisode = ungroupedEpisodes.Contains(episode)
                ? episode
                : null;
        }
        finally
        {
            isSynchronizingEpisodeSelection = false;
        }
    }

    internal void SetEpisodeTitle(Guid episodeId, string title)
    {
        ApplyWorkspaceEdit(() => workspaceService.SetEpisodeTitle(
            workspace!,
            episodeId,
            title));
    }

    internal void SetEpisodePlot(Guid episodeId, string? plot)
    {
        ApplyWorkspaceEdit(() => workspaceService.SetEpisodePlot(
            workspace!,
            episodeId,
            plot));
    }

    internal string GetEpisodeIssueText(string mediaFileName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(mediaFileName);
        if (workspace is null)
        {
            return string.Empty;
        }

        return string.Join(
            "; ",
            workspace.ValidationIssues
                .Where(issue => string.Equals(
                    issue.TargetFileName,
                    mediaFileName,
                    StringComparison.OrdinalIgnoreCase))
                .Select(UiText.FormatValidationIssue));
    }

    internal void SetDayAiredDate(Guid dayGroupId, DateOnly? airedDate)
    {
        ApplyWorkspaceEdit(() => workspaceService.SetDayAiredDate(
            workspace!,
            dayGroupId,
            airedDate));
        RefreshEpisodeRows();
    }

    internal void ResetDayAiredDate(Guid dayGroupId)
    {
        ApplyWorkspaceEdit(() => workspaceService.ResetDayAiredDate(
            workspace!,
            dayGroupId));
    }

    internal void SetUngroupedEpisodeAiredDate(
        Guid episodeId,
        DateOnly? airedDate)
    {
        ApplyWorkspaceEdit(() => workspaceService.SetUngroupedEpisodeAiredDate(
            workspace!,
            episodeId,
            airedDate));
    }

    internal async Task SelectImageAsync(ImageAssetPurpose purpose)
    {
        string? sourcePath = dialogService.SelectImageFile(purpose);
        if (sourcePath is null)
        {
            SetStatus(AppStrings.OperationCanceled, StatusPresentationKind.Neutral);
            return;
        }

        if (workspace is null)
        {
            return;
        }

        await RunOperationAsync(
            AppStrings.LoadingImage,
            async token =>
            {
                ImageInspectionResult result =
                    await workspaceService.SelectImageReplacementAsync(
                        workspace,
                        purpose,
                        sourcePath,
                        token).ConfigureAwait(true);
                if (result.IsSuccess)
                {
                    await RefreshImagePreviewAsync(purpose, token)
                        .ConfigureAwait(true);
                    SetStatus(AppStrings.ImageSelected, StatusPresentationKind.Success);
                }
                else
                {
                    SetStatus(
                        UiText.FormatImageStatus(result.Status),
                        result.Status == ImageInspectionStatus.Canceled
                            ? StatusPresentationKind.Warning
                            : StatusPresentationKind.Error);
                }

                RefreshWorkspaceState();
            }).ConfigureAwait(true);
    }

    internal void DeleteImage(ImageAssetPurpose purpose)
    {
        if (workspace is null || !dialogService.ConfirmImageDeletion(purpose))
        {
            return;
        }

        ApplyWorkspaceEdit(() => workspaceService.RequestImageDeletion(
            workspace,
            purpose));
        ImagePanelViewModel panel = GetImagePanel(purpose);
        WorkspaceImage image = purpose == ImageAssetPurpose.Poster
            ? workspace.Poster
            : workspace.Fanart;
        if (image.IntentKind == ImageEditIntentKind.Delete)
        {
            panel.PreviewSource = null;
            panel.StatusText = AppStrings.ImagePendingDeletion;
        }

        panel.RefreshCommands();
    }

    internal async Task KeepImageAsync(ImageAssetPurpose purpose)
    {
        if (workspace is null)
        {
            return;
        }

        ApplyWorkspaceEdit(() => workspaceService.KeepImage(workspace, purpose));
        await RunOperationAsync(
            AppStrings.LoadingImage,
            async token =>
            {
                await RefreshImagePreviewAsync(purpose, token).ConfigureAwait(true);
                ImagePanelViewModel panel = GetImagePanel(purpose);
                SetStatus(
                    panel.StatusText,
                    panel.HasPreview
                        ? StatusPresentationKind.Success
                        : StatusPresentationKind.Neutral);
            }).ConfigureAwait(true);
    }

    internal void RequestNfoRebuild(Guid documentId, string fileName)
    {
        if (workspace is null || !dialogService.ConfirmNfoRebuild(fileName))
        {
            return;
        }

        ApplyWorkspaceEdit(() =>
        {
            if (!workspaceService.RequestNfoRebuild(workspace, documentId))
            {
                SetStatus(AppStrings.RebuildUnavailable, StatusPresentationKind.Error);
                return;
            }

            SetStatus(AppStrings.NfoPendingRebuild, StatusPresentationKind.Warning);
        });
    }

    internal async Task LocateNfoAsync(string nfoFilePath)
    {
        await RunOperationAsync(
            AppStrings.OpeningFileLocation,
            async token =>
            {
                FileRevealResult result = await fileRevealService.RevealAsync(
                    nfoFilePath,
                    token).ConfigureAwait(true);
                SetStatus(
                    UiText.FormatFileRevealStatus(result.Status),
                    result.IsRevealed
                        ? StatusPresentationKind.Success
                        : result.Status == FileRevealStatus.Canceled
                            ? StatusPresentationKind.Warning
                            : StatusPresentationKind.Error);
            }).ConfigureAwait(true);
    }

    private bool CanStartOperation()
    {
        return !IsBusy;
    }

    private async Task OpenFolderAsync()
    {
        string? selectedDirectory = dialogService.SelectConcertDirectory(
            workspace?.ConcertDirectory);
        if (selectedDirectory is null
            || !await ConfirmUnsavedChangesAsync().ConfigureAwait(true))
        {
            return;
        }

        await RunOperationAsync(
            AppStrings.LoadingDirectory,
            token => LoadDirectoryCoreAsync(selectedDirectory, token))
            .ConfigureAwait(true);
    }

    private async Task ReloadAsync()
    {
        string directory = workspace?.ConcertDirectory ?? CurrentDirectory;
        if (RequiresPartialImageReload)
        {
            await RunOperationAsync(
                AppStrings.LoadingDirectory,
                ReloadAfterPartialImageSaveCoreAsync).ConfigureAwait(true);
            return;
        }

        if (!await ConfirmUnsavedChangesAsync().ConfigureAwait(true))
        {
            return;
        }

        await RunOperationAsync(
            AppStrings.LoadingDirectory,
            token => LoadDirectoryCoreAsync(directory, token)).ConfigureAwait(true);
    }

    private async Task<bool> ConfirmUnsavedChangesAsync()
    {
        if (workspace?.IsDirty != true)
        {
            return true;
        }

        if (workspace.RequiresReload)
        {
            return dialogService.ConfirmRequiredReloadDiscard();
        }

        UnsavedChangesChoice choice = dialogService.ConfirmUnsavedChanges();
        if (choice == UnsavedChangesChoice.Cancel)
        {
            return false;
        }

        if (choice == UnsavedChangesChoice.Discard)
        {
            return true;
        }

        await RunOperationAsync(
            AppStrings.Saving,
            SaveCoreAsync).ConfigureAwait(true);
        return workspace is null || !workspace.IsDirty;
    }

    private async Task<bool> LoadDirectoryCoreAsync(
        string directory,
        CancellationToken cancellationToken)
    {
        ConcertWorkspaceLoadResult result = await workspaceService.LoadAsync(
            directory,
            cancellationToken).ConfigureAwait(true);
        return await ApplyLoadResultAsync(
            result,
            directory,
            preserveWorkspaceOnFailure: false,
            cancellationToken).ConfigureAwait(true);
    }

    private async Task<bool> ApplyLoadResultAsync(
        ConcertWorkspaceLoadResult result,
        string directory,
        bool preserveWorkspaceOnFailure,
        CancellationToken cancellationToken)
    {
        if (result.IsLoaded)
        {
            workspace = result.Workspace!;
            latestSaveResult = null;
            CurrentDirectory = workspace.ConcertDirectory;
            PopulateWorkspace();
            await RefreshImagePreviewAsync(
                ImageAssetPurpose.Poster,
                cancellationToken).ConfigureAwait(true);
            await RefreshImagePreviewAsync(
                ImageAssetPurpose.Fanart,
                cancellationToken).ConfigureAwait(true);
            SetStatus(
                string.Format(
                    CultureInfo.CurrentCulture,
                    DirectoryLoadedFormat,
                    workspace.Episodes.Count),
                workspace.Problems.Count == 0
                    ? StatusPresentationKind.Success
                    : StatusPresentationKind.Warning);
            return true;
        }

        if (result.Status == ConcertWorkspaceLoadStatus.MediaBasenameConflict)
        {
            if (!preserveWorkspaceOnFailure)
            {
                workspace = null;
                latestSaveResult = null;
            }

            CurrentDirectory = directory;
            if (!preserveWorkspaceOnFailure)
            {
                ClearWorkspaceProjection();
            }
            else
            {
                RefreshWorkspaceState(latestSaveResult);
            }

            string conflictNames = string.Join(", ", result.MediaConflictFileNames);
            AddIssue(new UserIssueViewModel(
                string.Format(
                    CultureInfo.CurrentCulture,
                    MediaConflictFormat,
                    conflictNames),
                IsError: true,
                conflictNames));
            OnPropertyChanged(nameof(HasIssues));
            SetStatus(AppStrings.MediaConflictStatus, StatusPresentationKind.Error);
            return false;
        }

        if (preserveWorkspaceOnFailure)
        {
            RefreshWorkspaceState(latestSaveResult);
        }

        foreach (ConcertWorkspaceProblem problem in result.Problems)
        {
            AddIssue(new UserIssueViewModel(
                UiText.FormatWorkspaceProblem(problem),
                UiText.IsWorkspaceProblemError(problem.Code),
                string.Empty));
        }

        OnPropertyChanged(nameof(HasIssues));
        SetStatus(
            UiText.FormatWorkspaceLoadStatus(result.Status, result.Problems),
            result.Status == ConcertWorkspaceLoadStatus.Canceled
                ? StatusPresentationKind.Warning
                : StatusPresentationKind.Error);
        return false;
    }

    private void PopulateWorkspace()
    {
        if (workspace is null)
        {
            ClearWorkspaceProjection();
            return;
        }

        isSynchronizing = true;
        try
        {
            showTitle = workspace.Show.Title;
            showYear = workspace.Show.Year?.ToString(CultureInfo.InvariantCulture)
                ?? string.Empty;
            showPlot = workspace.Show.Plot ?? string.Empty;
            OnPropertyChanged(nameof(ShowTitle));
            OnPropertyChanged(nameof(ShowYear));
            OnPropertyChanged(nameof(ShowPlot));
        }
        finally
        {
            isSynchronizing = false;
        }

        var episodeViewModels = workspace.Episodes.ToDictionary(
            static episode => episode.Id,
            episode => new EpisodeItemViewModel(this, episode));
        dayGroups.Clear();
        foreach (WorkspaceDayGroup group in workspace.DayGroups)
        {
            EpisodeItemViewModel[] groupEpisodes = group.EpisodeIds
                .Select(id => episodeViewModels[id])
                .ToArray();
            dayGroups.Add(new DayGroupViewModel(this, group, groupEpisodes));
        }

        ungroupedEpisodes.Clear();
        foreach (WorkspaceEpisode episode in workspace.UngroupedEpisodes)
        {
            ungroupedEpisodes.Add(episodeViewModels[episode.Id]);
        }

        if (workspace.Episodes.Count > 0)
        {
            // The grids are still receiving their item collections here. Selecting the
            // detail item does not require synchronizing their SelectedItem bindings.
            SelectedEpisode = episodeViewModels[workspace.Episodes[0].Id];
        }

        OnPropertyChanged(nameof(ShowNfoStatusText));
        OnPropertyChanged(nameof(ShowNfoCanRebuild));
        RefreshWorkspaceState();
    }

    private void ClearWorkspaceProjection()
    {
        isSynchronizing = true;
        try
        {
            showTitle = string.Empty;
            showYear = string.Empty;
            showPlot = string.Empty;
            OnPropertyChanged(nameof(ShowTitle));
            OnPropertyChanged(nameof(ShowYear));
            OnPropertyChanged(nameof(ShowPlot));
        }
        finally
        {
            isSynchronizing = false;
        }

        dayGroups.Clear();
        ungroupedEpisodes.Clear();
        SelectedEpisode = null;
        UngroupedSelectedEpisode = null;
        issues.Clear();
        Poster.PreviewSource = null;
        Fanart.PreviewSource = null;
        Poster.StatusText = AppStrings.NoImage;
        Fanart.StatusText = AppStrings.NoImage;
        RefreshWorkspaceState();
    }

    private async Task SaveAsync()
    {
        await RunOperationAsync(AppStrings.Saving, SaveCoreAsync)
            .ConfigureAwait(true);
    }

    private async Task SaveCoreAsync(CancellationToken cancellationToken)
    {
        if (workspace is null)
        {
            return;
        }

        ConcertWorkspaceSaveResult result;
        if (latestSaveResult is not null
            && (workspace.LatestSaveAttemptNumber > 0
                || workspace.RequiresReload)
            && latestSaveResult.Status is not (
                ConcertWorkspaceSaveStatus.Succeeded or
                ConcertWorkspaceSaveStatus.NothingToSave))
        {
            result = latestSaveResult;
        }
        else
        {
            result = await workspaceService.SaveAsync(
                workspace,
                cancellationToken).ConfigureAwait(true);
            latestSaveResult = result;
        }

        await PresentSaveResultAsync(result, cancellationToken)
            .ConfigureAwait(true);
    }

    private async Task PresentSaveResultAsync(
        ConcertWorkspaceSaveResult result,
        CancellationToken cancellationToken)
    {
        SetStatus(
            UiText.FormatWorkspaceSaveStatus(result.Status),
            UiText.GetSaveStatusKind(result.Status));
        RefreshWorkspaceState(result);

        if (result.Status == ConcertWorkspaceSaveStatus.Succeeded)
        {
            bool reloaded = await LoadDirectoryCoreAsync(
                workspace!.ConcertDirectory,
                cancellationToken).ConfigureAwait(true);
            if (reloaded)
            {
                SetStatus(AppStrings.SaveSucceeded, StatusPresentationKind.Success);
            }
            else
            {
                dialogService.ShowMessage(
                    AppStrings.SaveSucceededReloadFailed,
                    AppMessageKind.Warning);
            }

            return;
        }

        if (result.Status == ConcertWorkspaceSaveStatus.NothingToSave)
        {
            return;
        }

        if (result.Status == ConcertWorkspaceSaveStatus.MediaChanged)
        {
            if (!dialogService.ConfirmRequiredReloadDiscard())
            {
                return;
            }

            bool reloaded = await LoadDirectoryCoreAsync(
                workspace!.ConcertDirectory,
                cancellationToken).ConfigureAwait(true);
            if (!reloaded)
            {
                dialogService.ShowMessage(
                    AppStrings.MediaChangedReloadFailed,
                    AppMessageKind.Warning);
            }

            return;
        }

        if (result.RequiresReload)
        {
            dialogService.ShowMessage(
                AppStrings.ImagePartialRequiresReload,
                AppMessageKind.Warning);
            await ReloadAfterPartialImageSaveCoreAsync(cancellationToken)
                .ConfigureAwait(true);
            return;
        }

        SaveRecoveryOption[] options = result.Items
            .Select(CreateRecoveryOption)
            .ToArray();
        if (!options.Any(static option => option.CanRetry))
        {
            return;
        }

        SaveRecoverySelection? selection = dialogService.SelectSaveRecovery(options);
        if (selection is null)
        {
            return;
        }

        if (selection.ForceOverwriteItemIds.Count > 0)
        {
            string[] forcedNames = options
                .Where(option => selection.ForceOverwriteItemIds.Contains(
                    option.ItemId))
                .Select(static option => option.ItemName)
                .ToArray();
            if (!dialogService.ConfirmForceOverwrite(forcedNames))
            {
                return;
            }
        }

        result = await workspaceService.RetryAsync(
            workspace!,
            selection.ItemIds,
            selection.ForceOverwriteItemIds,
            cancellationToken).ConfigureAwait(true);
        latestSaveResult = result;
        await PresentSaveResultAsync(result, cancellationToken)
            .ConfigureAwait(true);
    }

    private SaveRecoveryOption CreateRecoveryOption(
        ConcertWorkspaceSaveItemResult item)
    {
        ConcertWorkspace currentWorkspace = workspace
            ?? throw new InvalidOperationException(
                "A save recovery option requires an active workspace.");
        bool canRetry = CanRetrySaveItem(item);
        bool canForce = item.Problems.SelectMany(
                static problem => problem.RecoveryActions)
            .Contains(ConcertSaveRecoveryAction.ForceOverwrite);
        return new SaveRecoveryOption(
            item.ItemId,
            UiText.GetSaveItemName(currentWorkspace, item.ItemId, item.Kind),
            UiText.FormatSaveItemStatus(item.Status),
            canRetry,
            canForce);
    }

    internal static bool CanRetrySaveItem(ConcertWorkspaceSaveItemResult item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return item.Status is
            ConcertSaveItemExecutionStatus.Failed or
            ConcertSaveItemExecutionStatus.Conflict or
            ConcertSaveItemExecutionStatus.Canceled or
            ConcertSaveItemExecutionStatus.NotAttempted
            && item.Problems.SelectMany(
                    static problem => problem.RecoveryActions)
                .Contains(ConcertSaveRecoveryAction.Retry);
    }

    private void RenumberEpisodes()
    {
        if (workspace is null)
        {
            return;
        }

        var preview = workspaceService.CreateRenumberingPreview(workspace);
        if (!preview.HasChanges || !dialogService.ConfirmRenumbering(preview))
        {
            return;
        }

        if (workspaceService.TryApplyRenumbering(workspace, preview))
        {
            RefreshEpisodeRows();
            RefreshWorkspaceState();
        }
    }

    private void RequestShowNfoRebuild()
    {
        if (workspace is not null)
        {
            RequestNfoRebuild(workspace.Show.Id, Path.GetFileName(
                workspace.Show.NfoFilePath));
        }
    }

    private async Task OpenLogsAsync()
    {
        await RunOperationAsync(
            AppStrings.OpeningLogDirectory,
            async token =>
            {
                AppLogDirectoryOpenResult result =
                    await logDirectoryService.OpenAsync(token).ConfigureAwait(true);
                SetStatus(
                    UiText.FormatLogDirectoryStatus(result.Status),
                    result.IsOpened
                        ? StatusPresentationKind.Success
                        : result.Status == AppLogDirectoryOpenStatus.Canceled
                            ? StatusPresentationKind.Warning
                            : StatusPresentationKind.Error);
            }).ConfigureAwait(true);
    }

    private void ApplyWorkspaceEdit(Action edit)
    {
        ArgumentNullException.ThrowIfNull(edit);
        if (workspace is null || isSynchronizing)
        {
            return;
        }

        try
        {
            edit();
            if (workspace.LatestSaveAttemptNumber == 0)
            {
                latestSaveResult = null;
            }

            RefreshWorkspaceState();
        }
        catch (InvalidOperationException)
        {
            SetStatus(AppStrings.ReloadBeforeEditing, StatusPresentationKind.Warning);
        }
        catch (ArgumentException)
        {
            SetStatus(AppStrings.InvalidEdit, StatusPresentationKind.Error);
        }
    }

    private async Task RefreshImagePreviewAsync(
        ImageAssetPurpose purpose,
        CancellationToken cancellationToken)
    {
        ImagePanelViewModel panel = GetImagePanel(purpose);
        if (workspace is null)
        {
            panel.PreviewSource = null;
            panel.StatusText = AppStrings.NoImage;
            panel.RefreshCommands();
            return;
        }

        (int width, int height) = purpose == ImageAssetPurpose.Poster
            ? (480, 720)
            : (800, 450);
        ImagePreviewResult preview = await workspaceService.CreateImagePreviewAsync(
            workspace,
            purpose,
            width,
            height,
            cancellationToken).ConfigureAwait(true);
        if (preview.IsSuccess && preview.Preview is not null)
        {
            ImagePreviewSourceResult source = previewSourceFactory.Create(
                preview.Preview);
            panel.PreviewSource = source.Source;
            panel.StatusText = source.IsCreated
                ? AppStrings.ImageReady
                : AppStrings.ImagePreviewFailed;
        }
        else
        {
            panel.PreviewSource = null;
            panel.StatusText = preview.Status == ImageInspectionStatus.FileNotFound
                ? AppStrings.NoImage
                : UiText.FormatImageStatus(preview.Status);
        }

        panel.RefreshCommands();
    }

    private ImagePanelViewModel GetImagePanel(ImageAssetPurpose purpose)
    {
        return purpose == ImageAssetPurpose.Poster ? Poster : Fanart;
    }

    private void RefreshEpisodeRows()
    {
        foreach (DayGroupViewModel group in dayGroups)
        {
            group.Refresh();
        }

        foreach (EpisodeItemViewModel episode in ungroupedEpisodes)
        {
            episode.Refresh();
        }
    }

    private void RefreshWorkspaceState(ConcertWorkspaceSaveResult? saveResult = null)
    {
        issues.Clear();
        foreach (UserIssueViewModel issue in persistentIssues)
        {
            AddIssue(issue);
        }

        if (workspace is not null)
        {
            foreach (ConcertWorkspaceProblem problem in workspace.Problems)
            {
                AddIssue(new UserIssueViewModel(
                    UiText.FormatWorkspaceProblem(problem),
                    UiText.IsWorkspaceProblemError(problem.Code),
                    UiText.GetWorkspaceProblemTarget(workspace, problem)));
            }

            foreach (ValidationIssue issue in workspace.ValidationIssues)
            {
                AddIssue(new UserIssueViewModel(
                    UiText.FormatValidationIssueMessage(issue),
                    issue.Severity == ValidationIssueSeverity.Error,
                    issue.TargetFileName ?? string.Empty));
            }
        }

        if (saveResult is not null)
        {
            foreach (ConcertWorkspaceSaveProblem problem in saveResult.Problems)
            {
                AddIssue(new UserIssueViewModel(
                    UiText.FormatSaveProblem(problem.Code),
                    IsSaveProblemError(problem.Code),
                    GetSaveProblemTarget(saveResult, problem)));
            }

            foreach (ConcertWorkspaceSaveItemResult item in saveResult.Items)
            {
                string targetName = workspace is null
                    ? string.Empty
                    : UiText.GetSaveItemName(
                        workspace,
                        item.ItemId,
                        item.Kind);
                foreach (ConcertWorkspaceSaveProblem problem in item.Problems)
                {
                    AddIssue(new UserIssueViewModel(
                        UiText.FormatSaveProblem(problem.Code),
                        IsSaveProblemError(problem.Code),
                        targetName));
                }
            }
        }

        OnPropertyChanged(nameof(HasWorkspace));
        OnPropertyChanged(nameof(IsDirty));
        OnPropertyChanged(nameof(RequiresReload));
        OnPropertyChanged(nameof(CanUseWorkspaceCommands));
        OnPropertyChanged(nameof(CanEditWorkspace));
        OnPropertyChanged(nameof(CanSave));
        OnPropertyChanged(nameof(HasIssues));
        OnPropertyChanged(nameof(ShowNfoStatusText));
        OnPropertyChanged(nameof(ShowNfoCanLocate));
        OnPropertyChanged(nameof(ShowNfoCanRebuild));
        Poster.RefreshCommands();
        Fanart.RefreshCommands();
        NotifyCommandStates();
    }

    private void NotifyCommandStates()
    {
        OpenFolderCommand.NotifyCanExecuteChanged();
        ReloadCommand.NotifyCanExecuteChanged();
        SaveCommand.NotifyCanExecuteChanged();
        CancelCommand.NotifyCanExecuteChanged();
        RenumberCommand.NotifyCanExecuteChanged();
        LocateShowNfoCommand.NotifyCanExecuteChanged();
        RebuildShowNfoCommand.NotifyCanExecuteChanged();
        OpenLogsCommand.NotifyCanExecuteChanged();
        foreach (DayGroupViewModel group in dayGroups)
        {
            group.Refresh();
        }

        foreach (EpisodeItemViewModel episode in ungroupedEpisodes)
        {
            episode.Refresh();
        }

        Poster.RefreshCommands();
        Fanart.RefreshCommands();
    }

    private void CancelCurrentOperation()
    {
        operationCancellation?.Cancel();
    }

    private bool RequiresPartialImageReload => workspace?.RequiresReload == true
        && latestSaveResult?.RequiresReload == true
        && latestSaveResult.Items.Any(static item =>
            (item.Kind is ConcertSaveItemKind.Poster or ConcertSaveItemKind.Fanart)
            && item.Status == ConcertSaveItemExecutionStatus.PartiallySucceeded);

    private async Task<bool> ReloadAfterPartialImageSaveCoreAsync(
        CancellationToken cancellationToken)
    {
        if (workspace is null)
        {
            return false;
        }

        ConcertWorkspace currentWorkspace = workspace;
        ConcertWorkspaceLoadResult reloadResult =
            await workspaceService.ReloadAfterPartialImageSaveAsync(
                currentWorkspace,
                cancellationToken).ConfigureAwait(true);
        bool reloaded = await ApplyLoadResultAsync(
            reloadResult,
            currentWorkspace.ConcertDirectory,
            preserveWorkspaceOnFailure: true,
            cancellationToken).ConfigureAwait(true);
        if (reloaded)
        {
            SetStatus(
                AppStrings.ImagePartialReloaded,
                StatusPresentationKind.Warning);
        }
        else
        {
            dialogService.ShowMessage(
                AppStrings.ImagePartialReloadFailed,
                AppMessageKind.Warning);
        }

        return reloaded;
    }

    private async Task RunOperationAsync(
        string busyMessage,
        Func<CancellationToken, Task> operation,
        CancellationToken externalCancellation = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(busyMessage);
        ArgumentNullException.ThrowIfNull(operation);
        if (IsBusy)
        {
            return;
        }

        using var linkedCancellation = CancellationTokenSource.CreateLinkedTokenSource(
            externalCancellation);
        operationCancellation = linkedCancellation;
        IsBusy = true;
        SetStatus(busyMessage, StatusPresentationKind.Busy);
        try
        {
            await operation(linkedCancellation.Token).ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
            SetStatus(AppStrings.OperationCanceled, StatusPresentationKind.Warning);
        }
        catch (Exception)
        {
            SetStatus(
                AppStrings.UnexpectedOperationFailure,
                StatusPresentationKind.Error);
        }
        finally
        {
            operationCancellation = null;
            IsBusy = false;
        }
    }

    private void SetStatus(string message, StatusPresentationKind kind)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        StatusMessage = message;
        StatusKind = kind;
    }

    private void AddIssue(UserIssueViewModel issue)
    {
        if (!issues.Contains(issue))
        {
            issues.Add(issue);
        }
    }

    private string GetSaveProblemTarget(
        ConcertWorkspaceSaveResult result,
        ConcertWorkspaceSaveProblem problem)
    {
        if (workspace is null || !problem.ItemId.HasValue)
        {
            return string.Empty;
        }

        ConcertWorkspaceSaveItemResult? item = result.Items.FirstOrDefault(
            candidate => candidate.ItemId == problem.ItemId.Value);
        if (item is not null)
        {
            return UiText.GetSaveItemName(
                workspace,
                item.ItemId,
                item.Kind);
        }

        return UiText.GetWorkspaceItemTarget(workspace, problem.ItemId.Value);
    }

    private static bool IsSaveProblemError(ConcertSaveProblemCode code)
    {
        return code is not (
            ConcertSaveProblemCode.Canceled or
            ConcertSaveProblemCode.NotAttempted);
    }
}
