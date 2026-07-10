using System.Security.Cryptography;
using LiveNfoEditor.Core.Images;
using LiveNfoEditor.Infrastructure.Images;

namespace LiveNfoEditor.Infrastructure.Tests;

public sealed class ImageAssetScannerStage4BTests
{
    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Integration)]
    public async Task EmptyDirectoryProducesAnEmptyImageSession()
    {
        using var directory = new TemporaryImageDirectory();
        var scanner = CreateScanner();

        ImageScanResult result = await scanner.ScanAsync(
            directory.RootPath,
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Session!.Poster.CurrentAssets);
        Assert.Empty(result.Session.Fanart.CurrentAssets);
        Assert.Empty(result.Session.UnmanagedNotices);
    }

    [Theory]
    [Trait(TestTraits.TestType, TestTraits.Integration)]
    [InlineData("poster.jpg", ImageAssetPurpose.Poster, ImageActualFormat.Jpeg)]
    [InlineData("POSTER.JPEG", ImageAssetPurpose.Poster, ImageActualFormat.Jpeg)]
    [InlineData("poster.PNG", ImageAssetPurpose.Poster, ImageActualFormat.Png)]
    [InlineData("fanart.JPG", ImageAssetPurpose.Fanart, ImageActualFormat.Jpeg)]
    [InlineData("FANART.png", ImageAssetPurpose.Fanart, ImageActualFormat.Png)]
    public async Task ManagedVariantsAreScannedCaseInsensitively(
        string fileName,
        ImageAssetPurpose purpose,
        ImageActualFormat format)
    {
        using var directory = new TemporaryImageDirectory();
        ArtificialImageFiles.Write(directory.GetPath(fileName), format);

        ImageScanResult result = await CreateScanner().ScanAsync(
            directory.RootPath,
            TestContext.Current.CancellationToken);

        ImageManagedAsset asset = Assert.Single(
            purpose == ImageAssetPurpose.Poster
                ? result.Session!.Poster.CurrentAssets
                : result.Session!.Fanart.CurrentAssets);
        Assert.Equal(fileName, asset.FileName);
        Assert.Equal(format, asset.Inspection.ActualFormat);
        Assert.True(asset.Snapshot.Exists);
    }

    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Integration)]
    public async Task MultipleVariantsRemainPurposeIsolated()
    {
        using var directory = new TemporaryImageDirectory();
        ArtificialImageFiles.Write(
            directory.GetPath("poster.jpg"),
            ImageActualFormat.Jpeg);
        ArtificialImageFiles.Write(
            directory.GetPath("poster.png"),
            ImageActualFormat.Png);
        ArtificialImageFiles.Write(
            directory.GetPath("fanart.jpeg"),
            ImageActualFormat.Jpeg);
        ArtificialImageFiles.Write(
            directory.GetPath("fanart.png"),
            ImageActualFormat.Png);

        ImageScanResult result = await CreateScanner().ScanAsync(
            directory.RootPath,
            TestContext.Current.CancellationToken);

        Assert.Equal(
            ["poster.jpg", "poster.png"],
            result.Session!.Poster.CurrentAssets.Select(
                static asset => asset.FileName));
        Assert.Equal(
            ["fanart.jpeg", "fanart.png"],
            result.Session.Fanart.CurrentAssets.Select(
                static asset => asset.FileName));
    }

    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Integration)]
    public async Task NonCanonicalImagesAreNotManagedAndOnlyProduceNotices()
    {
        using var directory = new TemporaryImageDirectory();
        ArtificialImageFiles.Write(
            directory.GetPath("folder.jpg"),
            ImageActualFormat.Jpeg);
        ArtificialImageFiles.Write(
            directory.GetPath("backdrop.PNG"),
            ImageActualFormat.Png);
        ArtificialImageFiles.Write(
            directory.GetPath("photo.jpeg"),
            ImageActualFormat.Jpeg);

        ImageScanResult result = await CreateScanner().ScanAsync(
            directory.RootPath,
            TestContext.Current.CancellationToken);

        Assert.Empty(result.Session!.Poster.CurrentAssets);
        Assert.Empty(result.Session.Fanart.CurrentAssets);
        Assert.Equal(
            ["backdrop.PNG", "folder.jpg", "photo.jpeg"],
            result.Session.UnmanagedNotices.Select(
                static notice => notice.FileName));
    }

    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Integration)]
    public async Task ScannerDoesNotRecurseIntoSubdirectories()
    {
        using var directory = new TemporaryImageDirectory();
        string nested = Directory.CreateDirectory(
            directory.GetPath("DAY1")).FullName;
        ArtificialImageFiles.Write(
            Path.Combine(nested, "poster.jpg"),
            ImageActualFormat.Jpeg);

        ImageScanResult result = await CreateScanner().ScanAsync(
            directory.RootPath,
            TestContext.Current.CancellationToken);

        Assert.Empty(result.Session!.Poster.CurrentAssets);
        Assert.Empty(result.Session.UnmanagedNotices);
    }

    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Integration)]
    public async Task SnapshotContainsSha256LengthAndUtcLastWriteTime()
    {
        using var directory = new TemporaryImageDirectory();
        string filePath = directory.GetPath("poster.png");
        ArtificialImageFiles.Write(filePath, ImageActualFormat.Png);
        byte[] bytes = File.ReadAllBytes(filePath);
        var info = new FileInfo(filePath);

        ImageScanResult result = await CreateScanner().ScanAsync(
            directory.RootPath,
            TestContext.Current.CancellationToken);

        ImageFileSnapshot snapshot = Assert.Single(
            result.Session!.Poster.CurrentAssets).Snapshot;
        Assert.Equal(bytes.LongLength, snapshot.Length);
        Assert.Equal(
            new DateTimeOffset(info.LastWriteTimeUtc, TimeSpan.Zero),
            snapshot.LastWriteTimeUtc);
        Assert.Equal(
            Convert.ToHexString(SHA256.HashData(bytes)),
            snapshot.Sha256Hash);
    }

    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Integration)]
    public async Task ScannerReusesActualFormatInspectionInsteadOfTheExtension()
    {
        using var directory = new TemporaryImageDirectory();
        ArtificialImageFiles.Write(
            directory.GetPath("poster.jpg"),
            ImageActualFormat.Png);

        ImageScanResult result = await CreateScanner().ScanAsync(
            directory.RootPath,
            TestContext.Current.CancellationToken);

        ImageInspectionResult inspection = Assert.Single(
            result.Session!.Poster.CurrentAssets).Inspection;
        Assert.Equal(ImageActualFormat.Png, inspection.ActualFormat);
        Assert.Equal("poster.png", inspection.CanonicalFileName);
    }

    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Unit)]
    public async Task MediaAndUnsupportedFilesAreNeverCapturedOrInspected()
    {
        var readOperations = new RecordingReadOperations(
            ["concert.mkv", "remote.STRM", "notes.txt"]);
        var assetService = new RecordingAssetService();
        var scanner = new ImageAssetScanner(readOperations, assetService);

        ImageScanResult result = await scanner.ScanAsync(
            Path.GetTempPath(),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(0, readOperations.CaptureCount);
        Assert.Equal(0, assetService.InspectCount);
    }

    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Unit)]
    public async Task PreCanceledScanDoesNotTouchTheFileSystem()
    {
        var readOperations = new RecordingReadOperations([]);
        var scanner = new ImageAssetScanner(
            readOperations,
            new RecordingAssetService());
        using var cancellationSource = new CancellationTokenSource();
        await cancellationSource.CancelAsync();

        ImageScanResult result = await scanner.ScanAsync(
            Path.GetTempPath(),
            cancellationSource.Token);

        Assert.Equal(ImageScanStatus.Canceled, result.Status);
        Assert.Equal(0, readOperations.EnumerateCount);
    }

    private static ImageAssetScanner CreateScanner()
    {
        return new ImageAssetScanner(
            new SystemImageFileReadOperations(),
            new ImageAssetService());
    }

    private sealed class RecordingReadOperations(
        IReadOnlyList<string> fileNames) : IImageFileReadOperations
    {
        public int EnumerateCount { get; private set; }

        public int CaptureCount { get; private set; }

        public Task<IReadOnlyList<string>> EnumerateFileNamesAsync(
            string concertRootPath,
            CancellationToken cancellationToken)
        {
            EnumerateCount++;
            return Task.FromResult(fileNames);
        }

        public Task<ImageSnapshotCaptureResult> CaptureSnapshotAsync(
            string imageFilePath,
            CancellationToken cancellationToken)
        {
            CaptureCount++;
            throw new InvalidOperationException("No image should be captured.");
        }
    }

    private sealed class RecordingAssetService : IImageAssetService
    {
        public int InspectCount { get; private set; }

        public Task<ImageInspectionResult> InspectAsync(
            ImageReadRequest request,
            CancellationToken cancellationToken)
        {
            InspectCount++;
            throw new InvalidOperationException("No image should be inspected.");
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
