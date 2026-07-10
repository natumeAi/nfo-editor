namespace LiveNfoEditor.Core.Images;

public enum ImageFileConflictStatus
{
    Unchanged,
    TargetCreated,
    TargetDeleted,
    LengthChanged,
    LastWriteTimeChanged,
    ContentChanged,
    AccessFailed,
    Canceled,
}
