namespace LiveNfoEditor.Core.Models;

public sealed class ShowMetadata
{
    public ShowMetadata(string title)
    {
        ArgumentNullException.ThrowIfNull(title);
        Title = title;
    }

    public string Title { get; set; }

    public int? Year { get; set; }

    public string? Plot { get; set; }
}
