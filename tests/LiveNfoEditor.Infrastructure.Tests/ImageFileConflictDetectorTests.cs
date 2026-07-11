using LiveNfoEditor.Core.Images;
using LiveNfoEditor.Infrastructure.Images;

namespace LiveNfoEditor.Infrastructure.Tests;

public sealed class ImageFileConflictDetectorTests
{
    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Integration)]
    public async Task UnchangedManagedAssetsRemainUnchanged()
    {
        using var directory = new TemporaryImageDirectory();
        ArtificialImageFiles.Write(
            directory.GetPath("poster.jpg"),
            ImageActualFormat.Jpeg);
        ImageManagedAsset expected = await ScanSinglePosterAsync(directory);

        ImageFileConflictResult result = await CreateDetector().CheckAsync(
            directory.RootPath,
            ImageAssetPurpose.Poster,
            [expected],
            TestContext.Current.CancellationToken);

        Assert.Equal(ImageFileConflictStatus.Unchanged, result.Status);
        Assert.Equal(["poster.jpg"], result.CurrentManagedFileNames);
    }

    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Integration)]
    public async Task ExternalCreationIsDetected()
    {
        using var directory = new TemporaryImageDirectory();
        ArtificialImageFiles.Write(
            directory.GetPath("poster.png"),
            ImageActualFormat.Png);

        ImageFileConflictResult result = await CreateDetector().CheckAsync(
            directory.RootPath,
            ImageAssetPurpose.Poster,
            [],
            TestContext.Current.CancellationToken);

        Assert.Equal(ImageFileConflictStatus.TargetCreated, result.Status);
        Assert.Equal("poster.png", result.AffectedFileName);
    }

    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Integration)]
    public async Task ExternalDeletionIsDetected()
    {
        using var directory = new TemporaryImageDirectory();
        string filePath = directory.GetPath("poster.jpg");
        ArtificialImageFiles.Write(filePath, ImageActualFormat.Jpeg);
        ImageManagedAsset expected = await ScanSinglePosterAsync(directory);
        File.Delete(filePath);

        ImageFileConflictResult result = await CreateDetector().CheckAsync(
            directory.RootPath,
            ImageAssetPurpose.Poster,
            [expected],
            TestContext.Current.CancellationToken);

        Assert.Equal(ImageFileConflictStatus.TargetDeleted, result.Status);
    }

    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Integration)]
    public async Task LengthChangeIsDetected()
    {
        using var directory = new TemporaryImageDirectory();
        string filePath = directory.GetPath("poster.jpg");
        ArtificialImageFiles.Write(filePath, ImageActualFormat.Jpeg);
        ImageManagedAsset expected = await ScanSinglePosterAsync(directory);
        await File.AppendAllBytesAsync(
            filePath,
            [1],
            TestContext.Current.CancellationToken);

        ImageFileConflictResult result = await CreateDetector().CheckAsync(
            directory.RootPath,
            ImageAssetPurpose.Poster,
            [expected],
            TestContext.Current.CancellationToken);

        Assert.Equal(ImageFileConflictStatus.LengthChanged, result.Status);
    }

    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Integration)]
    public async Task TimestampChangeIsDetected()
    {
        using var directory = new TemporaryImageDirectory();
        string filePath = directory.GetPath("poster.jpg");
        ArtificialImageFiles.Write(filePath, ImageActualFormat.Jpeg);
        ImageManagedAsset expected = await ScanSinglePosterAsync(directory);
        File.SetLastWriteTimeUtc(
            filePath,
            expected.Snapshot.LastWriteTimeUtc!.Value.UtcDateTime.AddSeconds(4));

        ImageFileConflictResult result = await CreateDetector().CheckAsync(
            directory.RootPath,
            ImageAssetPurpose.Poster,
            [expected],
            TestContext.Current.CancellationToken);

        Assert.Equal(
            ImageFileConflictStatus.LastWriteTimeChanged,
            result.Status);
    }

    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Integration)]
    public async Task SameLengthAndTimestampContentReplacementIsDetectedBySha256()
    {
        using var directory = new TemporaryImageDirectory();
        string filePath = directory.GetPath("poster.png");
        ArtificialImageFiles.Write(filePath, ImageActualFormat.Png);
        ImageManagedAsset expected = await ScanSinglePosterAsync(directory);
        byte[] bytes = File.ReadAllBytes(filePath);
        bytes[^1] ^= 0x01;
        File.WriteAllBytes(filePath, bytes);
        File.SetLastWriteTimeUtc(
            filePath,
            expected.Snapshot.LastWriteTimeUtc!.Value.UtcDateTime);

        ImageFileConflictResult result = await CreateDetector().CheckAsync(
            directory.RootPath,
            ImageAssetPurpose.Poster,
            [expected],
            TestContext.Current.CancellationToken);

        Assert.Equal(ImageFileConflictStatus.ContentChanged, result.Status);
    }

    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Integration)]
    public async Task PosterAndFanartConflictChecksAreIsolated()
    {
        using var directory = new TemporaryImageDirectory();
        ArtificialImageFiles.Write(
            directory.GetPath("poster.jpg"),
            ImageActualFormat.Jpeg);
        ArtificialImageFiles.Write(
            directory.GetPath("fanart.jpg"),
            ImageActualFormat.Jpeg);
        ImageManagedAsset expected = await ScanSinglePosterAsync(directory);
        File.Delete(directory.GetPath("fanart.jpg"));

        ImageFileConflictResult result = await CreateDetector().CheckAsync(
            directory.RootPath,
            ImageAssetPurpose.Poster,
            [expected],
            TestContext.Current.CancellationToken);

        Assert.Equal(ImageFileConflictStatus.Unchanged, result.Status);
    }

    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Unit)]
    public async Task MediaNamesNeverReachSnapshotCapture()
    {
        var operations = new RecordingReadOperations(
            ["concert.mkv", "remote.STRM"]);
        var detector = new ImageFileConflictDetector(operations);

        ImageFileConflictResult result = await detector.CheckAsync(
            Path.GetTempPath(),
            ImageAssetPurpose.Poster,
            [],
            TestContext.Current.CancellationToken);

        Assert.Equal(ImageFileConflictStatus.Unchanged, result.Status);
        Assert.Equal(0, operations.CaptureCount);
    }

    [Theory]
    [Trait(TestTraits.TestType, TestTraits.Unit)]
    [InlineData(true, ImageFileConflictStatus.Canceled)]
    [InlineData(false, ImageFileConflictStatus.AccessFailed)]
    public async Task CancellationOrAccessFailureIsStructured(
        bool cancel,
        ImageFileConflictStatus expectedStatus)
    {
        var detector = new ImageFileConflictDetector(
            new RecordingReadOperations([], cancel: cancel, fail: !cancel));

        ImageFileConflictResult result = await detector.CheckAsync(
            Path.GetTempPath(),
            ImageAssetPurpose.Poster,
            [],
            TestContext.Current.CancellationToken);

        Assert.Equal(expectedStatus, result.Status);
        Assert.Null(result.AffectedFileName);
    }

    private static ImageFileConflictDetector CreateDetector()
    {
        return new ImageFileConflictDetector(
            new SystemImageFileReadOperations());
    }

    private static async Task<ImageManagedAsset> ScanSinglePosterAsync(
        TemporaryImageDirectory directory)
    {
        var scanner = new ImageAssetScanner(
            new SystemImageFileReadOperations(),
            new ImageAssetService());
        ImageScanResult scan = await scanner.ScanAsync(
            directory.RootPath,
            TestContext.Current.CancellationToken);
        return Assert.Single(scan.Session!.Poster.CurrentAssets);
    }

    private sealed class RecordingReadOperations(
        IReadOnlyList<string> fileNames,
        bool cancel = false,
        bool fail = false) : IImageFileReadOperations
    {
        public int CaptureCount { get; private set; }

        public Task<IReadOnlyList<string>> EnumerateFileNamesAsync(
            string concertRootPath,
            CancellationToken cancellationToken)
        {
            if (cancel)
            {
                throw new OperationCanceledException(cancellationToken);
            }

            if (fail)
            {
                throw new IOException("Artificial enumeration failure.");
            }

            return Task.FromResult(fileNames);
        }

        public Task<ImageSnapshotCaptureResult> CaptureSnapshotAsync(
            string imageFilePath,
            CancellationToken cancellationToken)
        {
            CaptureCount++;
            throw new InvalidOperationException("Media must not be captured.");
        }
    }
}
