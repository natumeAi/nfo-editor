namespace LiveNfoEditor.Core.Images;

public interface IImageAssetScanner
{
    Task<ImageScanResult> ScanAsync(
        string concertRootPath,
        CancellationToken cancellationToken);
}
