using System.Collections.ObjectModel;

namespace LiveNfoEditor.Core.Images;

public sealed class ImageFileConflictResult
{
    public ImageFileConflictResult(
        ImageFileConflictStatus status,
        IEnumerable<string>? currentManagedFileNames = null,
        string? affectedFileName = null)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status));
        }

        string[] nameSnapshot = [.. currentManagedFileNames ?? []];
        if (nameSnapshot.Any(static name =>
            string.IsNullOrWhiteSpace(name) || name != Path.GetFileName(name)))
        {
            throw new ArgumentException(
                "Conflict results can expose only managed file names.",
                nameof(currentManagedFileNames));
        }

        if (affectedFileName is not null
            && (string.IsNullOrWhiteSpace(affectedFileName)
                || affectedFileName != Path.GetFileName(affectedFileName)))
        {
            throw new ArgumentException(
                "A conflict can expose only an affected file name.",
                nameof(affectedFileName));
        }

        Status = status;
        CurrentManagedFileNames = Array.AsReadOnly(nameSnapshot);
        AffectedFileName = affectedFileName;
    }

    public ImageFileConflictStatus Status { get; }

    public ReadOnlyCollection<string> CurrentManagedFileNames { get; }

    public string? AffectedFileName { get; }

    public bool HasConflict => Status is
        ImageFileConflictStatus.TargetCreated or
        ImageFileConflictStatus.TargetDeleted or
        ImageFileConflictStatus.LengthChanged or
        ImageFileConflictStatus.LastWriteTimeChanged or
        ImageFileConflictStatus.ContentChanged;
}
