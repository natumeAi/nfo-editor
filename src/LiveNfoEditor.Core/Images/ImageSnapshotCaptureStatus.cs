namespace LiveNfoEditor.Core.Images;

public enum ImageSnapshotCaptureStatus
{
    Success,
    Missing,
    ChangedDuringRead,
    AccessFailed,
    Canceled,
}
