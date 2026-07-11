using LiveNfoEditor.Core.Images;
using LiveNfoEditor.Infrastructure.Images;

namespace LiveNfoEditor.Infrastructure.Tests;

[Trait(TestTraits.TestType, TestTraits.Unit)]
public sealed class ImageReadLimitsTests
{
    [Theory]
    [InlineData(0L, ImageInspectionStatus.EmptyFile)]
    [InlineData(1L, null)]
    [InlineData(ImageReadLimits.MaximumEncodedFileBytes, null)]
    [InlineData(
        ImageReadLimits.MaximumEncodedFileBytes + 1L,
        ImageInspectionStatus.EncodedFileTooLarge)]
    public void EncodedLengthBoundaryIsInclusive(
        long encodedLength,
        ImageInspectionStatus? expectedStatus)
    {
        Assert.Equal(
            expectedStatus,
            ImageReadLimits.GetEncodedLengthFailure(encodedLength));
    }

    [Theory]
    [InlineData(ImageReadLimits.MaximumSourceDimension, 1, null)]
    [InlineData(8_000, 5_000, null)]
    [InlineData(8_000, 5_001, ImageInspectionStatus.PixelCountExceeded)]
    [InlineData(
        ImageReadLimits.MaximumSourceDimension + 1,
        1,
        ImageInspectionStatus.SourceDimensionsExceeded)]
    [InlineData(0, 1, ImageInspectionStatus.InvalidContent)]
    public void SourceDimensionAndPixelBoundariesAreInclusive(
        int pixelWidth,
        int pixelHeight,
        ImageInspectionStatus? expectedStatus)
    {
        Assert.Equal(
            expectedStatus,
            ImageReadLimits.GetSourceDimensionsFailure(pixelWidth, pixelHeight));
    }

    [Theory]
    [InlineData(1, 1, null)]
    [InlineData(
        ImageReadLimits.MaximumPreviewDimension,
        ImageReadLimits.MaximumPreviewDimension,
        null)]
    [InlineData(0, 1, ImageInspectionStatus.InvalidPreviewDimensions)]
    [InlineData(
        ImageReadLimits.MaximumPreviewDimension + 1,
        1,
        ImageInspectionStatus.PreviewDimensionsExceeded)]
    public void PreviewDimensionBoundaryIsInclusive(
        int maximumWidth,
        int maximumHeight,
        ImageInspectionStatus? expectedStatus)
    {
        Assert.Equal(
            expectedStatus,
            ImageReadLimits.GetPreviewDimensionsFailure(
                maximumWidth,
                maximumHeight));
    }

    [Theory]
    [InlineData(
        ImageReadLimits.MaximumPreviewDimension,
        ImageReadLimits.MaximumPreviewDimension,
        true,
        16_384,
        67_108_864)]
    [InlineData(int.MaxValue, 2, false, 0, 0)]
    public void PreviewBufferLayoutChecksIntegerOverflowBeforeAllocation(
        int pixelWidth,
        int pixelHeight,
        bool expectedSuccess,
        int expectedStride,
        int expectedBufferLength)
    {
        bool success = ImageReadLimits.TryGetBgra32BufferLayout(
            pixelWidth,
            pixelHeight,
            out int stride,
            out int bufferLength);

        Assert.Equal(expectedSuccess, success);
        Assert.Equal(expectedStride, stride);
        Assert.Equal(expectedBufferLength, bufferLength);
    }
}
