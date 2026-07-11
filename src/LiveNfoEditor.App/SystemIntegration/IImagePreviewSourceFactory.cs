using System.Windows.Media.Imaging;
using LiveNfoEditor.Core.Images;

namespace LiveNfoEditor.App.SystemIntegration;

public interface IImagePreviewSourceFactory
{
    ImagePreviewSourceResult Create(ImagePreviewData previewData);
}

public enum ImagePreviewSourceStatus
{
    Created,
    ConversionFailed,
}

public sealed class ImagePreviewSourceResult
{
    private ImagePreviewSourceResult(
        ImagePreviewSourceStatus status,
        BitmapSource? source)
    {
        Status = status;
        Source = source;
    }

    public ImagePreviewSourceStatus Status { get; }

    public bool IsCreated => Status == ImagePreviewSourceStatus.Created;

    public BitmapSource? Source { get; }

    public static ImagePreviewSourceResult CreateSuccess(BitmapSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (!source.IsFrozen)
        {
            throw new ArgumentException(
                "A preview source must be frozen before it is returned.",
                nameof(source));
        }

        return new ImagePreviewSourceResult(
            ImagePreviewSourceStatus.Created,
            source);
    }

    public static ImagePreviewSourceResult CreateFailure()
    {
        return new ImagePreviewSourceResult(
            ImagePreviewSourceStatus.ConversionFailed,
            source: null);
    }
}
