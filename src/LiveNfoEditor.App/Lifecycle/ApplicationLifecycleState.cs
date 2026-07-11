using LiveNfoEditor.Core.Portability;

namespace LiveNfoEditor.App.Lifecycle;

public enum ApplicationStartupStatus
{
    Ready,
    UsingDefaultSettings,
    NoWorkingArea,
    WindowPlacementFailed,
    Canceled,
    Failed,
}

public sealed class ApplicationStartupState
{
    internal ApplicationStartupState(
        ApplicationStartupStatus status,
        ApplicationSettings settings,
        SettingsLoadStatus? settingsLoadStatus,
        SettingsFailureCode settingsFailureCode,
        RecentConcertDirectoryStatus? recentDirectoryStatus,
        WindowPlacementNormalizationStatus? normalizationStatus,
        WindowPlacementApplyStatus windowPlacementStatus)
    {
        Status = status;
        Settings = settings;
        SettingsLoadStatus = settingsLoadStatus;
        SettingsFailureCode = settingsFailureCode;
        RecentDirectoryStatus = recentDirectoryStatus;
        NormalizationStatus = normalizationStatus;
        WindowPlacementStatus = windowPlacementStatus;
    }

    public ApplicationStartupStatus Status { get; }

    public ApplicationSettings Settings { get; }

    public string? RecentConcertDirectory => Settings.RecentConcertDirectory;

    public SettingsLoadStatus? SettingsLoadStatus { get; }

    public SettingsFailureCode SettingsFailureCode { get; }

    public RecentConcertDirectoryStatus? RecentDirectoryStatus { get; }

    public WindowPlacementNormalizationStatus? NormalizationStatus { get; }

    public WindowPlacementApplyStatus WindowPlacementStatus { get; }
}

public enum ApplicationLifecycleSaveStatus
{
    Persisted,
    InMemoryOnly,
    Canceled,
    InvalidSettings,
    Failed,
}

public sealed class ApplicationLifecycleSaveResult
{
    internal ApplicationLifecycleSaveResult(
        ApplicationLifecycleSaveStatus status,
        WindowPlacementCaptureStatus windowCaptureStatus,
        SettingsSaveStatus? settingsSaveStatus,
        SettingsFailureStage failureStage,
        SettingsFailureCode failureCode,
        SettingsTemporaryFileCleanupStatus cleanupStatus)
    {
        Status = status;
        WindowCaptureStatus = windowCaptureStatus;
        SettingsSaveStatus = settingsSaveStatus;
        FailureStage = failureStage;
        FailureCode = failureCode;
        CleanupStatus = cleanupStatus;
    }

    public ApplicationLifecycleSaveStatus Status { get; }

    public WindowPlacementCaptureStatus WindowCaptureStatus { get; }

    public SettingsSaveStatus? SettingsSaveStatus { get; }

    public SettingsFailureStage FailureStage { get; }

    public SettingsFailureCode FailureCode { get; }

    public SettingsTemporaryFileCleanupStatus CleanupStatus { get; }
}
