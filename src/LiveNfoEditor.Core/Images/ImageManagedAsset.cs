namespace LiveNfoEditor.Core.Images;

public sealed record ImageManagedAsset
{
    public ImageManagedAsset(
        string fileName,
        ImageAssetPurpose purpose,
        ImageFileSnapshot snapshot,
        ImageInspectionResult inspection)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(inspection);
        if (fileName != Path.GetFileName(fileName))
        {
            throw new ArgumentException(
                "A managed image asset stores only its file name.",
                nameof(fileName));
        }

        if (!Enum.IsDefined(purpose))
        {
            throw new ArgumentOutOfRangeException(nameof(purpose));
        }

        if (!snapshot.Exists)
        {
            throw new ArgumentException(
                "A managed image asset requires an existing snapshot.",
                nameof(snapshot));
        }

        if (inspection.IsSuccess && inspection.Purpose != purpose)
        {
            throw new ArgumentException(
                "The inspection purpose must match the managed image purpose.",
                nameof(inspection));
        }

        FileName = fileName;
        Purpose = purpose;
        Snapshot = snapshot;
        Inspection = inspection;
    }

    public string FileName { get; }

    public ImageAssetPurpose Purpose { get; }

    public ImageFileSnapshot Snapshot { get; }

    public ImageInspectionResult Inspection { get; }
}
