namespace LiveNfoEditor.Core.Portability;

public sealed class RedactedLogPath
{
    private const int MaximumFileNameLength = 255;

    private RedactedLogPath(
        RedactedLogPathScope scope,
        string? fileName)
    {
        Scope = scope;
        FileName = fileName;
    }

    public RedactedLogPathScope Scope { get; }

    public string? FileName { get; }

    public static RedactedLogPath Create(
        RedactedLogPathScope scope,
        string? fileName = null)
    {
        if (!Enum.IsDefined(scope) || scope == RedactedLogPathScope.None)
        {
            throw new ArgumentOutOfRangeException(nameof(scope));
        }

        if (fileName is not null
            && (string.IsNullOrWhiteSpace(fileName)
                || fileName.Length > MaximumFileNameLength
                || fileName is "." or ".."
                || !string.Equals(
                    fileName,
                    Path.GetFileName(fileName),
                    StringComparison.Ordinal)
                || fileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0))
        {
            throw new ArgumentException(
                "A redacted path can expose only a valid file name.",
                nameof(fileName));
        }

        return new RedactedLogPath(scope, fileName);
    }
}
