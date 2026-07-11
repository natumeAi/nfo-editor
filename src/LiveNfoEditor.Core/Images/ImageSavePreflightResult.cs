namespace LiveNfoEditor.Core.Images;

public sealed record ImageSavePreflightResult
{
    public ImageSavePreflightResult(ImageSavePreflightStatus status)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status));
        }

        Status = status;
    }

    public ImageSavePreflightStatus Status { get; }

    public bool IsValid => Status == ImageSavePreflightStatus.Valid;
}
