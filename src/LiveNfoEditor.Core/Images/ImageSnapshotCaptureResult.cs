namespace LiveNfoEditor.Core.Images;

public sealed record ImageSnapshotCaptureResult
{
    private ImageSnapshotCaptureResult(
        ImageSnapshotCaptureStatus status,
        ImageFileSnapshot? snapshot)
    {
        Status = status;
        Snapshot = snapshot;
    }

    public ImageSnapshotCaptureStatus Status { get; }

    public ImageFileSnapshot? Snapshot { get; }

    public static ImageSnapshotCaptureResult CreateSuccess(
        ImageFileSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        if (!snapshot.Exists)
        {
            throw new ArgumentException(
                "A successful capture requires an existing snapshot.",
                nameof(snapshot));
        }

        return new ImageSnapshotCaptureResult(
            ImageSnapshotCaptureStatus.Success,
            snapshot);
    }

    public static ImageSnapshotCaptureResult Missing { get; } = new(
        ImageSnapshotCaptureStatus.Missing,
        ImageFileSnapshot.Missing);

    public static ImageSnapshotCaptureResult CreateFailure(
        ImageSnapshotCaptureStatus status)
    {
        if (status is ImageSnapshotCaptureStatus.Success or
            ImageSnapshotCaptureStatus.Missing
            || !Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status));
        }

        return new ImageSnapshotCaptureResult(status, snapshot: null);
    }
}
