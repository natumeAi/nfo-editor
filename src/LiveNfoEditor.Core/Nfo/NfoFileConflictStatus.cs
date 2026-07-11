namespace LiveNfoEditor.Core.Nfo;

public enum NfoFileConflictStatus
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
