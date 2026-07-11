using System.Collections.ObjectModel;

namespace LiveNfoEditor.Core.Images;

public sealed class ImageEditState
{
    public ImageEditState(
        ImageAssetPurpose purpose,
        IEnumerable<ImageManagedAsset> currentAssets,
        ImageEditIntent? intent = null)
    {
        if (!Enum.IsDefined(purpose))
        {
            throw new ArgumentOutOfRangeException(nameof(purpose));
        }

        ArgumentNullException.ThrowIfNull(currentAssets);
        ImageManagedAsset[] assetSnapshot = currentAssets.ToArray();
        if (assetSnapshot.Any(asset => asset.Purpose != purpose)
            || assetSnapshot.Select(static asset => asset.FileName)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Count() != assetSnapshot.Length)
        {
            throw new ArgumentException(
                "Current image assets must be unique and match the edit purpose.",
                nameof(currentAssets));
        }

        ImageEditIntent effectiveIntent = intent ?? ImageEditIntent.Keep;
        if (effectiveIntent.Kind == ImageEditIntentKind.Replace
            && effectiveIntent.Replacement?.Inspection.Purpose != purpose)
        {
            throw new ArgumentException(
                "A replacement source must match the edit purpose.",
                nameof(intent));
        }

        Purpose = purpose;
        CurrentAssets = Array.AsReadOnly(assetSnapshot);
        Intent = effectiveIntent;
    }

    public ImageAssetPurpose Purpose { get; }

    public ReadOnlyCollection<ImageManagedAsset> CurrentAssets { get; }

    public ImageEditIntent Intent { get; }

    public ImageEditState WithIntent(ImageEditIntent intent)
    {
        ArgumentNullException.ThrowIfNull(intent);
        return new ImageEditState(Purpose, CurrentAssets, intent);
    }
}
