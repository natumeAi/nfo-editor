using System.Collections.ObjectModel;

namespace LiveNfoEditor.Core.Images;

public sealed class ImageSavePlan
{
    public ImageSavePlan(IEnumerable<ImageSaveRequest> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        ImageSaveRequest[] itemSnapshot = items.ToArray();
        if (itemSnapshot.Select(static item => item.Purpose)
            .Distinct()
            .Count() != itemSnapshot.Length)
        {
            throw new ArgumentException(
                "An image save plan can contain at most one item per purpose.",
                nameof(items));
        }

        Items = Array.AsReadOnly(itemSnapshot);
    }

    public ReadOnlyCollection<ImageSaveRequest> Items { get; }

    public bool HasChanges => Items.Count > 0;
}
