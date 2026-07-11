namespace LiveNfoEditor.Core.Portability;

public enum SettingsLoadStatus
{
    Loaded,
    MissingUsingDefaults,
    InvalidDataUsingDefaults,
    UnsupportedVersionUsingDefaults,
    ReadFailedUsingDefaults,
    CanceledUsingDefaults,
}
