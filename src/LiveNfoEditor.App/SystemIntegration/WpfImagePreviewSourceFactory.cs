using System.Windows.Media;
using System.Windows.Media.Imaging;
using LiveNfoEditor.Core.Images;

namespace LiveNfoEditor.App.SystemIntegration;

public sealed class WpfImagePreviewSourceFactory : IImagePreviewSourceFactory
{
    private const double DefaultDpi = 96d;

    public ImagePreviewSourceResult Create(ImagePreviewData previewData)
    {
        ArgumentNullException.ThrowIfNull(previewData);

        try
        {
            if (previewData.PixelFormat != ImagePreviewPixelFormat.Bgra32)
            {
                return ImagePreviewSourceResult.CreateFailure();
            }

            BitmapSource source = BitmapSource.Create(
                previewData.PixelWidth,
                previewData.PixelHeight,
                DefaultDpi,
                DefaultDpi,
                PixelFormats.Bgra32,
                palette: null,
                previewData.Pixels.ToArray(),
                previewData.Stride);
            source.Freeze();

            return source.IsFrozen
                ? ImagePreviewSourceResult.CreateSuccess(source)
                : ImagePreviewSourceResult.CreateFailure();
        }
        catch (Exception exception) when (exception is
            ArgumentException or
            InvalidOperationException or
            NotSupportedException or
            OverflowException)
        {
            return ImagePreviewSourceResult.CreateFailure();
        }
    }
}
