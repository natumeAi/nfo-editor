namespace LiveNfoEditor.Core.Portability;

public sealed class SettingsSaveResult
{
    private SettingsSaveResult(
        SettingsSaveStatus status,
        SettingsFailureStage failureStage,
        SettingsFailureCode failureCode,
        SettingsTemporaryFileCleanupStatus cleanupStatus)
    {
        Status = status;
        FailureStage = failureStage;
        FailureCode = failureCode;
        CleanupStatus = cleanupStatus;
    }

    public SettingsSaveStatus Status { get; }

    public SettingsFailureStage FailureStage { get; }

    public SettingsFailureCode FailureCode { get; }

    public SettingsTemporaryFileCleanupStatus CleanupStatus { get; }

    public static SettingsSaveResult Create(
        SettingsSaveStatus status,
        SettingsFailureStage failureStage = SettingsFailureStage.None,
        SettingsFailureCode failureCode = SettingsFailureCode.None,
        SettingsTemporaryFileCleanupStatus cleanupStatus =
            SettingsTemporaryFileCleanupStatus.NotRequired)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status));
        }

        if (!Enum.IsDefined(failureStage))
        {
            throw new ArgumentOutOfRangeException(nameof(failureStage));
        }

        if (!Enum.IsDefined(failureCode))
        {
            throw new ArgumentOutOfRangeException(nameof(failureCode));
        }

        if (!Enum.IsDefined(cleanupStatus))
        {
            throw new ArgumentOutOfRangeException(nameof(cleanupStatus));
        }

        bool hasFailure = failureStage != SettingsFailureStage.None
            && failureCode != SettingsFailureCode.None;
        if ((failureStage == SettingsFailureStage.None)
            != (failureCode == SettingsFailureCode.None))
        {
            throw new ArgumentException(
                "The failure stage and code must be present together.",
                nameof(failureCode));
        }

        if (status == SettingsSaveStatus.InMemoryOnly && !hasFailure
            || status != SettingsSaveStatus.InMemoryOnly && hasFailure
            || status != SettingsSaveStatus.InMemoryOnly
                && cleanupStatus != SettingsTemporaryFileCleanupStatus.NotRequired)
        {
            throw new ArgumentException(
                "The failure details must match the save status.",
                nameof(status));
        }

        return new SettingsSaveResult(
            status,
            failureStage,
            failureCode,
            cleanupStatus);
    }
}
