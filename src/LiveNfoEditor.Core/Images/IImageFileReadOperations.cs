namespace LiveNfoEditor.Core.Images;

public interface IImageFileReadOperations
{
    Task<IReadOnlyList<string>> EnumerateFileNamesAsync(
        string concertRootPath,
        CancellationToken cancellationToken);

    Task<ImageSnapshotCaptureResult> CaptureSnapshotAsync(
        string imageFilePath,
        CancellationToken cancellationToken);
}
