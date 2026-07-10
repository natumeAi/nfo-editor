using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using LiveNfoEditor.Core.Images;

namespace LiveNfoEditor.Infrastructure.Images;

public sealed class ImageFileSaveService : IImageFileSaveService
{
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> PurposeLocks =
        new(StringComparer.OrdinalIgnoreCase);

    private readonly IImageAssetService imageAssetService;
    private readonly IImageFileConflictDetector conflictDetector;
    private readonly IImageFileWriteOperations fileWriteOperations;

    public ImageFileSaveService(
        IImageAssetService imageAssetService,
        IImageFileConflictDetector conflictDetector,
        IImageFileWriteOperations fileWriteOperations)
    {
        ArgumentNullException.ThrowIfNull(imageAssetService);
        ArgumentNullException.ThrowIfNull(conflictDetector);
        ArgumentNullException.ThrowIfNull(fileWriteOperations);
        this.imageAssetService = imageAssetService;
        this.conflictDetector = conflictDetector;
        this.fileWriteOperations = fileWriteOperations;
    }

    public async Task<ImageSaveResult> SaveAsync(
        ImageSaveRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (cancellationToken.IsCancellationRequested)
        {
            return ImageSaveResult.Create(ImageSaveStatus.Canceled);
        }

        if (!ImageSavePathValidator.TryNormalize(
            request,
            out string normalizedRoot,
            out string targetFilePath,
            out string? sourceFilePath))
        {
            return ImageSaveResult.Create(
                ImageSaveStatus.InvalidRequest,
                Enum.IsDefined(request.Purpose) ? request.Purpose : null);
        }

        if (request.Operation == ImageSaveOperation.Replace)
        {
            ImageSaveResult? sourceFailure = await ValidateSourceAsync(
                request,
                normalizedRoot,
                sourceFilePath!,
                cancellationToken).ConfigureAwait(false);
            if (sourceFailure is not null)
            {
                return sourceFailure;
            }
        }

        string lockKey = string.Concat(
            normalizedRoot,
            "|",
            request.Purpose.ToString());
        SemaphoreSlim purposeLock = PurposeLocks.GetOrAdd(
            lockKey,
            static _ => new SemaphoreSlim(1, 1));
        try
        {
            await purposeLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return ImageSaveResult.Create(
                ImageSaveStatus.Canceled,
                request.Purpose);
        }

        try
        {
            ImageFileConflictResult initialCheck =
                await conflictDetector.CheckAsync(
                    normalizedRoot,
                    request.Purpose,
                    request.ExpectedAssets,
                    cancellationToken).ConfigureAwait(false);
            ImageSaveResult? checkFailure = CreateCheckFailure(
                request,
                initialCheck);
            if (checkFailure is not null)
            {
                return checkFailure;
            }

            if (request.ConflictResolution ==
                    ImageSaveConflictResolution.CheckForConflict
                && initialCheck.HasConflict)
            {
                return CreateConflictResult(request, initialCheck.Status);
            }

            if (request.Operation == ImageSaveOperation.Delete)
            {
                return await DeleteAsync(
                    request,
                    normalizedRoot,
                    initialCheck.CurrentManagedFileNames,
                    cancellationToken).ConfigureAwait(false);
            }

            if (IsSameTargetNoOperation(
                request,
                normalizedRoot,
                targetFilePath,
                sourceFilePath!))
            {
                return ImageSaveResult.Create(
                    ImageSaveStatus.NoChanges,
                    request.Purpose);
            }

            return await ReplaceAsync(
                request,
                normalizedRoot,
                targetFilePath,
                sourceFilePath!,
                cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            purposeLock.Release();
        }
    }

    private async Task<ImageSaveResult> ReplaceAsync(
        ImageSaveRequest request,
        string normalizedRoot,
        string targetFilePath,
        string sourceFilePath,
        CancellationToken cancellationToken)
    {
        string temporaryFilePath = Path.Combine(
            normalizedRoot,
            SystemImageFileWriteOperations.TemporaryFilePrefix
            + Guid.NewGuid().ToString("N")
            + Path.GetExtension(targetFilePath).ToLowerInvariant());
        ImageTemporaryFileStage temporaryStage = ImageTemporaryFileStage.None;
        IImageTemporaryFile? temporaryFile = null;

        try
        {
            temporaryFile = await fileWriteOperations.CreateTemporaryFileAsync(
                temporaryFilePath,
                cancellationToken).ConfigureAwait(false);
            temporaryStage = ImageTemporaryFileStage.Created;
        }
        catch (OperationCanceledException)
        {
            return ImageSaveResult.Create(
                ImageSaveStatus.Canceled,
                request.Purpose);
        }
        catch (Exception exception) when (
            ImageFileExceptionClassifier.IsExpected(exception))
        {
            return ImageSaveResult.Create(
                ImageSaveStatus.TemporaryFileCreateFailed,
                request.Purpose);
        }

        try
        {
            await temporaryFile.CopyFromAsync(
                sourceFilePath,
                cancellationToken).ConfigureAwait(false);
            temporaryStage = ImageTemporaryFileStage.ContentCopied;
        }
        catch (OperationCanceledException)
        {
            await TryDisposeAsync(temporaryFile).ConfigureAwait(false);
            return await CreateFailureWithCleanupAsync(
                request,
                ImageSaveStatus.Canceled,
                temporaryStage,
                temporaryFilePath).ConfigureAwait(false);
        }
        catch (Exception exception) when (
            ImageFileExceptionClassifier.IsExpected(exception))
        {
            await TryDisposeAsync(temporaryFile).ConfigureAwait(false);
            return await CreateFailureWithCleanupAsync(
                request,
                ImageSaveStatus.TemporaryFileCopyFailed,
                temporaryStage,
                temporaryFilePath).ConfigureAwait(false);
        }

        try
        {
            await temporaryFile.FlushAsync(cancellationToken).ConfigureAwait(false);
            temporaryStage = ImageTemporaryFileStage.Flushed;
        }
        catch (OperationCanceledException)
        {
            await TryDisposeAsync(temporaryFile).ConfigureAwait(false);
            return await CreateFailureWithCleanupAsync(
                request,
                ImageSaveStatus.Canceled,
                temporaryStage,
                temporaryFilePath).ConfigureAwait(false);
        }
        catch (Exception exception) when (
            ImageFileExceptionClassifier.IsExpected(exception))
        {
            await TryDisposeAsync(temporaryFile).ConfigureAwait(false);
            return await CreateFailureWithCleanupAsync(
                request,
                ImageSaveStatus.TemporaryFileFlushFailed,
                temporaryStage,
                temporaryFilePath).ConfigureAwait(false);
        }

        try
        {
            await temporaryFile.DisposeAsync().ConfigureAwait(false);
            temporaryStage = ImageTemporaryFileStage.Closed;
        }
        catch (Exception exception) when (
            ImageFileExceptionClassifier.IsExpected(exception))
        {
            await TryDisposeAsync(temporaryFile).ConfigureAwait(false);
            return await CreateFailureWithCleanupAsync(
                request,
                ImageSaveStatus.TemporaryFileCloseFailed,
                temporaryStage,
                temporaryFilePath).ConfigureAwait(false);
        }

        ImageSaveStatus? copiedContentFailure =
            await ValidateReplacementContentAsync(
                request,
                normalizedRoot,
                temporaryFilePath,
                ImageSourceKind.ApplicationTemporaryCopy,
                cancellationToken).ConfigureAwait(false);
        if (copiedContentFailure is not null)
        {
            return await CreateFailureWithCleanupAsync(
                request,
                copiedContentFailure.Value,
                temporaryStage,
                temporaryFilePath).ConfigureAwait(false);
        }

        ImageFileConflictResult commitCheck = await conflictDetector.CheckAsync(
            normalizedRoot,
            request.Purpose,
            request.ExpectedAssets,
            cancellationToken).ConfigureAwait(false);
        ImageSaveResult? commitCheckFailure = CreateCheckFailure(
            request,
            commitCheck,
            temporaryStage);
        if (commitCheckFailure is not null)
        {
            return await RecreateWithCleanupAsync(
                commitCheckFailure,
                request,
                temporaryStage,
                temporaryFilePath).ConfigureAwait(false);
        }

        if (request.ConflictResolution ==
                ImageSaveConflictResolution.CheckForConflict
            && commitCheck.HasConflict)
        {
            ImageTemporaryFileCleanupStatus cleanupStatus = await CleanupAsync(
                temporaryFilePath).ConfigureAwait(false);
            return ImageSaveResult.Create(
                ImageSaveStatus.Conflict,
                request.Purpose,
                temporaryStage,
                temporaryCleanupStatus: cleanupStatus,
                conflictStatus: commitCheck.Status);
        }

        if (cancellationToken.IsCancellationRequested)
        {
            return await CreateFailureWithCleanupAsync(
                request,
                ImageSaveStatus.Canceled,
                temporaryStage,
                temporaryFilePath).ConfigureAwait(false);
        }

        string targetFileName = Path.GetFileName(targetFilePath);
        bool targetExists = commitCheck.CurrentManagedFileNames.Contains(
            targetFileName,
            StringComparer.OrdinalIgnoreCase);
        try
        {
            if (targetExists)
            {
                await fileWriteOperations.ReplaceFileAsync(
                    temporaryFilePath,
                    targetFilePath,
                    CancellationToken.None).ConfigureAwait(false);
            }
            else
            {
                await fileWriteOperations.MoveFileAsync(
                    temporaryFilePath,
                    targetFilePath,
                    CancellationToken.None).ConfigureAwait(false);
            }
        }
        catch (Exception exception) when (
            ImageFileExceptionClassifier.IsExpected(exception))
        {
            ImageTemporaryFileCleanupStatus cleanupStatus = await CleanupAsync(
                temporaryFilePath).ConfigureAwait(false);
            return ImageSaveResult.Create(
                targetExists
                    ? ImageSaveStatus.ReplaceFailed
                    : ImageSaveStatus.MoveFailed,
                request.Purpose,
                temporaryStage,
                ImageTargetWriteOutcome.Unknown,
                cleanupStatus);
        }

        IReadOnlyList<ImageVariantDeleteResult> cleanupResults =
            await DeleteVariantsAsync(
                normalizedRoot,
                request.Purpose,
                commitCheck.CurrentManagedFileNames.Where(fileName =>
                    !string.Equals(
                        fileName,
                        targetFileName,
                        StringComparison.OrdinalIgnoreCase))).ConfigureAwait(false);
        bool cleanupFailed = cleanupResults.Any(
            static result => result.Status == ImageVariantDeleteStatus.Failed);
        return ImageSaveResult.Create(
            cleanupFailed
                ? ImageSaveStatus.SavedWithCleanupFailures
                : ImageSaveStatus.Saved,
            request.Purpose,
            temporaryStage,
            targetExists
                ? ImageTargetWriteOutcome.Replaced
                : ImageTargetWriteOutcome.Moved,
            variantResults: cleanupResults);
    }

    private async Task<ImageSaveResult> DeleteAsync(
        ImageSaveRequest request,
        string normalizedRoot,
        ReadOnlyCollection<string> currentManagedFileNames,
        CancellationToken cancellationToken)
    {
        if (currentManagedFileNames.Count == 0)
        {
            return ImageSaveResult.Create(
                ImageSaveStatus.NoChanges,
                request.Purpose);
        }

        List<ImageVariantDeleteResult> results = [];
        string[] orderedNames = currentManagedFileNames
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        bool canceled = false;
        for (int index = 0; index < orderedNames.Length; index++)
        {
            string fileName = orderedNames[index];
            if (cancellationToken.IsCancellationRequested)
            {
                canceled = true;
                AddNotAttempted(results, orderedNames[index..]);
                break;
            }

            if (!ImageManagedPathRules.TryCreateManagedPath(
                normalizedRoot,
                fileName,
                request.Purpose,
                out string managedFilePath))
            {
                results.Add(
                    new ImageVariantDeleteResult(
                        fileName,
                        ImageVariantDeleteStatus.Failed));
                continue;
            }

            try
            {
                bool deleted = await fileWriteOperations.DeleteManagedFileAsync(
                    managedFilePath,
                    cancellationToken).ConfigureAwait(false);
                results.Add(
                    new ImageVariantDeleteResult(
                        fileName,
                        deleted
                            ? ImageVariantDeleteStatus.Deleted
                            : ImageVariantDeleteStatus.AlreadyMissing));
            }
            catch (OperationCanceledException)
            {
                canceled = true;
                results.Add(
                    new ImageVariantDeleteResult(
                        fileName,
                        ImageVariantDeleteStatus.NotAttempted));
                AddNotAttempted(results, orderedNames[(index + 1)..]);
                break;
            }
            catch (Exception exception) when (
                ImageFileExceptionClassifier.IsExpected(exception))
            {
                results.Add(
                    new ImageVariantDeleteResult(
                        fileName,
                        ImageVariantDeleteStatus.Failed));
            }
        }

        int deletedCount = results.Count(static result =>
            result.Status == ImageVariantDeleteStatus.Deleted);
        bool hasFailure = results.Any(static result =>
            result.Status is ImageVariantDeleteStatus.Failed or
                ImageVariantDeleteStatus.NotAttempted);
        ImageSaveStatus status = deletedCount > 0
            ? hasFailure
                ? ImageSaveStatus.DeletedWithFailures
                : ImageSaveStatus.Deleted
            : canceled
                ? ImageSaveStatus.Canceled
                : hasFailure
                    ? ImageSaveStatus.DeleteFailed
                    : ImageSaveStatus.NoChanges;
        return ImageSaveResult.Create(
            status,
            request.Purpose,
            variantResults: results);
    }

    private async Task<IReadOnlyList<ImageVariantDeleteResult>> DeleteVariantsAsync(
        string normalizedRoot,
        ImageAssetPurpose purpose,
        IEnumerable<string> variantFileNames)
    {
        List<ImageVariantDeleteResult> results = [];
        foreach (string fileName in variantFileNames)
        {
            if (!ImageManagedPathRules.TryCreateManagedPath(
                normalizedRoot,
                fileName,
                purpose,
                out string managedFilePath))
            {
                results.Add(
                    new ImageVariantDeleteResult(
                        fileName,
                        ImageVariantDeleteStatus.Failed));
                continue;
            }

            try
            {
                bool deleted = await fileWriteOperations.DeleteManagedFileAsync(
                    managedFilePath,
                    CancellationToken.None).ConfigureAwait(false);
                results.Add(
                    new ImageVariantDeleteResult(
                        fileName,
                        deleted
                            ? ImageVariantDeleteStatus.Deleted
                            : ImageVariantDeleteStatus.AlreadyMissing));
            }
            catch (Exception exception) when (
                ImageFileExceptionClassifier.IsExpected(exception))
            {
                results.Add(
                    new ImageVariantDeleteResult(
                        fileName,
                        ImageVariantDeleteStatus.Failed));
            }
        }

        return results.AsReadOnly();
    }

    private static ImageSaveResult? CreateCheckFailure(
        ImageSaveRequest request,
        ImageFileConflictResult check,
        ImageTemporaryFileStage temporaryStage = ImageTemporaryFileStage.None)
    {
        return check.Status switch
        {
            ImageFileConflictStatus.AccessFailed => ImageSaveResult.Create(
                ImageSaveStatus.AccessFailed,
                request.Purpose,
                temporaryStage),
            ImageFileConflictStatus.Canceled => ImageSaveResult.Create(
                ImageSaveStatus.Canceled,
                request.Purpose,
                temporaryStage),
            _ => null,
        };
    }

    private async Task<ImageSaveResult?> ValidateSourceAsync(
        ImageSaveRequest request,
        string normalizedRoot,
        string sourceFilePath,
        CancellationToken cancellationToken)
    {
        ImageSaveStatus? failureStatus = await ValidateReplacementContentAsync(
            request,
            normalizedRoot,
            sourceFilePath,
            ImageSourceKind.ExplicitUserSelection,
            cancellationToken).ConfigureAwait(false);
        return failureStatus is null
            ? null
            : ImageSaveResult.Create(
                failureStatus.Value,
                request.Purpose);
    }

    private async Task<ImageSaveStatus?> ValidateReplacementContentAsync(
        ImageSaveRequest request,
        string normalizedRoot,
        string imageFilePath,
        ImageSourceKind sourceKind,
        CancellationToken cancellationToken)
    {
        ImageInspectionResult inspection;
        try
        {
            inspection = await imageAssetService.InspectAsync(
                new ImageReadRequest(
                    normalizedRoot,
                    imageFilePath,
                    request.Purpose,
                    sourceKind),
                cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return ImageSaveStatus.Canceled;
        }
        catch (Exception exception) when (
            ImageFileExceptionClassifier.IsExpected(exception))
        {
            return ImageSaveStatus.AccessFailed;
        }

        if (inspection.Status == ImageInspectionStatus.Canceled)
        {
            return ImageSaveStatus.Canceled;
        }

        if (!inspection.IsSuccess)
        {
            bool accessFailure = inspection.Status is
                ImageInspectionStatus.FileNotFound or
                ImageInspectionStatus.AccessDenied or
                ImageInspectionStatus.FileLocked or
                ImageInspectionStatus.AccessFailed;
            return accessFailure
                ? ImageSaveStatus.AccessFailed
                : ImageSaveStatus.InvalidRequest;
        }

        ImageInspectionResult planned = request.ReplacementSource!.Inspection;
        return inspection.Purpose == planned.Purpose
            && inspection.ActualFormat == planned.ActualFormat
            && string.Equals(
                inspection.CanonicalFileName,
                planned.CanonicalFileName,
                StringComparison.Ordinal)
            ? null
            : ImageSaveStatus.InvalidRequest;
    }

    private static ImageSaveResult CreateConflictResult(
        ImageSaveRequest request,
        ImageFileConflictStatus conflictStatus)
    {
        return ImageSaveResult.Create(
            ImageSaveStatus.Conflict,
            request.Purpose,
            conflictStatus: conflictStatus);
    }

    private static bool IsSameTargetNoOperation(
        ImageSaveRequest request,
        string normalizedRoot,
        string targetFilePath,
        string sourceFilePath)
    {
        return request.ExpectedAssets.Count == 1
            && string.Equals(
                request.ExpectedAssets[0].FileName,
                Path.GetFileName(targetFilePath),
                StringComparison.OrdinalIgnoreCase)
            && string.Equals(
                Path.GetFullPath(sourceFilePath),
                Path.GetFullPath(
                    Path.Combine(
                        normalizedRoot,
                        request.ExpectedAssets[0].FileName)),
                StringComparison.OrdinalIgnoreCase);
    }

    private async Task<ImageSaveResult> CreateFailureWithCleanupAsync(
        ImageSaveRequest request,
        ImageSaveStatus status,
        ImageTemporaryFileStage temporaryStage,
        string temporaryFilePath)
    {
        ImageTemporaryFileCleanupStatus cleanupStatus = await CleanupAsync(
            temporaryFilePath).ConfigureAwait(false);
        return ImageSaveResult.Create(
            status,
            request.Purpose,
            temporaryStage,
            temporaryCleanupStatus: cleanupStatus);
    }

    private async Task<ImageSaveResult> RecreateWithCleanupAsync(
        ImageSaveResult result,
        ImageSaveRequest request,
        ImageTemporaryFileStage temporaryStage,
        string temporaryFilePath)
    {
        ImageTemporaryFileCleanupStatus cleanupStatus = await CleanupAsync(
            temporaryFilePath).ConfigureAwait(false);
        return ImageSaveResult.Create(
            result.Status,
            request.Purpose,
            temporaryStage,
            temporaryCleanupStatus: cleanupStatus);
    }

    private async Task<ImageTemporaryFileCleanupStatus> CleanupAsync(
        string temporaryFilePath)
    {
        try
        {
            await fileWriteOperations.DeleteTemporaryFileIfExistsAsync(
                temporaryFilePath,
                CancellationToken.None).ConfigureAwait(false);
            return ImageTemporaryFileCleanupStatus.Succeeded;
        }
        catch (Exception exception) when (
            ImageFileExceptionClassifier.IsExpected(exception))
        {
            return ImageTemporaryFileCleanupStatus.Failed;
        }
    }

    private static async Task TryDisposeAsync(IImageTemporaryFile temporaryFile)
    {
        try
        {
            await temporaryFile.DisposeAsync().ConfigureAwait(false);
        }
        catch (Exception exception) when (
            ImageFileExceptionClassifier.IsExpected(exception))
        {
        }
    }

    private static void AddNotAttempted(
        List<ImageVariantDeleteResult> results,
        IEnumerable<string> fileNames)
    {
        foreach (string fileName in fileNames)
        {
            results.Add(
                new ImageVariantDeleteResult(
                    fileName,
                    ImageVariantDeleteStatus.NotAttempted));
        }
    }
}
