using System.Windows.Media;
using System.Windows.Media.Imaging;
using LiveNfoEditor.Core.Images;

namespace LiveNfoEditor.Infrastructure.Tests;

internal static class ArtificialImageFiles
{
    public static void Write(
        string filePath,
        ImageActualFormat format,
        int pixelWidth = 24,
        int pixelHeight = 12)
    {
        Write(filePath, CreateEncoder(format), pixelWidth, pixelHeight);
    }

    public static void WriteGif(
        string filePath,
        int pixelWidth = 24,
        int pixelHeight = 12)
    {
        Write(filePath, new GifBitmapEncoder(), pixelWidth, pixelHeight);
    }

    public static void WriteBitmap(
        string filePath,
        int pixelWidth = 24,
        int pixelHeight = 12)
    {
        Write(filePath, new BmpBitmapEncoder(), pixelWidth, pixelHeight);
    }

    private static void Write(
        string filePath,
        BitmapEncoder encoder,
        int pixelWidth,
        int pixelHeight)
    {
        int stride = checked(pixelWidth * 4);
        byte[] pixels = new byte[checked(stride * pixelHeight)];
        for (int index = 0; index < pixels.Length; index += 4)
        {
            pixels[index] = (byte)(index % 251);
            pixels[index + 1] = 96;
            pixels[index + 2] = 192;
            pixels[index + 3] = 255;
        }

        BitmapSource source = BitmapSource.Create(
            pixelWidth,
            pixelHeight,
            dpiX: 96,
            dpiY: 96,
            PixelFormats.Bgra32,
            palette: null,
            pixels,
            stride);
        source.Freeze();
        encoder.Frames.Add(BitmapFrame.Create(source));

        using var stream = new FileStream(
            filePath,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None);
        encoder.Save(stream);
    }

    private static BitmapEncoder CreateEncoder(ImageActualFormat format)
    {
        return format switch
        {
            ImageActualFormat.Jpeg => new JpegBitmapEncoder { QualityLevel = 90 },
            ImageActualFormat.Png => new PngBitmapEncoder(),
            _ => throw new ArgumentOutOfRangeException(nameof(format)),
        };
    }
}
