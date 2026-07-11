namespace LiveNfoEditor.Core.Images;

public enum ImageSaveStatus
{
    Saved,
    SavedWithCleanupFailures,
    Deleted,
    DeletedWithFailures,
    NoChanges,
    Conflict,
    InvalidRequest,
    AccessFailed,
    TemporaryFileCreateFailed,
    TemporaryFileCopyFailed,
    TemporaryFileFlushFailed,
    TemporaryFileCloseFailed,
    ReplaceFailed,
    MoveFailed,
    DeleteFailed,
    Canceled,
}
