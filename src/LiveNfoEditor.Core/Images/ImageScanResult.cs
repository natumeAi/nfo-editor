namespace LiveNfoEditor.Core.Images;

public sealed record ImageScanResult
{
    private ImageScanResult(
        ImageScanStatus status,
        ImageSessionState? session)
    {
        Status = status;
        Session = session;
    }

    public ImageScanStatus Status { get; }

    public bool IsSuccess => Status == ImageScanStatus.Success;

    public ImageSessionState? Session { get; }

    public static ImageScanResult CreateSuccess(ImageSessionState session)
    {
        ArgumentNullException.ThrowIfNull(session);
        return new ImageScanResult(ImageScanStatus.Success, session);
    }

    public static ImageScanResult CreateFailure(ImageScanStatus status)
    {
        if (!Enum.IsDefined(status) || status == ImageScanStatus.Success)
        {
            throw new ArgumentOutOfRangeException(nameof(status));
        }

        return new ImageScanResult(status, session: null);
    }
}
