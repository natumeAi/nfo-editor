namespace LiveNfoEditor.Core.Saving;

public sealed class ConcertSaveRetryRequest
{
    public ConcertSaveRetryRequest(
        IEnumerable<ConcertSaveItemKey> itemKeys,
        IEnumerable<ConcertSaveItemKey>? forceOverwriteItemKeys = null)
    {
        ArgumentNullException.ThrowIfNull(itemKeys);
        ConcertSaveItemKey[] itemSnapshot = itemKeys.ToArray();
        if (itemSnapshot.Length == 0
            || itemSnapshot.Distinct().Count() != itemSnapshot.Length)
        {
            throw new ArgumentException(
                "A retry requires one or more unique item keys.",
                nameof(itemKeys));
        }

        ConcertSaveItemKey[] forceSnapshot = [.. forceOverwriteItemKeys ?? []];
        if (forceSnapshot.Distinct().Count() != forceSnapshot.Length
            || forceSnapshot.Any(key => !itemSnapshot.Contains(key)))
        {
            throw new ArgumentException(
                "Force-overwrite items must be unique selected retry items.",
                nameof(forceOverwriteItemKeys));
        }

        ItemKeys = Array.AsReadOnly(itemSnapshot);
        ForceOverwriteItemKeys = Array.AsReadOnly(forceSnapshot);
    }

    public IReadOnlyList<ConcertSaveItemKey> ItemKeys { get; }

    public IReadOnlyList<ConcertSaveItemKey> ForceOverwriteItemKeys { get; }
}
