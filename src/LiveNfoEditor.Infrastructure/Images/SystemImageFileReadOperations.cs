using System.Collections.ObjectModel;
using System.Security.Cryptography;
using LiveNfoEditor.Core.Images;

namespace LiveNfoEditor.Infrastructure.Images;

public sealed class SystemImageFileReadOperations : IImageFileReadOperations
{
    public Task<IReadOnlyList<string>> EnumerateFileNamesAsync(
        string concertRootPath,
        CancellationToken cancellationToken)
    {
        if (!ImageManagedPathRules.TryNormalizeRoot(
            concertRootPath,
            out string normalizedRoot))
        {
            throw new ArgumentException(
                "The concert root path is invalid.",
                nameof(concertRootPath));
        }

        return Task.Run<IReadOnlyList<string>>(
            () => EnumerateFileNames(normalizedRoot, cancellationToken),
            CancellationToken.None);
    }

    public Task<ImageSnapshotCaptureResult> CaptureSnapshotAsync(
        string imageFilePath,
        CancellationToken cancellationToken)
    {
        ValidateManagedImagePath(imageFilePath);
        return Task.Run(
            () => CaptureSnapshotCoreAsync(
                imageFilePath,
                cancellationToken),
            CancellationToken.None);
    }

    private static ReadOnlyCollection<string> EnumerateFileNames(
        string normalizedRoot,
        CancellationToken cancellationToken)
    {
        List<string> fileNames = [];
        foreach (string filePath in Directory.EnumerateFiles(
            normalizedRoot,
            "*",
            SearchOption.TopDirectoryOnly))
        {
            cancellationToken.ThrowIfCancellationRequested();
            string? fileName = Path.GetFileName(filePath);
            if (!string.IsNullOrWhiteSpace(fileName))
            {
                fileNames.Add(fileName);
            }
        }

        return fileNames.AsReadOnly();
    }

    private static async Task<ImageSnapshotCaptureResult> CaptureSnapshotCoreAsync(
        string imageFilePath,
        CancellationToken cancellationToken)
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            var initialInfo = new FileInfo(imageFilePath);
            initialInfo.Refresh();
            if (!initialInfo.Exists)
            {
                return ImageSnapshotCaptureResult.Missing;
            }

            long initialLength = initialInfo.Length;
            DateTime initialLastWriteTimeUtc = initialInfo.LastWriteTimeUtc;
            byte[] hash;
            await using (var stream = new FileStream(
                imageFilePath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read,
                bufferSize: 81920,
                FileOptions.Asynchronous | FileOptions.SequentialScan))
            {
                hash = await SHA256.HashDataAsync(
                    stream,
                    cancellationToken).ConfigureAwait(false);
            }

            cancellationToken.ThrowIfCancellationRequested();
            var verifiedInfo = new FileInfo(imageFilePath);
            verifiedInfo.Refresh();
            if (!verifiedInfo.Exists)
            {
                return ImageSnapshotCaptureResult.Missing;
            }

            if (verifiedInfo.Length != initialLength
                || verifiedInfo.LastWriteTimeUtc != initialLastWriteTimeUtc)
            {
                return ImageSnapshotCaptureResult.CreateFailure(
                    ImageSnapshotCaptureStatus.ChangedDuringRead);
            }

            return ImageSnapshotCaptureResult.CreateSuccess(
                ImageFileSnapshot.CreateExisting(
                    initialLength,
                    initialLastWriteTimeUtc,
                    Convert.ToHexString(hash)));
        }
        catch (OperationCanceledException)
        {
            return ImageSnapshotCaptureResult.CreateFailure(
                ImageSnapshotCaptureStatus.Canceled);
        }
        catch (Exception exception) when (
            ImageFileExceptionClassifier.IsExpected(exception))
        {
            return ImageSnapshotCaptureResult.CreateFailure(
                ImageSnapshotCaptureStatus.AccessFailed);
        }
    }

    private static void ValidateManagedImagePath(string imageFilePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(imageFilePath);
        string fileName = Path.GetFileName(imageFilePath);
        if (!ImageManagedPathRules.TryGetPurpose(fileName, out _)
            || ImageManagedPathRules.HasMediaExtension(imageFilePath))
        {
            throw new ArgumentException(
                "Only a managed image path can be snapshotted.",
                nameof(imageFilePath));
        }
    }
}
