using LiveNfoEditor.Core.Images;
using LiveNfoEditor.Infrastructure.Images;

namespace LiveNfoEditor.Infrastructure.Tests;

public sealed class ImageFileSaveServiceBoundaryTests
{
    [Fact]
    public async Task MediaSourceIsRejectedBeforeConflictOrFileOperations()
    {
        var detector = new StubConflictDetector();
        var operations = new StubWriteOperations();
        ImageSaveRequest request = CreateReplaceRequest(
            sourceFilePath: Path.Combine(Path.GetTempPath(), "entry.mkv"));

        ImageSaveResult result = await CreateService(
            detector,
            operations).SaveAsync(
                request,
                TestContext.Current.CancellationToken);

        Assert.Equal(ImageSaveStatus.InvalidRequest, result.Status);
        Assert.Equal(0, detector.CheckCount);
        Assert.Equal(0, operations.CreateCount);
    }

    [Fact]
    public async Task UnmanagedExpectedPathIsRejectedBeforeFileOperations()
    {
        var detector = new StubConflictDetector();
        var operations = new StubWriteOperations();
        ImageManagedAsset unmanaged = CreateAsset("folder.jpg");
        ImageSaveRequest request = CreateReplaceRequest(
            expectedAssets: [unmanaged]);

        ImageSaveResult result = await CreateService(
            detector,
            operations).SaveAsync(
                request,
                TestContext.Current.CancellationToken);

        Assert.Equal(ImageSaveStatus.InvalidRequest, result.Status);
        Assert.Equal(0, detector.CheckCount);
        Assert.Equal(0, operations.CreateCount);
    }

    [Fact]
    public async Task TemporaryCreateFailureIsStructured()
    {
        var operations = new StubWriteOperations
        {
            CreateException = new IOException("Artificial create failure."),
        };

        ImageSaveResult result = await SaveReplaceAsync(
            new StubConflictDetector(),
            operations);

        Assert.Equal(
            ImageSaveStatus.TemporaryFileCreateFailed,
            result.Status);
        Assert.Equal(ImageTemporaryFileStage.None, result.TemporaryFileStage);
        Assert.Equal(0, operations.CleanupCount);
    }

    [Fact]
    public async Task TemporaryCopyFailureClosesAndCleansOwnedTemporaryFile()
    {
        var temporary = new StubTemporaryFile
        {
            CopyException = new IOException("Artificial copy failure."),
        };
        var operations = new StubWriteOperations(temporary);

        ImageSaveResult result = await SaveReplaceAsync(
            new StubConflictDetector(),
            operations);

        Assert.Equal(
            ImageSaveStatus.TemporaryFileCopyFailed,
            result.Status);
        Assert.Equal(
            ImageTemporaryFileStage.Created,
            result.TemporaryFileStage);
        Assert.True(temporary.DisposeCount > 0);
        Assert.Equal(1, operations.CleanupCount);
        Assert.Equal(
            ImageTemporaryFileCleanupStatus.Succeeded,
            result.TemporaryCleanupStatus);
    }

    [Fact]
    public async Task TemporaryFlushFailureClosesAndCleansOwnedTemporaryFile()
    {
        var temporary = new StubTemporaryFile
        {
            FlushException = new IOException("Artificial flush failure."),
        };
        var operations = new StubWriteOperations(temporary);

        ImageSaveResult result = await SaveReplaceAsync(
            new StubConflictDetector(),
            operations);

        Assert.Equal(
            ImageSaveStatus.TemporaryFileFlushFailed,
            result.Status);
        Assert.Equal(
            ImageTemporaryFileStage.ContentCopied,
            result.TemporaryFileStage);
        Assert.True(temporary.DisposeCount > 0);
        Assert.Equal(1, operations.CleanupCount);
    }

    [Fact]
    public async Task TemporaryCloseFailureRetriesReleaseAndCleansTemporaryFile()
    {
        var temporary = new StubTemporaryFile
        {
            DisposeExceptionCount = 1,
        };
        var operations = new StubWriteOperations(temporary);

        ImageSaveResult result = await SaveReplaceAsync(
            new StubConflictDetector(),
            operations);

        Assert.Equal(
            ImageSaveStatus.TemporaryFileCloseFailed,
            result.Status);
        Assert.Equal(ImageTemporaryFileStage.Flushed, result.TemporaryFileStage);
        Assert.Equal(2, temporary.DisposeCount);
        Assert.Equal(1, operations.CleanupCount);
    }

    [Fact]
    public async Task ConflictAfterTemporaryCloseCleansWithoutCommitting()
    {
        var detector = new StubConflictDetector(
            new ImageFileConflictResult(
                ImageFileConflictStatus.Unchanged),
            new ImageFileConflictResult(
                ImageFileConflictStatus.ContentChanged,
                affectedFileName: "poster.jpg"));
        var operations = new StubWriteOperations();

        ImageSaveResult result = await SaveReplaceAsync(detector, operations);

        Assert.Equal(ImageSaveStatus.Conflict, result.Status);
        Assert.Equal(
            ImageFileConflictStatus.ContentChanged,
            result.ConflictStatus);
        Assert.Equal(ImageTemporaryFileStage.Closed, result.TemporaryFileStage);
        Assert.Equal(1, operations.CleanupCount);
        Assert.Equal(0, operations.ReplaceCount + operations.MoveCount);
    }

    [Fact]
    public async Task CopyCancellationIsStructuredAndCleansTemporaryFile()
    {
        var temporary = new StubTemporaryFile
        {
            CopyException = new OperationCanceledException(),
        };
        var operations = new StubWriteOperations(temporary);

        ImageSaveResult result = await SaveReplaceAsync(
            new StubConflictDetector(),
            operations);

        Assert.Equal(ImageSaveStatus.Canceled, result.Status);
        Assert.True(temporary.DisposeCount > 0);
        Assert.Equal(1, operations.CleanupCount);
    }

    [Fact]
    public async Task ExistingCanonicalTargetUsesReplace()
    {
        var detector = new StubConflictDetector(
            CreateUnchanged("poster.jpg"),
            CreateUnchanged("poster.jpg"));
        var operations = new StubWriteOperations();
        ImageSaveRequest request = CreateReplaceRequest(
            expectedAssets: [CreateAsset("poster.jpg")],
            sourceFilePath: Path.Combine(Path.GetTempPath(), "picked.jpg"));

        ImageSaveResult result = await CreateService(
            detector,
            operations).SaveAsync(
                request,
                TestContext.Current.CancellationToken);

        Assert.Equal(ImageSaveStatus.Saved, result.Status);
        Assert.Equal(1, operations.ReplaceCount);
        Assert.Equal(0, operations.MoveCount);
    }

    [Fact]
    public async Task MissingCanonicalTargetUsesNonOverwritingMove()
    {
        var operations = new StubWriteOperations();

        ImageSaveResult result = await SaveReplaceAsync(
            new StubConflictDetector(),
            operations);

        Assert.Equal(ImageSaveStatus.Saved, result.Status);
        Assert.Equal(0, operations.ReplaceCount);
        Assert.Equal(1, operations.MoveCount);
    }

    [Theory]
    [InlineData(true, ImageSaveStatus.ReplaceFailed)]
    [InlineData(false, ImageSaveStatus.MoveFailed)]
    public async Task CommitFailureHasUnknownOutcomeAndCleansTemporaryFile(
        bool targetExists,
        ImageSaveStatus expectedStatus)
    {
        ImageFileConflictResult check = targetExists
            ? CreateUnchanged("poster.jpg")
            : new ImageFileConflictResult(ImageFileConflictStatus.Unchanged);
        var detector = new StubConflictDetector(check, check);
        var operations = new StubWriteOperations
        {
            ReplaceException = targetExists
                ? new IOException("Artificial replace failure.")
                : null,
            MoveException = targetExists
                ? null
                : new IOException("Artificial move failure."),
        };
        ImageSaveRequest request = CreateReplaceRequest(
            expectedAssets: targetExists ? [CreateAsset("poster.jpg")] : []);

        ImageSaveResult result = await CreateService(
            detector,
            operations).SaveAsync(
                request,
                TestContext.Current.CancellationToken);

        Assert.Equal(expectedStatus, result.Status);
        Assert.Equal(ImageTargetWriteOutcome.Unknown, result.TargetWriteOutcome);
        Assert.Equal(1, operations.CleanupCount);
    }

    [Fact]
    public async Task TemporaryCleanupFailureIsReportedWithoutExceptionText()
    {
        var temporary = new StubTemporaryFile
        {
            CopyException = new IOException("secret artificial source path"),
        };
        var operations = new StubWriteOperations(temporary)
        {
            CleanupException = new IOException("secret cleanup path"),
        };

        ImageSaveResult result = await SaveReplaceAsync(
            new StubConflictDetector(),
            operations);

        Assert.Equal(
            ImageTemporaryFileCleanupStatus.Failed,
            result.TemporaryCleanupStatus);
        Assert.DoesNotContain(
            result.GetType().GetProperties(),
            static property => property.PropertyType == typeof(Exception)
                || property.PropertyType == typeof(byte[]));
    }

    [Fact]
    public async Task VariantCleanupFailureDoesNotRollbackCommittedTarget()
    {
        var check = CreateUnchanged("poster.png");
        var detector = new StubConflictDetector(check, check);
        var operations = new StubWriteOperations
        {
            DeleteException = new IOException("Artificial delete failure."),
        };
        ImageSaveRequest request = CreateReplaceRequest(
            expectedAssets: [CreateAsset("poster.png")]);

        ImageSaveResult result = await CreateService(
            detector,
            operations).SaveAsync(
                request,
                TestContext.Current.CancellationToken);

        Assert.Equal(
            ImageSaveStatus.SavedWithCleanupFailures,
            result.Status);
        Assert.Equal(1, operations.MoveCount);
        Assert.Equal(0, operations.CleanupCount);
        Assert.Equal(
            ImageVariantDeleteStatus.Failed,
            Assert.Single(result.VariantResults).Status);
    }

    [Fact]
    public async Task ExplicitDeleteReportsAlreadyMissingPerVariant()
    {
        var check = CreateUnchanged("poster.jpg");
        var operations = new StubWriteOperations
        {
            DeleteReturnValue = false,
        };
        var request = new ImageSaveRequest(
            Path.GetTempPath(),
            ImageAssetPurpose.Poster,
            ImageSaveOperation.Delete,
            [CreateAsset("poster.jpg")],
            replacementSource: null);

        ImageSaveResult result = await CreateService(
            new StubConflictDetector(check),
            operations).SaveAsync(
                request,
                TestContext.Current.CancellationToken);

        Assert.Equal(ImageSaveStatus.NoChanges, result.Status);
        Assert.Equal(
            ImageVariantDeleteStatus.AlreadyMissing,
            Assert.Single(result.VariantResults).Status);
    }

    [Fact]
    public async Task DeleteCancellationAfterSuccessPreservesPartialResults()
    {
        using var cancellationSource = new CancellationTokenSource();
        var check = CreateUnchanged("poster.jpg", "poster.png");
        var operations = new StubWriteOperations
        {
            OnDelete = cancellationSource.Cancel,
        };
        var request = new ImageSaveRequest(
            Path.GetTempPath(),
            ImageAssetPurpose.Poster,
            ImageSaveOperation.Delete,
            [CreateAsset("poster.jpg"), CreateAsset("poster.png")],
            replacementSource: null);

        ImageSaveResult result = await CreateService(
            new StubConflictDetector(check),
            operations).SaveAsync(
                request,
                cancellationSource.Token);

        Assert.Equal(ImageSaveStatus.DeletedWithFailures, result.Status);
        Assert.Contains(
            result.VariantResults,
            static item => item.Status == ImageVariantDeleteStatus.Deleted);
        Assert.Contains(
            result.VariantResults,
            static item => item.Status == ImageVariantDeleteStatus.NotAttempted);
    }

    [Fact]
    public async Task ForceOverwriteStillRejectsInvalidMediaSource()
    {
        var detector = new StubConflictDetector();
        var operations = new StubWriteOperations();
        ImageSaveRequest request = CreateReplaceRequest(
            sourceFilePath: Path.Combine(Path.GetTempPath(), "entry.strm"),
            conflictResolution: ImageSaveConflictResolution.ForceOverwrite);

        ImageSaveResult result = await CreateService(
            detector,
            operations).SaveAsync(
                request,
                TestContext.Current.CancellationToken);

        Assert.Equal(ImageSaveStatus.InvalidRequest, result.Status);
        Assert.Equal(0, detector.CheckCount);
        Assert.Equal(0, operations.CreateCount);
    }

    [Fact]
    public async Task SaveReusesStageFourAInspectionAndRejectsChangedActualFormat()
    {
        var detector = new StubConflictDetector();
        var operations = new StubWriteOperations();
        var assetService = new StubImageAssetService
        {
            Inspection = ImageInspectionResult.CreateSuccess(
                ImageAssetPurpose.Poster,
                ImageActualFormat.Png,
                20,
                10),
        };
        ImageSaveRequest request = CreateReplaceRequest(
            conflictResolution: ImageSaveConflictResolution.ForceOverwrite);

        ImageSaveResult result = await CreateService(
            detector,
            operations,
            assetService).SaveAsync(
                request,
                TestContext.Current.CancellationToken);

        Assert.Equal(ImageSaveStatus.InvalidRequest, result.Status);
        Assert.Equal(1, assetService.InspectCount);
        Assert.Equal(0, detector.CheckCount);
        Assert.Equal(0, operations.CreateCount);
    }

    [Fact]
    public async Task ClosedTemporaryCopyIsReinspectedBeforeCommit()
    {
        ImageInspectionResult jpeg = ImageInspectionResult.CreateSuccess(
            ImageAssetPurpose.Poster,
            ImageActualFormat.Jpeg,
            20,
            10);
        var detector = new StubConflictDetector();
        var operations = new StubWriteOperations();
        var assetService = new StubImageAssetService
        {
            InspectionSequence =
            [
                jpeg,
                ImageInspectionResult.CreateSuccess(
                    ImageAssetPurpose.Poster,
                    ImageActualFormat.Png,
                    20,
                    10),
            ],
        };

        ImageSaveResult result = await CreateService(
            detector,
            operations,
            assetService).SaveAsync(
                CreateReplaceRequest(
                    conflictResolution:
                        ImageSaveConflictResolution.ForceOverwrite),
                TestContext.Current.CancellationToken);

        Assert.Equal(ImageSaveStatus.InvalidRequest, result.Status);
        Assert.Equal(ImageTemporaryFileStage.Closed, result.TemporaryFileStage);
        Assert.Equal(
            ImageTemporaryFileCleanupStatus.Succeeded,
            result.TemporaryCleanupStatus);
        Assert.Equal(2, assetService.InspectCount);
        Assert.Equal(
            [
                ImageSourceKind.ExplicitUserSelection,
                ImageSourceKind.ApplicationTemporaryCopy,
            ],
            assetService.Requests.Select(static request => request.SourceKind));
        Assert.Equal(1, operations.CleanupCount);
        Assert.Equal(0, operations.ReplaceCount + operations.MoveCount);
    }

    [Theory]
    [InlineData(ImageInspectionStatus.InvalidContent, ImageSaveStatus.InvalidRequest)]
    [InlineData(ImageInspectionStatus.UnsupportedFormat, ImageSaveStatus.InvalidRequest)]
    [InlineData(ImageInspectionStatus.FileLocked, ImageSaveStatus.AccessFailed)]
    [InlineData(ImageInspectionStatus.FileNotFound, ImageSaveStatus.AccessFailed)]
    [InlineData(ImageInspectionStatus.Canceled, ImageSaveStatus.Canceled)]
    public async Task SourceReinspectionFailureIsStructuredBeforeWriting(
        ImageInspectionStatus inspectionStatus,
        ImageSaveStatus expectedStatus)
    {
        var detector = new StubConflictDetector();
        var operations = new StubWriteOperations();
        var assetService = new StubImageAssetService
        {
            Inspection = ImageInspectionResult.CreateFailure(inspectionStatus),
        };

        ImageSaveResult result = await CreateService(
            detector,
            operations,
            assetService).SaveAsync(
                CreateReplaceRequest(),
                TestContext.Current.CancellationToken);

        Assert.Equal(expectedStatus, result.Status);
        Assert.Equal(0, detector.CheckCount);
        Assert.Equal(0, operations.CreateCount);
    }

    [Fact]
    public async Task DerivedTargetAndTemporaryPathsRemainDirectChildrenOfRoot()
    {
        using var directory = new TemporaryImageDirectory();
        string childPath = Directory.CreateDirectory(
            directory.GetPath("child")).FullName;
        string rootWithTraversal = Path.Combine(childPath, "..");
        var operations = new StubWriteOperations();
        ImageSaveRequest request = CreateReplaceRequest(
            concertRootPath: rootWithTraversal);

        ImageSaveResult result = await CreateService(
            new StubConflictDetector(),
            operations).SaveAsync(
                request,
                TestContext.Current.CancellationToken);

        Assert.Equal(ImageSaveStatus.Saved, result.Status);
        Assert.Equal(
            Path.GetFullPath(directory.RootPath),
            Path.GetDirectoryName(operations.CreatedTemporaryPath));
        Assert.Equal(
            Path.GetFullPath(directory.RootPath),
            Path.GetDirectoryName(operations.MovedTargetPath));
        Assert.Equal("poster.jpg", Path.GetFileName(operations.MovedTargetPath));
    }

    private static async Task<ImageSaveResult> SaveReplaceAsync(
        StubConflictDetector detector,
        StubWriteOperations operations)
    {
        return await CreateService(detector, operations).SaveAsync(
            CreateReplaceRequest(),
            TestContext.Current.CancellationToken);
    }

    private static ImageFileSaveService CreateService(
        StubConflictDetector detector,
        StubWriteOperations operations,
        IImageAssetService? imageAssetService = null)
    {
        return new ImageFileSaveService(
            imageAssetService ?? new StubImageAssetService(),
            detector,
            operations);
    }

    private static ImageSaveRequest CreateReplaceRequest(
        string? concertRootPath = null,
        string? sourceFilePath = null,
        IEnumerable<ImageManagedAsset>? expectedAssets = null,
        ImageSaveConflictResolution conflictResolution =
            ImageSaveConflictResolution.CheckForConflict)
    {
        ImageInspectionResult inspection = ImageInspectionResult.CreateSuccess(
            ImageAssetPurpose.Poster,
            ImageActualFormat.Jpeg,
            20,
            10);
        return new ImageSaveRequest(
            concertRootPath ?? Path.GetTempPath(),
            ImageAssetPurpose.Poster,
            ImageSaveOperation.Replace,
            expectedAssets ?? [],
            new ImageReplacementSource(
                sourceFilePath
                    ?? Path.Combine(Path.GetTempPath(), "picked.jpg"),
                inspection),
            conflictResolution);
    }

    private static ImageManagedAsset CreateAsset(string fileName)
    {
        return new ImageManagedAsset(
            fileName,
            ImageAssetPurpose.Poster,
            ImageFileSnapshot.CreateExisting(
                100,
                DateTimeOffset.UnixEpoch,
                new string('A', 64)),
            ImageInspectionResult.CreateSuccess(
                ImageAssetPurpose.Poster,
                string.Equals(
                    Path.GetExtension(fileName),
                    ".png",
                    StringComparison.OrdinalIgnoreCase)
                    ? ImageActualFormat.Png
                    : ImageActualFormat.Jpeg,
                20,
                10));
    }

    private static ImageFileConflictResult CreateUnchanged(
        params string[] fileNames)
    {
        return new ImageFileConflictResult(
            ImageFileConflictStatus.Unchanged,
            fileNames);
    }

    private sealed class StubConflictDetector(
        params ImageFileConflictResult[] results) : IImageFileConflictDetector
    {
        private readonly Queue<ImageFileConflictResult> results = new(
            results.Length == 0
                ? [new ImageFileConflictResult(ImageFileConflictStatus.Unchanged)]
                : results);

        public int CheckCount { get; private set; }

        public Task<ImageFileConflictResult> CheckAsync(
            string concertRootPath,
            ImageAssetPurpose purpose,
            IReadOnlyCollection<ImageManagedAsset> expectedAssets,
            CancellationToken cancellationToken)
        {
            CheckCount++;
            ImageFileConflictResult result = results.Count > 1
                ? results.Dequeue()
                : results.Peek();
            return Task.FromResult(result);
        }
    }

    private sealed class StubImageAssetService : IImageAssetService
    {
        public ImageInspectionResult Inspection { get; init; } =
            ImageInspectionResult.CreateSuccess(
                ImageAssetPurpose.Poster,
                ImageActualFormat.Jpeg,
                20,
                10);

        public IReadOnlyList<ImageInspectionResult>? InspectionSequence { get; init; }

        public List<ImageReadRequest> Requests { get; } = [];

        public int InspectCount { get; private set; }

        public Task<ImageInspectionResult> InspectAsync(
            ImageReadRequest request,
            CancellationToken cancellationToken)
        {
            Requests.Add(request);
            int inspectionIndex = InspectCount;
            InspectCount++;
            ImageInspectionResult result = InspectionSequence is { Count: > 0 }
                ? InspectionSequence[Math.Min(
                    inspectionIndex,
                    InspectionSequence.Count - 1)]
                : Inspection;
            return Task.FromResult(result);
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

    private sealed class StubWriteOperations : IImageFileWriteOperations
    {
        private readonly StubTemporaryFile temporaryFile;

        public StubWriteOperations(StubTemporaryFile? temporaryFile = null)
        {
            this.temporaryFile = temporaryFile ?? new StubTemporaryFile();
        }

        public Exception? CreateException { get; init; }

        public Exception? ReplaceException { get; init; }

        public Exception? MoveException { get; init; }

        public Exception? DeleteException { get; init; }

        public Exception? CleanupException { get; init; }

        public bool DeleteReturnValue { get; init; } = true;

        public Action? OnDelete { get; init; }

        public int CreateCount { get; private set; }

        public int ReplaceCount { get; private set; }

        public int MoveCount { get; private set; }

        public int CleanupCount { get; private set; }

        public string? CreatedTemporaryPath { get; private set; }

        public string? MovedTargetPath { get; private set; }

        public Task<IImageTemporaryFile> CreateTemporaryFileAsync(
            string temporaryFilePath,
            CancellationToken cancellationToken)
        {
            CreateCount++;
            CreatedTemporaryPath = temporaryFilePath;
            if (CreateException is not null)
            {
                throw CreateException;
            }

            Assert.StartsWith(
                SystemImageFileWriteOperations.TemporaryFilePrefix,
                Path.GetFileName(temporaryFilePath),
                StringComparison.Ordinal);
            Assert.Equal(
                ".jpg",
                Path.GetExtension(temporaryFilePath),
                ignoreCase: true);
            return Task.FromResult<IImageTemporaryFile>(temporaryFile);
        }

        public Task ReplaceFileAsync(
            string temporaryFilePath,
            string targetFilePath,
            CancellationToken cancellationToken)
        {
            ReplaceCount++;
            if (ReplaceException is not null)
            {
                throw ReplaceException;
            }

            return Task.CompletedTask;
        }

        public Task MoveFileAsync(
            string temporaryFilePath,
            string targetFilePath,
            CancellationToken cancellationToken)
        {
            MoveCount++;
            MovedTargetPath = targetFilePath;
            if (MoveException is not null)
            {
                throw MoveException;
            }

            return Task.CompletedTask;
        }

        public Task<bool> DeleteManagedFileAsync(
            string managedFilePath,
            CancellationToken cancellationToken)
        {
            if (DeleteException is not null)
            {
                throw DeleteException;
            }

            OnDelete?.Invoke();
            return Task.FromResult(DeleteReturnValue);
        }

        public Task DeleteTemporaryFileIfExistsAsync(
            string temporaryFilePath,
            CancellationToken cancellationToken)
        {
            CleanupCount++;
            if (CleanupException is not null)
            {
                throw CleanupException;
            }

            return Task.CompletedTask;
        }
    }

    private sealed class StubTemporaryFile : IImageTemporaryFile
    {
        public Exception? CopyException { get; init; }

        public Exception? FlushException { get; init; }

        public int DisposeExceptionCount { get; set; }

        public int DisposeCount { get; private set; }

        public Task CopyFromAsync(
            string sourceFilePath,
            CancellationToken cancellationToken)
        {
            if (CopyException is not null)
            {
                throw CopyException;
            }

            return Task.CompletedTask;
        }

        public Task FlushAsync(CancellationToken cancellationToken)
        {
            if (FlushException is not null)
            {
                throw FlushException;
            }

            return Task.CompletedTask;
        }

        public ValueTask DisposeAsync()
        {
            DisposeCount++;
            if (DisposeExceptionCount > 0)
            {
                DisposeExceptionCount--;
                throw new IOException("Artificial close failure.");
            }

            return ValueTask.CompletedTask;
        }
    }
}
