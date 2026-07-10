namespace LiveNfoEditor.Core.Images;

public sealed class ImagePreviewData
{
    private const int Bgra32BytesPerPixel = 4;
    private readonly byte[] pixels;

    public ImagePreviewData(
        int pixelWidth,
        int pixelHeight,
        int stride,
        ImagePreviewPixelFormat pixelFormat,
        ReadOnlyMemory<byte> pixels)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pixelWidth);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pixelHeight);

        if (pixelFormat != ImagePreviewPixelFormat.Bgra32)
        {
            throw new ArgumentOutOfRangeException(nameof(pixelFormat));
        }

        int minimumStride;
        int expectedLength;
        try
        {
            minimumStride = checked(pixelWidth * Bgra32BytesPerPixel);
            expectedLength = checked(stride * pixelHeight);
        }
        catch (OverflowException)
        {
            throw new ArgumentOutOfRangeException(
                nameof(stride),
                "Preview dimensions exceed the supported buffer size.");
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(stride, minimumStride);

        if (pixels.Length != expectedLength)
        {
            throw new ArgumentException(
                "Pixel data length must match the declared stride and height.",
                nameof(pixels));
        }

        PixelWidth = pixelWidth;
        PixelHeight = pixelHeight;
        Stride = stride;
        PixelFormat = pixelFormat;
        this.pixels = pixels.ToArray();
    }

    public int PixelWidth { get; }

    public int PixelHeight { get; }

    public int Stride { get; }

    public ImagePreviewPixelFormat PixelFormat { get; }

    public ReadOnlyMemory<byte> Pixels => pixels;
}
