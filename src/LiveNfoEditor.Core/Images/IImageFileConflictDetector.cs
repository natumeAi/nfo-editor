namespace LiveNfoEditor.Core.Images;

public interface IImageFileConflictDetector
{
    Task<ImageFileConflictResult> CheckAsync(
        string concertRootPath,
        ImageAssetPurpose purpose,
        IReadOnlyCollection<ImageManagedAsset> expectedAssets,
        CancellationToken cancellationToken);
}
