namespace LiveNfoEditor.Core.Portability;

public sealed class PortableDataPaths
{
    private PortableDataPaths(
        string applicationBaseDirectory,
        string dataDirectory,
        string settingsFilePath,
        string logsDirectory)
    {
        ApplicationBaseDirectory = applicationBaseDirectory;
        DataDirectory = dataDirectory;
        SettingsFilePath = settingsFilePath;
        LogsDirectory = logsDirectory;
    }

    public string ApplicationBaseDirectory { get; }

    public string DataDirectory { get; }

    public string SettingsFilePath { get; }

    public string LogsDirectory { get; }

    public static PortableDataPaths Create(string applicationBaseDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(applicationBaseDirectory);
        if (!Path.IsPathFullyQualified(applicationBaseDirectory))
        {
            throw new ArgumentException(
                "The application base directory must be an absolute path.",
                nameof(applicationBaseDirectory));
        }

        string normalizedBaseDirectory = Path.TrimEndingDirectorySeparator(
            Path.GetFullPath(applicationBaseDirectory));
        string dataDirectory = Path.GetFullPath(
            Path.Combine(normalizedBaseDirectory, "Data"));
        string settingsFilePath = Path.GetFullPath(
            Path.Combine(dataDirectory, "settings.json"));
        string logsDirectory = Path.GetFullPath(
            Path.Combine(dataDirectory, "Logs"));

        return new PortableDataPaths(
            normalizedBaseDirectory,
            dataDirectory,
            settingsFilePath,
            logsDirectory);
    }
}
