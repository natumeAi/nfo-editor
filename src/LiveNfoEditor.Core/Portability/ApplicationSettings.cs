namespace LiveNfoEditor.Core.Portability;

public sealed class ApplicationSettings
{
    private ApplicationSettings(
        string? recentConcertDirectory,
        WindowPlacement? windowPlacement)
    {
        SchemaVersion = CurrentSchemaVersion;
        RecentConcertDirectory = recentConcertDirectory;
        WindowPlacement = windowPlacement;
    }

    public const int CurrentSchemaVersion = 1;

    public int SchemaVersion { get; }

    public string? RecentConcertDirectory { get; }

    public WindowPlacement? WindowPlacement { get; }

    public static ApplicationSettings Default { get; } = new(null, null);

    public static ApplicationSettings Create(
        string? recentConcertDirectory,
        WindowPlacement? windowPlacement)
    {
        string? normalizedDirectory = NormalizeDirectory(recentConcertDirectory);
        if (windowPlacement is not null && !windowPlacement.Bounds.IsValid)
        {
            throw new ArgumentException(
                "Window bounds must contain finite coordinates and positive dimensions.",
                nameof(windowPlacement));
        }

        return new ApplicationSettings(normalizedDirectory, windowPlacement);
    }

    private static string? NormalizeDirectory(string? directory)
    {
        if (directory is null)
        {
            return null;
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        if (!Path.IsPathFullyQualified(directory))
        {
            throw new ArgumentException(
                "The recent concert directory must be an absolute path.",
                nameof(directory));
        }

        return Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory));
    }
}
