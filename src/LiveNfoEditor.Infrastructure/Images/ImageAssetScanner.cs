using System.Security;
using LiveNfoEditor.Core.Images;

namespace LiveNfoEditor.Infrastructure.Images;

public sealed class ImageAssetScanner : IImageAssetScanner
{
    private readonly IImageFileReadOperations fileReadOperations;
    private readonly IImageAssetService imageAssetService;

    public ImageAssetScanner(
        IImageFileReadOperations fileReadOperations,
        IImageAssetService imageAssetService)
    {
        ArgumentNullException.ThrowIfNull(fileReadOperations);
        ArgumentNullException.ThrowIfNull(imageAssetService);
        this.fileReadOperations = fileReadOperations;
        this.imageAssetService = imageAssetService;
    }

    public async Task<ImageScanResult> ScanAsync(
        string concertRootPath,
        CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return ImageScanResult.CreateFailure(ImageScanStatus.Canceled);
        }

        if (!ImageManagedPathRules.TryNormalizeRoot(
            concertRootPath,
            out string normalizedRoot))
        {
            return ImageScanResult.CreateFailure(ImageScanStatus.PathNotAllowed);
        }

        try
        {
            IReadOnlyList<string> fileNames =
                await fileReadOperations.EnumerateFileNamesAsync(
                    normalizedRoot,
                    cancellationToken).ConfigureAwait(false);
            List<ImageManagedAsset> posters = [];
            List<ImageManagedAsset> fanarts = [];
            List<ImageUnmanagedAssetNotice> unmanagedNotices = [];

            foreach (string fileName in fileNames.Order(
                StringComparer.OrdinalIgnoreCase))
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!ImageManagedPathRules.TryGetPurpose(
                    fileName,
                    out ImageAssetPurpose purpose))
                {
                    if (ImageManagedPathRules.IsSupportedImageFileName(fileName))
                    {
                        unmanagedNotices.Add(
                            new ImageUnmanagedAssetNotice(fileName));
                    }

                    continue;
                }

                if (!ImageManagedPathRules.TryCreateManagedPath(
                    normalizedRoot,
                    fileName,
                    purpose,
                    out string managedFilePath))
                {
                    return ImageScanResult.CreateFailure(
                        ImageScanStatus.PathNotAllowed);
                }

                ImageSnapshotCaptureResult captured =
                    await fileReadOperations.CaptureSnapshotAsync(
                        managedFilePath,
                        cancellationToken).ConfigureAwait(false);
                if (captured.Status == ImageSnapshotCaptureStatus.Canceled)
                {
                    return ImageScanResult.CreateFailure(ImageScanStatus.Canceled);
                }

                if (captured.Status != ImageSnapshotCaptureStatus.Success
                    || captured.Snapshot is null)
                {
                    return ImageScanResult.CreateFailure(
                        ImageScanStatus.AccessFailed);
                }

                ImageInspectionResult inspection =
                    await imageAssetService.InspectAsync(
                        new ImageReadRequest(
                            normalizedRoot,
                            managedFilePath,
                            purpose,
                            ImageSourceKind.ManagedAsset),
                        cancellationToken).ConfigureAwait(false);
                if (inspection.Status == ImageInspectionStatus.Canceled)
                {
                    return ImageScanResult.CreateFailure(ImageScanStatus.Canceled);
                }

                var asset = new ImageManagedAsset(
                    fileName,
                    purpose,
                    captured.Snapshot,
                    inspection);
                (purpose == ImageAssetPurpose.Poster ? posters : fanarts)
                    .Add(asset);
            }

            return ImageScanResult.CreateSuccess(
                new ImageSessionState(
                    new ImageEditState(ImageAssetPurpose.Poster, posters),
                    new ImageEditState(ImageAssetPurpose.Fanart, fanarts),
                    unmanagedNotices));
        }
        catch (OperationCanceledException)
        {
            return ImageScanResult.CreateFailure(ImageScanStatus.Canceled);
        }
        catch (DirectoryNotFoundException)
        {
            return ImageScanResult.CreateFailure(
                ImageScanStatus.DirectoryNotFound);
        }
        catch (UnauthorizedAccessException)
        {
            return ImageScanResult.CreateFailure(ImageScanStatus.AccessDenied);
        }
        catch (SecurityException)
        {
            return ImageScanResult.CreateFailure(ImageScanStatus.AccessDenied);
        }
        catch (Exception exception) when (
            ImageFileExceptionClassifier.IsExpected(exception))
        {
            return ImageScanResult.CreateFailure(ImageScanStatus.AccessFailed);
        }
    }
}
