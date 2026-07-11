using System.Collections.ObjectModel;
using LiveNfoEditor.Core.Nfo;

namespace LiveNfoEditor.Core.Saving;

public sealed class NfoSaveRetryRequest
{
    public NfoSaveRetryRequest(
        IEnumerable<NfoSaveItemKey> itemKeys,
        IReadOnlyDictionary<NfoSaveItemKey, NfoSaveConflictResolution>?
            conflictResolutionOverrides = null)
    {
        ArgumentNullException.ThrowIfNull(itemKeys);
        NfoSaveItemKey[] keySnapshot = itemKeys.ToArray();
        if (keySnapshot.Length == 0 || keySnapshot.Distinct().Count() != keySnapshot.Length)
        {
            throw new ArgumentException(
                "A retry requires one or more unique item keys.",
                nameof(itemKeys));
        }

        var overrideSnapshot = new Dictionary<NfoSaveItemKey, NfoSaveConflictResolution>(
            conflictResolutionOverrides ??
                new Dictionary<NfoSaveItemKey, NfoSaveConflictResolution>());
        if (overrideSnapshot.Keys.Any(key => !keySnapshot.Contains(key))
            || overrideSnapshot.Values.Any(static value => !Enum.IsDefined(value)))
        {
            throw new ArgumentException(
                "Retry overrides must refer to selected items and valid resolutions.",
                nameof(conflictResolutionOverrides));
        }

        ItemKeys = Array.AsReadOnly(keySnapshot);
        ConflictResolutionOverrides = new ReadOnlyDictionary<
            NfoSaveItemKey,
            NfoSaveConflictResolution>(overrideSnapshot);
    }

    public IReadOnlyList<NfoSaveItemKey> ItemKeys { get; }

    public IReadOnlyDictionary<NfoSaveItemKey, NfoSaveConflictResolution>
        ConflictResolutionOverrides
    { get; }
}
