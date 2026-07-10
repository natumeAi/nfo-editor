namespace LiveNfoEditor.Core.Nfo;

public enum NfoSaveStatus
{
    Saved,
    NoChanges,
    Conflict,
    InvalidCandidate,
    InvalidPath,
    AccessFailed,
    TemporaryFileCreateFailed,
    TemporaryFileWriteFailed,
    TemporaryFileFlushFailed,
    TemporaryFileCloseFailed,
    ReplaceFailed,
    MoveFailed,
    Canceled,
}
