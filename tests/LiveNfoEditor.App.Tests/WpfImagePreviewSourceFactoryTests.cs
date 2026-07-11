using System.Windows.Media;
using System.Windows.Media.Imaging;
using LiveNfoEditor.App.SystemIntegration;
using LiveNfoEditor.Core.Images;

namespace LiveNfoEditor.App.Tests;

[Collection(WpfStaTestGroup.Name)]
[Trait(TestTraits.TestType, TestTraits.Integration)]
public sealed class WpfImagePreviewSourceFactoryTests
{
    [Fact]
    public Task CreateReturnsFrozenBgra32SourceWithMatchingPixels()
    {
        return StaTestThread.RunAsync(
            () =>
            {
                byte[] pixels =
                [
                    1, 2, 3, 4,
                    5, 6, 7, 8,
                    9, 10, 11, 12,
                    13, 14, 15, 16,
                ];
                var preview = new ImagePreviewData(
                    pixelWidth: 2,
                    pixelHeight: 2,
                    stride: 8,
                    ImagePreviewPixelFormat.Bgra32,
                    pixels);
                var factory = new WpfImagePreviewSourceFactory();

                ImagePreviewSourceResult result = factory.Create(preview);

                Assert.Equal(ImagePreviewSourceStatus.Created, result.Status);
                BitmapSource source = Assert.IsAssignableFrom<BitmapSource>(
                    result.Source);
                Assert.True(source.IsFrozen);
                Assert.Equal(2, source.PixelWidth);
                Assert.Equal(2, source.PixelHeight);
                Assert.Equal(96d, source.DpiX);
                Assert.Equal(96d, source.DpiY);
                Assert.Equal(PixelFormats.Bgra32, source.Format);

                var copiedPixels = new byte[pixels.Length];
                source.CopyPixels(copiedPixels, stride: 8, offset: 0);
                Assert.Equal(pixels, copiedPixels);
            });
    }
}
