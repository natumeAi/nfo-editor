using LiveNfoEditor.Core.Images;
using LiveNfoEditor.Infrastructure.Images;

namespace LiveNfoEditor.Infrastructure.Tests;

public sealed class ImageAssetServiceTests
{
    [Theory]
    [InlineData(
        ImageActualFormat.Jpeg,
        "POSTER.JPG",
        ImageSourceKind.ManagedAsset,
        ImageAssetPurpose.Poster,
        "poster.jpg")]
    [InlineData(
        ImageActualFormat.Png,
        "poster.PNG",
        ImageSourceKind.ManagedAsset,
        ImageAssetPurpose.Poster,
        "poster.png")]
    [InlineData(
        ImageActualFormat.Jpeg,
        "picked.png",
        ImageSourceKind.ExplicitUserSelection,
        ImageAssetPurpose.Fanart,
        "fanart.jpg")]
    [InlineData(
        ImageActualFormat.Png,
        "picked",
        ImageSourceKind.ExplicitUserSelection,
        ImageAssetPurpose.Fanart,
        "fanart.png")]
    [InlineData(
        ImageActualFormat.Png,
        "picked.JPEG",
        ImageSourceKind.ExplicitUserSelection,
        ImageAssetPurpose.Poster,
        "poster.png")]
    public async Task InspectRecognizesActualContentRegardlessOfExtension(
        ImageActualFormat actualFormat,
        string fileName,
        ImageSourceKind sourceKind,
        ImageAssetPurpose purpose,
        string expectedCanonicalFileName)
    {
        using var directory = new TemporaryDirectory();
        string sourcePath = directory.GetPath(fileName);
        ArtificialImageFiles.Write(sourcePath, actualFormat);
        var service = new ImageAssetService();

        ImageInspectionResult result = await service.InspectAsync(
            CreateRequest(directory.RootPath, sourcePath, purpose, sourceKind),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(actualFormat, result.ActualFormat);
        Assert.Equal(expectedCanonicalFileName, result.CanonicalFileName);
        Assert.Equal(24, result.PixelWidth);
        Assert.Equal(12, result.PixelHeight);
    }

    [Fact]
    public async Task InspectRejectsEmptyTruncatedCorruptDisguisedAndUnsupportedFiles()
    {
        using var directory = new TemporaryDirectory();
        var service = new ImageAssetService();
        var cases = new List<(string Path, ImageInspectionStatus Status)>();

        string emptyPath = directory.GetPath("empty.jpg");
        File.WriteAllBytes(emptyPath, []);
        cases.Add((emptyPath, ImageInspectionStatus.EmptyFile));

        string truncatedPath = directory.GetPath("truncated.jpg");
        File.WriteAllBytes(truncatedPath, [0xFF, 0xD8, 0xFF, 0xE0, 0x00]);
        cases.Add((truncatedPath, ImageInspectionStatus.InvalidContent));

        string corruptPath = directory.GetPath("corrupt.png");
        File.WriteAllBytes(
            corruptPath,
            [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3]);
        cases.Add((corruptPath, ImageInspectionStatus.InvalidContent));

        string disguisedPath = directory.GetPath("disguised.jpg");
        File.WriteAllText(disguisedPath, "not an image");
        cases.Add((disguisedPath, ImageInspectionStatus.InvalidContent));

        string gifPath = directory.GetPath("unsupported.gif");
        ArtificialImageFiles.WriteGif(gifPath);
        cases.Add((gifPath, ImageInspectionStatus.UnsupportedFormat));

        string bitmapPath = directory.GetPath("unsupported.bmp");
        ArtificialImageFiles.WriteBitmap(bitmapPath);
        cases.Add((bitmapPath, ImageInspectionStatus.UnsupportedFormat));

        foreach ((string sourcePath, ImageInspectionStatus expectedStatus) in cases)
        {
            ImageInspectionResult result = await service.InspectAsync(
                CreateRequest(
                    directory.RootPath,
                    sourcePath,
                    ImageAssetPurpose.Poster,
                    ImageSourceKind.ExplicitUserSelection),
                TestContext.Current.CancellationToken);

            Assert.Equal(expectedStatus, result.Status);
            Assert.Null(result.ActualFormat);
            Assert.Null(result.CanonicalFileName);
        }
    }

    [Theory]
    [InlineData(400, 200, 100, 80, 100, 50)]
    [InlineData(200, 400, 80, 100, 50, 100)]
    [InlineData(40, 20, 200, 200, 40, 20)]
    [InlineData(301, 200, 100, 100, 100, 66)]
    public async Task PreviewPreservesRatioHonorsBothBoundsAndDoesNotUpscale(
        int sourceWidth,
        int sourceHeight,
        int maximumWidth,
        int maximumHeight,
        int expectedWidth,
        int expectedHeight)
    {
        using var directory = new TemporaryDirectory();
        string sourcePath = directory.GetPath("picked.png");
        ArtificialImageFiles.Write(
            sourcePath,
            ImageActualFormat.Png,
            sourceWidth,
            sourceHeight);
        var service = new ImageAssetService();

        ImagePreviewResult result = await service.CreatePreviewAsync(
            CreateRequest(
                directory.RootPath,
                sourcePath,
                ImageAssetPurpose.Poster,
                ImageSourceKind.ExplicitUserSelection),
            maximumWidth,
            maximumHeight,
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        ImagePreviewData preview = Assert.IsType<ImagePreviewData>(result.Preview);
        Assert.Equal(expectedWidth, preview.PixelWidth);
        Assert.Equal(expectedHeight, preview.PixelHeight);
        Assert.True(preview.PixelWidth <= maximumWidth);
        Assert.True(preview.PixelHeight <= maximumHeight);
        Assert.Equal(ImagePreviewPixelFormat.Bgra32, preview.PixelFormat);
        Assert.Equal(preview.PixelWidth * 4, preview.Stride);
        Assert.Equal(preview.Stride * preview.PixelHeight, preview.Pixels.Length);
    }

    [Theory]
    [InlineData(0, 100, ImageInspectionStatus.InvalidPreviewDimensions)]
    [InlineData(100, 0, ImageInspectionStatus.InvalidPreviewDimensions)]
    [InlineData(4097, 100, ImageInspectionStatus.PreviewDimensionsExceeded)]
    [InlineData(100, 4097, ImageInspectionStatus.PreviewDimensionsExceeded)]
    public async Task InvalidPreviewBoundsAreRejectedBeforeFileAccess(
        int maximumWidth,
        int maximumHeight,
        ImageInspectionStatus expectedStatus)
    {
        var fileAccess = new RecordingImageFileAccess(
            static _ => throw new InvalidOperationException("Must not open."));
        var service = new ImageAssetService(fileAccess);

        ImagePreviewResult result = await service.CreatePreviewAsync(
            CreateRequest(
                Path.GetTempPath(),
                Path.Combine(Path.GetTempPath(), "picked.png"),
                ImageAssetPurpose.Poster,
                ImageSourceKind.ExplicitUserSelection),
            maximumWidth,
            maximumHeight,
            TestContext.Current.CancellationToken);

        Assert.Equal(expectedStatus, result.Status);
        Assert.Equal(0, fileAccess.OpenCount);
    }

    [Fact]
    public async Task InspectionAndPreviewLeaveSourceBytesLengthAndTimestampUnchanged()
    {
        using var directory = new TemporaryDirectory();
        string sourcePath = directory.GetPath("picked.png");
        ArtificialImageFiles.Write(sourcePath, ImageActualFormat.Png, 120, 80);
        var expectedTimestamp = new DateTime(
            2024,
            5,
            6,
            7,
            8,
            10,
            DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(sourcePath, expectedTimestamp);
        byte[] expectedBytes = File.ReadAllBytes(sourcePath);
        long expectedLength = new FileInfo(sourcePath).Length;
        var service = new ImageAssetService();
        ImageReadRequest request = CreateRequest(
            directory.RootPath,
            sourcePath,
            ImageAssetPurpose.Poster,
            ImageSourceKind.ExplicitUserSelection);

        ImageInspectionResult inspection = await service.InspectAsync(
            request,
            TestContext.Current.CancellationToken);
        ImagePreviewResult preview = await service.CreatePreviewAsync(
            request,
            maximumPixelWidth: 60,
            maximumPixelHeight: 60,
            TestContext.Current.CancellationToken);

        Assert.True(inspection.IsSuccess);
        Assert.True(preview.IsSuccess);
        Assert.Equal(expectedBytes, File.ReadAllBytes(sourcePath));
        Assert.Equal(expectedLength, new FileInfo(sourcePath).Length);
        Assert.Equal(expectedTimestamp, File.GetLastWriteTimeUtc(sourcePath));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SuccessfulReadReleasesSourceHandle(bool createPreview)
    {
        using var directory = new TemporaryDirectory();
        string sourcePath = directory.GetPath("picked.jpg");
        string movedPath = directory.GetPath("moved.jpg");
        ArtificialImageFiles.Write(sourcePath, ImageActualFormat.Jpeg);
        var service = new ImageAssetService();
        ImageReadRequest request = CreateRequest(
            directory.RootPath,
            sourcePath,
            ImageAssetPurpose.Poster,
            ImageSourceKind.ExplicitUserSelection);

        if (createPreview)
        {
            ImagePreviewResult result = await service.CreatePreviewAsync(
                request,
                maximumPixelWidth: 12,
                maximumPixelHeight: 12,
                TestContext.Current.CancellationToken);
            Assert.True(result.IsSuccess);
        }
        else
        {
            ImageInspectionResult result = await service.InspectAsync(
                request,
                TestContext.Current.CancellationToken);
            Assert.True(result.IsSuccess);
        }

        File.Move(sourcePath, movedPath);
        File.Delete(movedPath);
        Assert.False(File.Exists(movedPath));
    }

    [Fact]
    public async Task DecodeFailureReleasesSourceHandle()
    {
        using var directory = new TemporaryDirectory();
        string sourcePath = directory.GetPath("broken.png");
        string movedPath = directory.GetPath("moved.png");
        File.WriteAllBytes(
            sourcePath,
            [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1]);
        var service = new ImageAssetService();

        ImageInspectionResult result = await service.InspectAsync(
            CreateRequest(
                directory.RootPath,
                sourcePath,
                ImageAssetPurpose.Poster,
                ImageSourceKind.ExplicitUserSelection),
            TestContext.Current.CancellationToken);

        Assert.Equal(ImageInspectionStatus.InvalidContent, result.Status);
        File.Move(sourcePath, movedPath);
        File.Delete(movedPath);
        Assert.False(File.Exists(movedPath));
    }

    [Fact]
    public async Task CancellationAfterOpenReleasesSourceHandle()
    {
        using var directory = new TemporaryDirectory();
        string sourcePath = directory.GetPath("picked.png");
        string movedPath = directory.GetPath("moved.png");
        ArtificialImageFiles.Write(sourcePath, ImageActualFormat.Png);
        using var cancellationSource = new CancellationTokenSource();
        var fileAccess = new RecordingImageFileAccess(
            path => new CancelOnFirstReadStream(
                new FileStream(
                    path,
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.Read),
                cancellationSource));
        var service = new ImageAssetService(fileAccess);

        ImageInspectionResult result = await service.InspectAsync(
            CreateRequest(
                directory.RootPath,
                sourcePath,
                ImageAssetPurpose.Poster,
                ImageSourceKind.ExplicitUserSelection),
            cancellationSource.Token);

        Assert.Equal(ImageInspectionStatus.Canceled, result.Status);
        Assert.Equal(1, fileAccess.OpenCount);
        File.Move(sourcePath, movedPath);
        File.Delete(movedPath);
        Assert.False(File.Exists(movedPath));
    }

    [Fact]
    public async Task MissingLockedPermissionAndIoFailuresAreStructured()
    {
        using var directory = new TemporaryDirectory();
        string missingPath = directory.GetPath("missing.png");
        var systemService = new ImageAssetService();
        ImageReadRequest missingRequest = CreateRequest(
            directory.RootPath,
            missingPath,
            ImageAssetPurpose.Poster,
            ImageSourceKind.ExplicitUserSelection);

        ImageInspectionResult missing = await systemService.InspectAsync(
            missingRequest,
            TestContext.Current.CancellationToken);
        Assert.Equal(ImageInspectionStatus.FileNotFound, missing.Status);

        string lockedPath = directory.GetPath("locked.png");
        ArtificialImageFiles.Write(lockedPath, ImageActualFormat.Png);
        using (var lockStream = new FileStream(
            lockedPath,
            FileMode.Open,
            FileAccess.ReadWrite,
            FileShare.None))
        {
            ImageInspectionResult locked = await systemService.InspectAsync(
                CreateRequest(
                    directory.RootPath,
                    lockedPath,
                    ImageAssetPurpose.Poster,
                    ImageSourceKind.ExplicitUserSelection),
                TestContext.Current.CancellationToken);
            Assert.Equal(ImageInspectionStatus.FileLocked, locked.Status);
        }

        ImageInspectionResult denied = await InspectWithOpenFailureAsync(
            new UnauthorizedAccessException());
        ImageInspectionResult ioFailure = await InspectWithOpenFailureAsync(
            new IOException("Artificial read failure."));

        Assert.Equal(ImageInspectionStatus.AccessDenied, denied.Status);
        Assert.Equal(ImageInspectionStatus.AccessFailed, ioFailure.Status);
        Assert.All(
            [missing, denied, ioFailure],
            static result =>
            {
                Assert.Null(result.ActualFormat);
                Assert.Null(result.CanonicalFileName);
            });
    }

    [Fact]
    public async Task ExplicitlySelectedOutsideSourceIsAllowedReadOnly()
    {
        using var rootDirectory = new TemporaryDirectory();
        using var outsideDirectory = new TemporaryDirectory();
        string sourcePath = outsideDirectory.GetPath("selected.png");
        ArtificialImageFiles.Write(sourcePath, ImageActualFormat.Png);
        byte[] expectedBytes = File.ReadAllBytes(sourcePath);
        var service = new ImageAssetService();

        ImageInspectionResult result = await service.InspectAsync(
            CreateRequest(
                rootDirectory.RootPath,
                sourcePath,
                ImageAssetPurpose.Poster,
                ImageSourceKind.ExplicitUserSelection),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(expectedBytes, File.ReadAllBytes(sourcePath));
    }

    [Fact]
    public async Task UnselectedOutsideWrongPurposeAndTraversalPathsAreRejectedBeforeOpen()
    {
        using var directory = new TemporaryDirectory();
        string parentPath = Directory.GetParent(directory.RootPath)!.FullName;
        string outsidePath = Path.Combine(parentPath, "outside-poster.png");
        var fileAccess = new RecordingImageFileAccess(
            static _ => throw new InvalidOperationException("Must not open."));
        var service = new ImageAssetService(fileAccess);

        ImageInspectionResult outside = await service.InspectAsync(
            CreateRequest(
                directory.RootPath,
                outsidePath,
                ImageAssetPurpose.Poster,
                ImageSourceKind.ManagedAsset),
            TestContext.Current.CancellationToken);
        ImageInspectionResult wrongPurpose = await service.InspectAsync(
            CreateRequest(
                directory.RootPath,
                directory.GetPath("poster.png"),
                ImageAssetPurpose.Fanart,
                ImageSourceKind.ManagedAsset),
            TestContext.Current.CancellationToken);
        ImageInspectionResult traversal = await service.InspectAsync(
            CreateRequest(
                directory.RootPath,
                Path.Combine(directory.RootPath, "..", "poster.png"),
                ImageAssetPurpose.Poster,
                ImageSourceKind.ManagedAsset),
            TestContext.Current.CancellationToken);

        Assert.Equal(ImageInspectionStatus.PathNotAllowed, outside.Status);
        Assert.Equal(ImageInspectionStatus.PathNotAllowed, wrongPurpose.Status);
        Assert.Equal(ImageInspectionStatus.PathNotAllowed, traversal.Status);
        Assert.Equal(0, fileAccess.OpenCount);
    }

    [Fact]
    public async Task ApplicationTemporaryCopyMustBeAnOwnedDirectChild()
    {
        using var rootDirectory = new TemporaryDirectory();
        using var outsideDirectory = new TemporaryDirectory();
        string temporaryFileName =
            SystemImageFileWriteOperations.TemporaryFilePrefix
            + Guid.NewGuid().ToString("N")
            + ".png";
        string validPath = rootDirectory.GetPath(temporaryFileName);
        ArtificialImageFiles.Write(validPath, ImageActualFormat.Png);

        ImageInspectionResult valid = await new ImageAssetService().InspectAsync(
            CreateRequest(
                rootDirectory.RootPath,
                validPath,
                ImageAssetPurpose.Poster,
                ImageSourceKind.ApplicationTemporaryCopy),
            TestContext.Current.CancellationToken);

        var fileAccess = new RecordingImageFileAccess(
            static _ => throw new InvalidOperationException("Must not open."));
        var guardedService = new ImageAssetService(fileAccess);
        ImageInspectionResult outside = await guardedService.InspectAsync(
            CreateRequest(
                rootDirectory.RootPath,
                outsideDirectory.GetPath(temporaryFileName),
                ImageAssetPurpose.Poster,
                ImageSourceKind.ApplicationTemporaryCopy),
            TestContext.Current.CancellationToken);
        ImageInspectionResult wrongPrefix = await guardedService.InspectAsync(
            CreateRequest(
                rootDirectory.RootPath,
                rootDirectory.GetPath("selected.png"),
                ImageAssetPurpose.Poster,
                ImageSourceKind.ApplicationTemporaryCopy),
            TestContext.Current.CancellationToken);

        Assert.True(valid.IsSuccess);
        Assert.Equal(ImageInspectionStatus.PathNotAllowed, outside.Status);
        Assert.Equal(ImageInspectionStatus.PathNotAllowed, wrongPrefix.Status);
        Assert.Equal(0, fileAccess.OpenCount);
    }

    [Theory]
    [InlineData("entry.mkv")]
    [InlineData("entry.MKV")]
    [InlineData("entry.strm")]
    [InlineData("entry.STRM")]
    public async Task MediaContentPathsAreRejectedWithoutAnyFileAccess(string fileName)
    {
        using var directory = new TemporaryDirectory();
        var fileAccess = new RecordingImageFileAccess(
            static _ => throw new InvalidOperationException("Must not open media."));
        var service = new ImageAssetService(fileAccess);

        ImageInspectionResult result = await service.InspectAsync(
            CreateRequest(
                directory.RootPath,
                directory.GetPath(fileName),
                ImageAssetPurpose.Poster,
                ImageSourceKind.ExplicitUserSelection),
            TestContext.Current.CancellationToken);

        Assert.Equal(ImageInspectionStatus.PathNotAllowed, result.Status);
        Assert.Equal(0, fileAccess.OpenCount);
    }

    [Fact]
    public async Task InvalidPurposeAndSourceKindAreRejectedWithoutFileAccess()
    {
        using var directory = new TemporaryDirectory();
        var fileAccess = new RecordingImageFileAccess(
            static _ => throw new InvalidOperationException("Must not open."));
        var service = new ImageAssetService(fileAccess);
        string sourcePath = directory.GetPath("poster.png");

        ImageInspectionResult invalidPurpose = await service.InspectAsync(
            CreateRequest(
                directory.RootPath,
                sourcePath,
                (ImageAssetPurpose)999,
                ImageSourceKind.ManagedAsset),
            TestContext.Current.CancellationToken);
        ImageInspectionResult invalidSourceKind = await service.InspectAsync(
            CreateRequest(
                directory.RootPath,
                sourcePath,
                ImageAssetPurpose.Poster,
                (ImageSourceKind)999),
            TestContext.Current.CancellationToken);

        Assert.Equal(ImageInspectionStatus.InvalidPurpose, invalidPurpose.Status);
        Assert.Equal(
            ImageInspectionStatus.InvalidSourceKind,
            invalidSourceKind.Status);
        Assert.Equal(0, fileAccess.OpenCount);
    }

    [Fact]
    public async Task PreCanceledReadIsStructuredAndDoesNotOpenFile()
    {
        var fileAccess = new RecordingImageFileAccess(
            static _ => throw new InvalidOperationException("Must not open."));
        var service = new ImageAssetService(fileAccess);
        using var cancellationSource = new CancellationTokenSource();
        await cancellationSource.CancelAsync();

        ImageInspectionResult inspection = await service.InspectAsync(
            CreateRequest(
                Path.GetTempPath(),
                Path.Combine(Path.GetTempPath(), "picked.png"),
                ImageAssetPurpose.Poster,
                ImageSourceKind.ExplicitUserSelection),
            cancellationSource.Token);
        ImagePreviewResult preview = await service.CreatePreviewAsync(
            CreateRequest(
                Path.GetTempPath(),
                Path.Combine(Path.GetTempPath(), "picked.png"),
                ImageAssetPurpose.Poster,
                ImageSourceKind.ExplicitUserSelection),
            maximumPixelWidth: 100,
            maximumPixelHeight: 100,
            cancellationSource.Token);

        Assert.Equal(ImageInspectionStatus.Canceled, inspection.Status);
        Assert.Equal(ImageInspectionStatus.Canceled, preview.Status);
        Assert.Equal(0, fileAccess.OpenCount);
    }

    [Fact]
    public async Task EncodedFileLimitIsCheckedBeforeReadingOrDecoding()
    {
        var reportedStream = new ReportedLengthStream(
            ImageReadLimits.MaximumEncodedFileBytes + 1);
        var fileAccess = new RecordingImageFileAccess(_ => reportedStream);
        var service = new ImageAssetService(fileAccess);

        ImageInspectionResult result = await service.InspectAsync(
            CreateRequest(
                Path.GetTempPath(),
                Path.Combine(Path.GetTempPath(), "selected.png"),
                ImageAssetPurpose.Poster,
                ImageSourceKind.ExplicitUserSelection),
            TestContext.Current.CancellationToken);

        Assert.Equal(ImageInspectionStatus.EncodedFileTooLarge, result.Status);
        Assert.Equal(0, reportedStream.ReadCount);
        Assert.True(reportedStream.IsDisposed);
    }

    [Fact]
    public async Task OversizedSourceDimensionIsRejectedBeforePreviewAllocation()
    {
        using var directory = new TemporaryDirectory();
        string sourcePath = directory.GetPath("wide.png");
        ArtificialImageFiles.Write(
            sourcePath,
            ImageActualFormat.Png,
            ImageReadLimits.MaximumSourceDimension + 1,
            pixelHeight: 1);
        var service = new ImageAssetService();

        ImagePreviewResult result = await service.CreatePreviewAsync(
            CreateRequest(
                directory.RootPath,
                sourcePath,
                ImageAssetPurpose.Poster,
                ImageSourceKind.ExplicitUserSelection),
            maximumPixelWidth: 100,
            maximumPixelHeight: 100,
            TestContext.Current.CancellationToken);

        Assert.Equal(ImageInspectionStatus.SourceDimensionsExceeded, result.Status);
        File.Delete(sourcePath);
        Assert.False(File.Exists(sourcePath));
    }

    private static async Task<ImageInspectionResult> InspectWithOpenFailureAsync(
        Exception exception)
    {
        var fileAccess = new RecordingImageFileAccess(_ => throw exception);
        var service = new ImageAssetService(fileAccess);
        return await service.InspectAsync(
            CreateRequest(
                Path.GetTempPath(),
                Path.Combine(Path.GetTempPath(), "selected.png"),
                ImageAssetPurpose.Poster,
                ImageSourceKind.ExplicitUserSelection),
            TestContext.Current.CancellationToken);
    }

    private static ImageReadRequest CreateRequest(
        string concertRootPath,
        string sourceFilePath,
        ImageAssetPurpose purpose,
        ImageSourceKind sourceKind)
    {
        return new ImageReadRequest(
            concertRootPath,
            sourceFilePath,
            purpose,
            sourceKind);
    }

    private sealed class RecordingImageFileAccess(
        Func<string, Stream> openRead) : IImageFileAccess
    {
        public int OpenCount { get; private set; }

        public Stream OpenRead(string filePath)
        {
            OpenCount++;
            return openRead(filePath);
        }
    }

    private sealed class CancelOnFirstReadStream(
        Stream inner,
        CancellationTokenSource cancellationSource) : Stream
    {
        public override bool CanRead => inner.CanRead;

        public override bool CanSeek => inner.CanSeek;

        public override bool CanWrite => false;

        public override long Length => inner.Length;

        public override long Position
        {
            get => inner.Position;
            set => inner.Position = value;
        }

        public override void Flush()
        {
            inner.Flush();
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            int bytesRead = inner.Read(buffer, offset, count);
            cancellationSource.Cancel();
            return bytesRead;
        }

        public override int Read(Span<byte> buffer)
        {
            int bytesRead = inner.Read(buffer);
            cancellationSource.Cancel();
            return bytesRead;
        }

        public override long Seek(long offset, SeekOrigin origin)
        {
            return inner.Seek(offset, origin);
        }

        public override void SetLength(long value)
        {
            throw new NotSupportedException();
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            throw new NotSupportedException();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                inner.Dispose();
            }

            base.Dispose(disposing);
        }
    }

    private sealed class ReportedLengthStream(long length) : Stream
    {
        public int ReadCount { get; private set; }

        public bool IsDisposed { get; private set; }

        public override bool CanRead => true;

        public override bool CanSeek => true;

        public override bool CanWrite => false;

        public override long Length => length;

        public override long Position { get; set; }

        public override void Flush()
        {
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            ReadCount++;
            return 0;
        }

        public override int Read(Span<byte> buffer)
        {
            ReadCount++;
            return 0;
        }

        public override long Seek(long offset, SeekOrigin origin)
        {
            Position = offset;
            return Position;
        }

        public override void SetLength(long value)
        {
            throw new NotSupportedException();
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            throw new NotSupportedException();
        }

        protected override void Dispose(bool disposing)
        {
            IsDisposed = true;
            base.Dispose(disposing);
        }
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        public TemporaryDirectory()
        {
            RootPath = Path.Combine(
                Path.GetTempPath(),
                "LiveNfoEditor.Tests",
                Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(RootPath);
        }

        public string RootPath { get; }

        public string GetPath(string fileName)
        {
            return Path.Combine(RootPath, fileName);
        }

        public void Dispose()
        {
            if (Directory.Exists(RootPath))
            {
                Directory.Delete(RootPath, recursive: true);
            }
        }
    }
}
