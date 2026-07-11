namespace LiveNfoEditor.Core.Portability;

public enum SettingsFailureStage
{
    None,
    Read,
    Deserialize,
    DirectoryCreation,
    TemporaryFileCreation,
    Write,
    Flush,
    Close,
    TargetInspection,
    Replace,
    Move,
    Cleanup,
}
