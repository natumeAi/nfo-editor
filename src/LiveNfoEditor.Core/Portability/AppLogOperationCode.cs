namespace LiveNfoEditor.Core.Portability;

public enum AppLogOperationCode
{
    None,
    ApplicationLifecycle,
    CreateDirectory,
    InspectFile,
    OpenFile,
    WriteEntry,
    FlushFile,
    CloseFile,
    RotateFiles,
    CleanupFiles,
    OpenLogDirectory,
    LaunchExplorer,
    LoadSettings,
    SaveSettings,
}
