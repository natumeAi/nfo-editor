using LiveNfoEditor.Core.Numbering;

namespace LiveNfoEditor.App.Dialogs;

public sealed record RenumberPreviewRow(
    string FileName,
    string CurrentNumber,
    string ProposedNumber)
{
    public static RenumberPreviewRow FromItem(
        EpisodeRenumberingPreviewItem item,
        Func<int?, int?, string> formatNumber)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(formatNumber);

        return new RenumberPreviewRow(
            item.VideoFileName,
            formatNumber(item.CurrentSeasonNumber, item.CurrentEpisodeNumber),
            formatNumber(item.ProposedSeasonNumber, item.ProposedEpisodeNumber));
    }
}
