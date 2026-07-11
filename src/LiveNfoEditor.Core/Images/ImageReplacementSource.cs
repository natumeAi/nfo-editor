namespace LiveNfoEditor.Core.Images;

public sealed record ImageReplacementSource
{
    public ImageReplacementSource(
        string sourceFilePath,
        ImageInspectionResult inspection)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceFilePath);
        ArgumentNullException.ThrowIfNull(inspection);
        if (!inspection.IsSuccess
            || inspection.Purpose is null
            || inspection.ActualFormat is null
            || string.IsNullOrWhiteSpace(inspection.CanonicalFileName))
        {
            throw new ArgumentException(
                "A replacement source requires a successful stage 4A inspection.",
                nameof(inspection));
        }

        SourceFilePath = sourceFilePath;
        Inspection = inspection;
    }

    public string SourceFilePath { get; }

    public ImageInspectionResult Inspection { get; }
}
