using System.Collections.ObjectModel;

namespace LiveNfoEditor.Core.Images;

public sealed class ImageSessionState
{
    public ImageSessionState(
        ImageEditState poster,
        ImageEditState fanart,
        IEnumerable<ImageUnmanagedAssetNotice>? unmanagedNotices = null)
    {
        ArgumentNullException.ThrowIfNull(poster);
        ArgumentNullException.ThrowIfNull(fanart);
        if (poster.Purpose != ImageAssetPurpose.Poster)
        {
            throw new ArgumentException(
                "The poster state must use the poster purpose.",
                nameof(poster));
        }

        if (fanart.Purpose != ImageAssetPurpose.Fanart)
        {
            throw new ArgumentException(
                "The fanart state must use the fanart purpose.",
                nameof(fanart));
        }

        ImageUnmanagedAssetNotice[] noticeSnapshot =
            [.. unmanagedNotices ?? []];
        Poster = poster;
        Fanart = fanart;
        UnmanagedNotices = Array.AsReadOnly(noticeSnapshot);
    }

    public static ImageSessionState Empty { get; } = new(
        new ImageEditState(ImageAssetPurpose.Poster, []),
        new ImageEditState(ImageAssetPurpose.Fanart, []));

    public ImageEditState Poster { get; }

    public ImageEditState Fanart { get; }

    public ReadOnlyCollection<ImageUnmanagedAssetNotice> UnmanagedNotices { get; }
}
