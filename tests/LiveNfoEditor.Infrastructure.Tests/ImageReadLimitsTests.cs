using LiveNfoEditor.Core.Images;
using LiveNfoEditor.Infrastructure.Images;

namespace LiveNfoEditor.Infrastructure.Tests;

public sealed class ImageReadLimitsTests
{
    [Fact]
    public void EncodedLengthBoundaryIsInclusive()
    {
        Assert.Equal(
            ImageInspectionStatus.EmptyFile,
            ImageReadLimits.GetEncodedLengthFailure(0));
        Assert.Null(ImageReadLimits.GetEncodedLengthFailure(1));
        Assert.Null(
            ImageReadLimits.GetEncodedLengthFailure(
                ImageReadLimits.MaximumEncodedFileBytes));
        Assert.Equal(
            ImageInspectionStatus.EncodedFileTooLarge,
            ImageReadLimits.GetEncodedLengthFailure(
                ImageReadLimits.MaximumEncodedFileBytes + 1));
    }

    [Fact]
    public void SourceDimensionAndPixelBoundariesAreInclusive()
    {
        Assert.Null(
            ImageReadLimits.GetSourceDimensionsFailure(
                ImageReadLimits.MaximumSourceDimension,
                pixelHeight: 1));
        Assert.Null(
            ImageReadLimits.GetSourceDimensionsFailure(
                pixelWidth: 8_000,
                pixelHeight: 5_000));
        Assert.Equal(
            ImageInspectionStatus.PixelCountExceeded,
            ImageReadLimits.GetSourceDimensionsFailure(
                pixelWidth: 8_000,
                pixelHeight: 5_001));
        Assert.Equal(
            ImageInspectionStatus.SourceDimensionsExceeded,
            ImageReadLimits.GetSourceDimensionsFailure(
                ImageReadLimits.MaximumSourceDimension + 1,
                pixelHeight: 1));
        Assert.Equal(
            ImageInspectionStatus.InvalidContent,
            ImageReadLimits.GetSourceDimensionsFailure(0, pixelHeight: 1));
    }

    [Fact]
    public void PreviewDimensionBoundaryIsInclusive()
    {
        Assert.Null(ImageReadLimits.GetPreviewDimensionsFailure(1, 1));
        Assert.Null(
            ImageReadLimits.GetPreviewDimensionsFailure(
                ImageReadLimits.MaximumPreviewDimension,
                ImageReadLimits.MaximumPreviewDimension));
        Assert.Equal(
            ImageInspectionStatus.InvalidPreviewDimensions,
            ImageReadLimits.GetPreviewDimensionsFailure(0, 1));
        Assert.Equal(
            ImageInspectionStatus.PreviewDimensionsExceeded,
            ImageReadLimits.GetPreviewDimensionsFailure(
                ImageReadLimits.MaximumPreviewDimension + 1,
                1));
    }

    [Fact]
    public void PreviewBufferLayoutChecksIntegerOverflowBeforeAllocation()
    {
        Assert.True(
            ImageReadLimits.TryGetBgra32BufferLayout(
                ImageReadLimits.MaximumPreviewDimension,
                ImageReadLimits.MaximumPreviewDimension,
                out int stride,
                out int bufferLength));
        Assert.Equal(16_384, stride);
        Assert.Equal(67_108_864, bufferLength);

        Assert.False(
            ImageReadLimits.TryGetBgra32BufferLayout(
                int.MaxValue,
                pixelHeight: 2,
                out _,
                out _));
    }
}
