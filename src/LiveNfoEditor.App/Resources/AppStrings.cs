using System.Globalization;
using System.Resources;

namespace LiveNfoEditor.App.Resources;

internal static class AppStrings
{
    private static readonly ResourceManager ResourceManager =
        new("LiveNfoEditor.App.Resources.Strings", typeof(AppStrings).Assembly);

    public static string WindowTitle => GetRequiredString(nameof(WindowTitle));

    public static string ReadyMessage => GetRequiredString(nameof(ReadyMessage));

    private static string GetRequiredString(string name)
    {
        return ResourceManager.GetString(name, CultureInfo.CurrentUICulture)
            ?? throw new MissingManifestResourceException($"Missing application resource: {name}");
    }
}
