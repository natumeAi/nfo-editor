using LiveNfoEditor.App.SystemIntegration;
using LiveNfoEditor.Core.Portability;

namespace LiveNfoEditor.App.Lifecycle;

public sealed class WpfApplicationLifecycleService :
    IApplicationLifecycleService
{
    private readonly ISettingsService settingsService;
    private readonly IRecentConcertDirectoryService recentDirectoryService;
    private readonly IWindowPlacementNormalizer placementNormalizer;
    private readonly IWorkingAreaProvider workingAreaProvider;
    private readonly IWindowPlacementAdapter windowPlacementAdapter;

    public WpfApplicationLifecycleService(
        ISettingsService settingsService,
        IRecentConcertDirectoryService recentDirectoryService,
        IWindowPlacementNormalizer placementNormalizer,
        IWorkingAreaProvider workingAreaProvider,
        IWindowPlacementAdapter windowPlacementAdapter)
    {
        this.settingsService = settingsService
            ?? throw new ArgumentNullException(nameof(settingsService));
        this.recentDirectoryService = recentDirectoryService
            ?? throw new ArgumentNullException(nameof(recentDirectoryService));
        this.placementNormalizer = placementNormalizer
            ?? throw new ArgumentNullException(nameof(placementNormalizer));
        this.workingAreaProvider = workingAreaProvider
            ?? throw new ArgumentNullException(nameof(workingAreaProvider));
        this.windowPlacementAdapter = windowPlacementAdapter
            ?? throw new ArgumentNullException(nameof(windowPlacementAdapter));
    }

    public async Task<ApplicationStartupState> LoadAsync(
        CancellationToken cancellationToken)
    {
        SettingsLoadResult? loadResult = null;
        RecentConcertDirectoryResult? recentResult = null;
        WindowPlacementNormalizationResult? normalizationResult = null;
        WindowPlacementApplyResult applyResult =
            WindowPlacementApplyResult.Create(
                WindowPlacementApplyStatus.NotRequested);

        try
        {
            loadResult = await settingsService.LoadAsync(
                cancellationToken);
            if (cancellationToken.IsCancellationRequested
                || loadResult.Status == SettingsLoadStatus.CanceledUsingDefaults)
            {
                return CreateStartupState(
                    ApplicationStartupStatus.Canceled,
                    loadResult,
                    recentResult,
                    normalizationResult,
                    applyResult);
            }

            recentResult = await recentDirectoryService.CheckAsync(
                loadResult.Settings.RecentConcertDirectory,
                cancellationToken);
            if (cancellationToken.IsCancellationRequested
                || recentResult.Status == RecentConcertDirectoryStatus.Canceled)
            {
                return CreateStartupState(
                    ApplicationStartupStatus.Canceled,
                    loadResult,
                    recentResult,
                    normalizationResult,
                    applyResult);
            }

            IReadOnlyList<WindowBounds> workingAreas =
                workingAreaProvider.GetWorkingAreas();
            WindowPlacement? requestedPlacement =
                loadResult.Settings.WindowPlacement;
            if (requestedPlacement is null && workingAreas.Count > 0)
            {
                requestedPlacement = windowPlacementAdapter.Capture().Placement;
            }

            normalizationResult = placementNormalizer.Normalize(
                requestedPlacement,
                workingAreas);
            if (normalizationResult.Placement is not null)
            {
                applyResult = windowPlacementAdapter.Apply(
                    normalizationResult.Placement);
            }

            ApplicationStartupStatus status = GetStartupStatus(
                loadResult.Status,
                normalizationResult.Status,
                applyResult.Status);
            return CreateStartupState(
                status,
                loadResult,
                recentResult,
                normalizationResult,
                applyResult);
        }
        catch (OperationCanceledException)
        {
            return CreateStartupState(
                ApplicationStartupStatus.Canceled,
                loadResult,
                recentResult,
                normalizationResult,
                applyResult);
        }
        catch (Exception)
        {
            return CreateStartupState(
                ApplicationStartupStatus.Failed,
                loadResult,
                recentResult,
                normalizationResult,
                applyResult);
        }
    }

    public WindowPlacementCaptureResult Capture()
    {
        try
        {
            return windowPlacementAdapter.Capture();
        }
        catch (Exception)
        {
            return WindowPlacementCaptureResult.CreateFailure(
                WindowPlacementCaptureStatus.Failed);
        }
    }

    public async Task<ApplicationLifecycleSaveResult> SaveAsync(
        string? recentConcertDirectory,
        CancellationToken cancellationToken)
    {
        WindowPlacementCaptureResult captureResult = Capture();
        try
        {
            WindowPlacement? placement = captureResult.Placement
                ?? settingsService.Current.WindowPlacement;
            ApplicationSettings settings = ApplicationSettings.Create(
                recentConcertDirectory,
                placement);
            SettingsSaveResult saveResult = await settingsService.SaveAsync(
                settings,
                cancellationToken).ConfigureAwait(false);
            return CreateSaveResult(captureResult.Status, saveResult);
        }
        catch (OperationCanceledException)
        {
            return CreateSaveFailure(
                ApplicationLifecycleSaveStatus.Canceled,
                captureResult.Status);
        }
        catch (Exception exception) when (exception is
            ArgumentException or
            NotSupportedException)
        {
            return CreateSaveFailure(
                ApplicationLifecycleSaveStatus.InvalidSettings,
                captureResult.Status);
        }
        catch (Exception)
        {
            return CreateSaveFailure(
                ApplicationLifecycleSaveStatus.Failed,
                captureResult.Status);
        }
    }

    private static ApplicationStartupStatus GetStartupStatus(
        SettingsLoadStatus settingsStatus,
        WindowPlacementNormalizationStatus normalizationStatus,
        WindowPlacementApplyStatus applyStatus)
    {
        if (normalizationStatus ==
            WindowPlacementNormalizationStatus.NoWorkingArea)
        {
            return ApplicationStartupStatus.NoWorkingArea;
        }

        if (applyStatus is not
            WindowPlacementApplyStatus.Applied and not
            WindowPlacementApplyStatus.NotRequested)
        {
            return ApplicationStartupStatus.WindowPlacementFailed;
        }

        return settingsStatus is
            SettingsLoadStatus.InvalidDataUsingDefaults or
            SettingsLoadStatus.UnsupportedVersionUsingDefaults or
            SettingsLoadStatus.ReadFailedUsingDefaults
            ? ApplicationStartupStatus.UsingDefaultSettings
            : ApplicationStartupStatus.Ready;
    }

    private static ApplicationStartupState CreateStartupState(
        ApplicationStartupStatus status,
        SettingsLoadResult? loadResult,
        RecentConcertDirectoryResult? recentResult,
        WindowPlacementNormalizationResult? normalizationResult,
        WindowPlacementApplyResult applyResult)
    {
        return new ApplicationStartupState(
            status,
            loadResult?.Settings ?? ApplicationSettings.Default,
            loadResult?.Status,
            loadResult?.FailureCode ?? SettingsFailureCode.None,
            recentResult?.Status,
            normalizationResult?.Status,
            applyResult.Status);
    }

    private static ApplicationLifecycleSaveResult CreateSaveResult(
        WindowPlacementCaptureStatus captureStatus,
        SettingsSaveResult settingsResult)
    {
        ApplicationLifecycleSaveStatus status = settingsResult.Status switch
        {
            SettingsSaveStatus.Persisted =>
                ApplicationLifecycleSaveStatus.Persisted,
            SettingsSaveStatus.InMemoryOnly =>
                ApplicationLifecycleSaveStatus.InMemoryOnly,
            SettingsSaveStatus.Canceled =>
                ApplicationLifecycleSaveStatus.Canceled,
            _ => ApplicationLifecycleSaveStatus.Failed,
        };
        return new ApplicationLifecycleSaveResult(
            status,
            captureStatus,
            settingsResult.Status,
            settingsResult.FailureStage,
            settingsResult.FailureCode,
            settingsResult.CleanupStatus);
    }

    private static ApplicationLifecycleSaveResult CreateSaveFailure(
        ApplicationLifecycleSaveStatus status,
        WindowPlacementCaptureStatus captureStatus)
    {
        return new ApplicationLifecycleSaveResult(
            status,
            captureStatus,
            settingsSaveStatus: null,
            SettingsFailureStage.None,
            SettingsFailureCode.None,
            SettingsTemporaryFileCleanupStatus.NotRequired);
    }
}
