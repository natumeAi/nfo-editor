using LiveNfoEditor.Core.Images;
using LiveNfoEditor.Infrastructure.Images;

namespace LiveNfoEditor.Infrastructure.Tests;

[Trait(TestTraits.TestType, TestTraits.Unit)]
public sealed class ImageSaveRequestValidatorTests
{
    private const string ConcertRootPath = @"X:\Artificial Concert";

    [Fact]
    public async Task DeleteRequestValidatesWithoutReadingAnyImage()
    {
        var assetService = new RecordingImageAssetService();
        var validator = new ImageSaveRequestValidator(assetService);

        ImageSavePreflightResult result = await validator.ValidateAsync(
            CreateDeleteRequest(),
            TestContext.Current.CancellationToken);

        Assert.Equal(ImageSavePreflightStatus.Valid, result.Status);
        Assert.True(result.IsValid);
        Assert.Empty(assetService.Calls);
    }

    [Fact]
    public async Task MediaSourceIsRejectedBeforeImageInspection()
    {
        var assetService = new RecordingImageAssetService();
        var validator = new ImageSaveRequestValidator(assetService);
        ImageSaveRequest request = CreateReplaceRequest(
            ConcertRootPath + @"\opaque.strm");

        ImageSavePreflightResult result = await validator.ValidateAsync(
            request,
            TestContext.Current.CancellationToken);

        Assert.Equal(ImageSavePreflightStatus.InvalidRequest, result.Status);
        Assert.Empty(assetService.Calls);
    }

    [Fact]
    public async Task ReplacementSourceIsReinspectedAgainstPlannedContent()
    {
        var assetService = new RecordingImageAssetService();
        assetService.Enqueue(ImageInspectionResult.CreateSuccess(
            ImageAssetPurpose.Poster,
            ImageActualFormat.Jpeg,
            pixelWidth: 3,
            pixelHeight: 2));
        var validator = new ImageSaveRequestValidator(assetService);
        ImageSaveRequest request = CreateReplaceRequest(
            @"Y:\Selected\source.bin");

        ImageSavePreflightResult result = await validator.ValidateAsync(
            request,
            TestContext.Current.CancellationToken);

        Assert.Equal(ImageSavePreflightStatus.Valid, result.Status);
        ImageReadRequest call = Assert.Single(assetService.Calls);
        Assert.Equal(ImageSourceKind.ExplicitUserSelection, call.SourceKind);
        Assert.Equal(ImageAssetPurpose.Poster, call.Purpose);
        Assert.Equal(@"Y:\Selected\source.bin", call.SourceFilePath);
    }

    [Fact]
    public async Task ReplacementFormatMismatchIsRejected()
    {
        var assetService = new RecordingImageAssetService();
        assetService.Enqueue(ImageInspectionResult.CreateSuccess(
            ImageAssetPurpose.Poster,
            ImageActualFormat.Png,
            pixelWidth: 3,
            pixelHeight: 2));
        var validator = new ImageSaveRequestValidator(assetService);

        ImageSavePreflightResult result = await validator.ValidateAsync(
            CreateReplaceRequest(@"Y:\Selected\source.bin"),
            TestContext.Current.CancellationToken);

        Assert.Equal(ImageSavePreflightStatus.InvalidRequest, result.Status);
        Assert.False(result.IsValid);
    }

    [Theory]
    [InlineData(ImageInspectionStatus.FileNotFound)]
    [InlineData(ImageInspectionStatus.AccessDenied)]
    [InlineData(ImageInspectionStatus.FileLocked)]
    [InlineData(ImageInspectionStatus.AccessFailed)]
    public async Task FileAccessInspectionFailuresAreStructured(
        ImageInspectionStatus inspectionStatus)
    {
        var assetService = new RecordingImageAssetService();
        assetService.Enqueue(ImageInspectionResult.CreateFailure(inspectionStatus));
        var validator = new ImageSaveRequestValidator(assetService);

        ImageSavePreflightResult result = await validator.ValidateAsync(
            CreateReplaceRequest(@"Y:\Selected\source.bin"),
            TestContext.Current.CancellationToken);

        Assert.Equal(ImageSavePreflightStatus.AccessFailed, result.Status);
    }

    [Theory]
    [InlineData(ImageInspectionStatus.EmptyFile)]
    [InlineData(ImageInspectionStatus.UnsupportedFormat)]
    [InlineData(ImageInspectionStatus.InvalidContent)]
    [InlineData(ImageInspectionStatus.SourceDimensionsExceeded)]
    public async Task ContentInspectionFailuresAreInvalidRequests(
        ImageInspectionStatus inspectionStatus)
    {
        var assetService = new RecordingImageAssetService();
        assetService.Enqueue(ImageInspectionResult.CreateFailure(inspectionStatus));
        var validator = new ImageSaveRequestValidator(assetService);

        ImageSavePreflightResult result = await validator.ValidateAsync(
            CreateReplaceRequest(@"Y:\Selected\source.bin"),
            TestContext.Current.CancellationToken);

        Assert.Equal(ImageSavePreflightStatus.InvalidRequest, result.Status);
    }

    [Fact]
    public async Task PreCanceledRequestDoesNotInspectSource()
    {
        var assetService = new RecordingImageAssetService();
        var validator = new ImageSaveRequestValidator(assetService);
        using var source = new CancellationTokenSource();
        source.Cancel();

        ImageSavePreflightResult result = await validator.ValidateAsync(
            CreateReplaceRequest(@"Y:\Selected\source.bin"),
            source.Token);

        Assert.Equal(ImageSavePreflightStatus.Canceled, result.Status);
        Assert.Empty(assetService.Calls);
    }

    [Fact]
    public async Task BoundaryExceptionIsMappedWithoutExposingDiagnostic()
    {
        const string diagnostic =
            @"\\private-server\secret-share\image.jpg credential=secret";
        var assetService = new RecordingImageAssetService();
        assetService.EnqueueException(new IOException(diagnostic));
        var validator = new ImageSaveRequestValidator(assetService);

        ImageSavePreflightResult result = await validator.ValidateAsync(
            CreateReplaceRequest(@"Y:\Selected\source.bin"),
            TestContext.Current.CancellationToken);

        Assert.Equal(ImageSavePreflightStatus.AccessFailed, result.Status);
        Assert.DoesNotContain(
            result.GetType().GetProperties(),
            static property => property.PropertyType == typeof(string)
                || typeof(Exception).IsAssignableFrom(property.PropertyType));
        Assert.DoesNotContain(
            diagnostic,
            result.ToString(),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task ClosedTemporaryCopyUsesSharedContentValidation()
    {
        var assetService = new RecordingImageAssetService();
        assetService.Enqueue(ImageInspectionResult.CreateSuccess(
            ImageAssetPurpose.Poster,
            ImageActualFormat.Jpeg,
            pixelWidth: 3,
            pixelHeight: 2));
        var validator = new ImageSaveRequestValidator(assetService);
        ImageSaveRequest request = CreateReplaceRequest(
            @"Y:\Selected\source.bin");
        string temporaryPath = ConcertRootPath +
            @"\.live-nfo-editor-image-artificial.jpg";

        ImageSavePreflightResult result = await validator.ValidateContentAsync(
            request,
            temporaryPath,
            ImageSourceKind.ApplicationTemporaryCopy,
            TestContext.Current.CancellationToken);

        Assert.Equal(ImageSavePreflightStatus.Valid, result.Status);
        ImageReadRequest call = Assert.Single(assetService.Calls);
        Assert.Equal(ImageSourceKind.ApplicationTemporaryCopy, call.SourceKind);
        Assert.Equal(temporaryPath, call.SourceFilePath);
    }

    private static ImageSaveRequest CreateReplaceRequest(string sourcePath)
    {
        ImageInspectionResult inspection = ImageInspectionResult.CreateSuccess(
            ImageAssetPurpose.Poster,
            ImageActualFormat.Jpeg,
            pixelWidth: 3,
            pixelHeight: 2);
        return new ImageSaveRequest(
            ConcertRootPath,
            ImageAssetPurpose.Poster,
            ImageSaveOperation.Replace,
            expectedAssets: [],
            new ImageReplacementSource(sourcePath, inspection));
    }

    private static ImageSaveRequest CreateDeleteRequest()
    {
        var asset = new ImageManagedAsset(
            "poster.jpg",
            ImageAssetPurpose.Poster,
            ImageFileSnapshot.CreateExisting(
                length: 3,
                DateTimeOffset.UnixEpoch,
                new string('A', 64)),
            ImageInspectionResult.CreateSuccess(
                ImageAssetPurpose.Poster,
                ImageActualFormat.Jpeg,
                pixelWidth: 3,
                pixelHeight: 2));
        return new ImageSaveRequest(
            ConcertRootPath,
            ImageAssetPurpose.Poster,
            ImageSaveOperation.Delete,
            [asset],
            replacementSource: null);
    }

    private sealed class RecordingImageAssetService : IImageAssetService
    {
        private readonly Queue<Func<Task<ImageInspectionResult>>> outcomes = [];

        public List<ImageReadRequest> Calls { get; } = [];

        public void Enqueue(ImageInspectionResult result)
        {
            outcomes.Enqueue(() => Task.FromResult(result));
        }

        public void EnqueueException(Exception exception)
        {
            outcomes.Enqueue(() => Task.FromException<ImageInspectionResult>(
                exception));
        }

        public Task<ImageInspectionResult> InspectAsync(
            ImageReadRequest request,
            CancellationToken cancellationToken)
        {
            Calls.Add(request);
            return outcomes.Dequeue()();
        }

        public Task<ImagePreviewResult> CreatePreviewAsync(
            ImageReadRequest request,
            int maximumPixelWidth,
            int maximumPixelHeight,
            CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }
    }
}
