namespace LiveNfoEditor.Core.Portability;

public enum AppLogFailureStage
{
    None,
    DirectoryCreation,
    LengthInspection,
    FileOpen,
    Write,
    Flush,
    Close,
    Rotation,
    Cleanup,
    DirectoryLaunch,
}
