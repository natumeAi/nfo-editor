namespace LiveNfoEditor.Core.Portability;

public enum AppLogEventId
{
    None,
    ApplicationStarted,
    ApplicationStopped,
    PortableStorageUnavailable,
    LogRotationFailed,
    LogDirectoryOpenFailed,
    SettingsLoadRecovered,
    SettingsPersistenceFailed,
    OperationFailed,
}
