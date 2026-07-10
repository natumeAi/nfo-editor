using LiveNfoEditor.Core.Nfo;

namespace LiveNfoEditor.Core.Saving;

public sealed class NfoSavePlanItem
{
    public NfoSavePlanItem(NfoSaveItemKey itemKey, NfoSaveRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (itemKey.DocumentKind != request.DocumentKind)
        {
            throw new ArgumentException(
                "A save item key and request must use the same document kind.",
                nameof(request));
        }

        ItemKey = itemKey;
        Request = request;
    }

    public NfoSaveItemKey ItemKey { get; }

    public NfoSaveRequest Request { get; }
}
