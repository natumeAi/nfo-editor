namespace LiveNfoEditor.App.Dialogs;

public sealed class SaveRecoverySelection
{
    public SaveRecoverySelection(
        IEnumerable<Guid> itemIds,
        IEnumerable<Guid> forceOverwriteItemIds)
    {
        ArgumentNullException.ThrowIfNull(itemIds);
        ArgumentNullException.ThrowIfNull(forceOverwriteItemIds);

        ItemIds = Array.AsReadOnly(itemIds.ToArray());
        ForceOverwriteItemIds = Array.AsReadOnly(
            forceOverwriteItemIds.ToArray());
    }

    public IReadOnlyList<Guid> ItemIds { get; }

    public IReadOnlyList<Guid> ForceOverwriteItemIds { get; }
}
