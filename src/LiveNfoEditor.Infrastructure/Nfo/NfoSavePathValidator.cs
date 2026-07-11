namespace LiveNfoEditor.Infrastructure.Nfo;

internal static class NfoSavePathValidator
{
    public static bool TryNormalize(
        string concertRootPath,
        string targetFilePath,
        out string normalizedTargetPath,
        out string normalizedTargetDirectory)
    {
        normalizedTargetPath = string.Empty;
        normalizedTargetDirectory = string.Empty;

        try
        {
            string normalizedRoot = Path.TrimEndingDirectorySeparator(
                Path.GetFullPath(concertRootPath));
            normalizedTargetPath = Path.GetFullPath(targetFilePath);
            if (!string.Equals(
                Path.GetExtension(normalizedTargetPath),
                ".nfo",
                StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            string? targetDirectory = Path.GetDirectoryName(normalizedTargetPath);
            if (targetDirectory is null)
            {
                return false;
            }

            normalizedTargetDirectory = Path.TrimEndingDirectorySeparator(
                Path.GetFullPath(targetDirectory));
            return string.Equals(
                normalizedRoot,
                normalizedTargetDirectory,
                StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception exception) when (NfoFileExceptionClassifier.IsExpected(exception))
        {
            return false;
        }
    }
}
