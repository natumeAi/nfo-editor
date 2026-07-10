using LiveNfoEditor.Core.Images;

namespace LiveNfoEditor.Infrastructure.Images;

public sealed class ImageFileConflictDetector : IImageFileConflictDetector
{
    private readonly IImageFileReadOperations fileReadOperations;

    public ImageFileConflictDetector(
        IImageFileReadOperations fileReadOperations)
    {
        ArgumentNullException.ThrowIfNull(fileReadOperations);
        this.fileReadOperations = fileReadOperations;
    }

    public async Task<ImageFileConflictResult> CheckAsync(
        string concertRootPath,
        ImageAssetPurpose purpose,
        IReadOnlyCollection<ImageManagedAsset> expectedAssets,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(expectedAssets);
        if (!Enum.IsDefined(purpose)
            || !ImageManagedPathRules.TryNormalizeRoot(
                concertRootPath,
                out string normalizedRoot)
            || expectedAssets.Any(asset => asset.Purpose != purpose))
        {
            throw new ArgumentException(
                "The image conflict request is invalid.",
                nameof(concertRootPath));
        }

        if (cancellationToken.IsCancellationRequested)
        {
            return new ImageFileConflictResult(
                ImageFileConflictStatus.Canceled);
        }

        try
        {
            IReadOnlyList<string> fileNames =
                await fileReadOperations.EnumerateFileNamesAsync(
                    normalizedRoot,
                    cancellationToken).ConfigureAwait(false);
            string[] currentNames = fileNames
                .Where(fileName =>
                    ImageManagedPathRules.IsManagedFileName(fileName, purpose))
                .Order(StringComparer.OrdinalIgnoreCase)
                .ToArray();

            ImageManagedAsset? deleted = expectedAssets.FirstOrDefault(
                expected => !currentNames.Contains(
                    expected.FileName,
                    StringComparer.OrdinalIgnoreCase));
            if (deleted is not null)
            {
                return new ImageFileConflictResult(
                    ImageFileConflictStatus.TargetDeleted,
                    currentNames,
                    deleted.FileName);
            }

            string? created = currentNames.FirstOrDefault(
                current => !expectedAssets.Any(expected =>
                    string.Equals(
                        expected.FileName,
                        current,
                        StringComparison.OrdinalIgnoreCase)));
            if (created is not null)
            {
                return new ImageFileConflictResult(
                    ImageFileConflictStatus.TargetCreated,
                    currentNames,
                    created);
            }

            foreach (ImageManagedAsset expected in expectedAssets)
            {
                if (!ImageManagedPathRules.TryCreateManagedPath(
                    normalizedRoot,
                    expected.FileName,
                    purpose,
                    out string managedFilePath))
                {
                    return new ImageFileConflictResult(
                        ImageFileConflictStatus.AccessFailed);
                }

                ImageSnapshotCaptureResult captured =
                    await fileReadOperations.CaptureSnapshotAsync(
                        managedFilePath,
                        cancellationToken).ConfigureAwait(false);
                if (captured.Status == ImageSnapshotCaptureStatus.Canceled)
                {
                    return new ImageFileConflictResult(
                        ImageFileConflictStatus.Canceled);
                }

                if (captured.Status == ImageSnapshotCaptureStatus.Missing)
                {
                    return new ImageFileConflictResult(
                        ImageFileConflictStatus.TargetDeleted,
                        currentNames,
                        expected.FileName);
                }

                if (captured.Status != ImageSnapshotCaptureStatus.Success
                    || captured.Snapshot is null)
                {
                    return new ImageFileConflictResult(
                        captured.Status ==
                            ImageSnapshotCaptureStatus.ChangedDuringRead
                            ? ImageFileConflictStatus.ContentChanged
                            : ImageFileConflictStatus.AccessFailed,
                        currentNames,
                        expected.FileName);
                }

                ImageFileConflictStatus changedStatus = GetChangedStatus(
                    expected.Snapshot,
                    captured.Snapshot);
                if (changedStatus != ImageFileConflictStatus.Unchanged)
                {
                    return new ImageFileConflictResult(
                        changedStatus,
                        currentNames,
                        expected.FileName);
                }
            }

            return new ImageFileConflictResult(
                ImageFileConflictStatus.Unchanged,
                currentNames);
        }
        catch (OperationCanceledException)
        {
            return new ImageFileConflictResult(
                ImageFileConflictStatus.Canceled);
        }
        catch (Exception exception) when (
            ImageFileExceptionClassifier.IsExpected(exception))
        {
            return new ImageFileConflictResult(
                ImageFileConflictStatus.AccessFailed);
        }
    }

    private static ImageFileConflictStatus GetChangedStatus(
        ImageFileSnapshot expected,
        ImageFileSnapshot actual)
    {
        if (expected.Length != actual.Length)
        {
            return ImageFileConflictStatus.LengthChanged;
        }

        if (expected.LastWriteTimeUtc != actual.LastWriteTimeUtc)
        {
            return ImageFileConflictStatus.LastWriteTimeChanged;
        }

        return string.Equals(
            expected.Sha256Hash,
            actual.Sha256Hash,
            StringComparison.Ordinal)
            ? ImageFileConflictStatus.Unchanged
            : ImageFileConflictStatus.ContentChanged;
    }
}
