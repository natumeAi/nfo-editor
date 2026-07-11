namespace LiveNfoEditor.Core.Images;

public sealed record ImageEditIntent
{
    private ImageEditIntent(
        ImageEditIntentKind kind,
        ImageReplacementSource? replacement)
    {
        Kind = kind;
        Replacement = replacement;
    }

    public static ImageEditIntent Keep { get; } = new(
        ImageEditIntentKind.Keep,
        replacement: null);

    public ImageEditIntentKind Kind { get; }

    public ImageReplacementSource? Replacement { get; }

    public static ImageEditIntent Replace(ImageReplacementSource replacement)
    {
        ArgumentNullException.ThrowIfNull(replacement);
        return new ImageEditIntent(ImageEditIntentKind.Replace, replacement);
    }

    public static ImageEditIntent Delete()
    {
        return new ImageEditIntent(
            ImageEditIntentKind.Delete,
            replacement: null);
    }
}
