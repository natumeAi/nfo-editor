using LiveNfoEditor.Core.Models;

namespace LiveNfoEditor.Core.Numbering;

public sealed class EpisodeRenumberingPreview
{
    internal EpisodeRenumberingPreview(
        ConcertEditSession sourceSession,
        IEnumerable<EpisodeRenumberingPreviewItem> items)
    {
        SourceSession = sourceSession;
        Items = Array.AsReadOnly(items.ToArray());
    }

    internal ConcertEditSession SourceSession { get; }

    public IReadOnlyList<EpisodeRenumberingPreviewItem> Items { get; }

    public bool HasChanges => Items.Any(static item => item.WillChange);
}
