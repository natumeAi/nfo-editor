using System.Collections.ObjectModel;

namespace LiveNfoEditor.Core.Images;

public sealed class ImageSaveRequest
{
    public ImageSaveRequest(
        string concertRootPath,
        ImageAssetPurpose purpose,
        ImageSaveOperation operation,
        IEnumerable<ImageManagedAsset> expectedAssets,
        ImageReplacementSource? replacementSource,
        ImageSaveConflictResolution conflictResolution =
            ImageSaveConflictResolution.CheckForConflict)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(concertRootPath);
        ArgumentNullException.ThrowIfNull(expectedAssets);
        if (!Enum.IsDefined(purpose))
        {
            throw new ArgumentOutOfRangeException(nameof(purpose));
        }

        if (!Enum.IsDefined(operation))
        {
            throw new ArgumentOutOfRangeException(nameof(operation));
        }

        if (!Enum.IsDefined(conflictResolution))
        {
            throw new ArgumentOutOfRangeException(nameof(conflictResolution));
        }

        ImageManagedAsset[] expectedSnapshot = expectedAssets.ToArray();
        if (expectedSnapshot.Any(asset => asset.Purpose != purpose)
            || expectedSnapshot.Select(static asset => asset.FileName)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Count() != expectedSnapshot.Length)
        {
            throw new ArgumentException(
                "Expected assets must be unique and match the save purpose.",
                nameof(expectedAssets));
        }

        bool replacementIsValid = operation == ImageSaveOperation.Replace
            && replacementSource?.Inspection.Purpose == purpose;
        bool deletionIsValid = operation == ImageSaveOperation.Delete
            && replacementSource is null;
        if (!replacementIsValid && !deletionIsValid)
        {
            throw new ArgumentException(
                "Replacement and explicit deletion inputs are mutually exclusive.",
                nameof(replacementSource));
        }

        ConcertRootPath = concertRootPath;
        Purpose = purpose;
        Operation = operation;
        ExpectedAssets = Array.AsReadOnly(expectedSnapshot);
        ReplacementSource = replacementSource;
        ConflictResolution = conflictResolution;
    }

    public string ConcertRootPath { get; }

    public ImageAssetPurpose Purpose { get; }

    public ImageSaveOperation Operation { get; }

    public ReadOnlyCollection<ImageManagedAsset> ExpectedAssets { get; }

    public ImageReplacementSource? ReplacementSource { get; }

    public ImageSaveConflictResolution ConflictResolution { get; }
}
