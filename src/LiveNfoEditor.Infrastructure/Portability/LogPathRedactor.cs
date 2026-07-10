using LiveNfoEditor.Core.Portability;

namespace LiveNfoEditor.Infrastructure.Portability;

public sealed class LogPathRedactor : ILogPathRedactor
{
    private readonly IAppEnvironmentPaths environmentPaths;

    public LogPathRedactor()
        : this(new SystemAppEnvironmentPaths())
    {
    }

    internal LogPathRedactor(IAppEnvironmentPaths environmentPaths)
    {
        ArgumentNullException.ThrowIfNull(environmentPaths);
        this.environmentPaths = environmentPaths;
    }

    public RedactedLogPath RedactDirectoryPath(
        string path,
        string? concertRootPath)
    {
        return Redact(path, concertRootPath, includeFileName: false);
    }

    public RedactedLogPath RedactFilePath(
        string path,
        string? concertRootPath)
    {
        return Redact(path, concertRootPath, includeFileName: true);
    }

    private RedactedLogPath Redact(
        string path,
        string? concertRootPath,
        bool includeFileName)
    {
        if (IsNonFileUri(path))
        {
            return RedactedLogPath.Create(RedactedLogPathScope.Other);
        }

        string? normalizedPath = TryNormalizeFullyQualifiedPath(path);
        string? normalizedConcertRoot =
            TryNormalizeFullyQualifiedPath(concertRootPath);
        string? normalizedUserProfile = TryNormalizeFullyQualifiedPath(
            environmentPaths.UserProfileDirectory);

        RedactedLogPathScope scope = GetScope(
            normalizedPath,
            normalizedConcertRoot,
            normalizedUserProfile,
            out string? matchedProtectedRoot);
        string? fileName = includeFileName
            ? TryGetSafeFileName(
                normalizedPath ?? path,
                normalizedPath,
                matchedProtectedRoot)
            : null;

        return RedactedLogPath.Create(scope, fileName);
    }

    private static bool IsNonFileUri(string? value)
    {
        return !string.IsNullOrWhiteSpace(value)
            && Uri.TryCreate(value, UriKind.Absolute, out Uri? uri)
            && !uri.IsFile;
    }

    private static RedactedLogPathScope GetScope(
        string? normalizedPath,
        string? normalizedConcertRoot,
        string? normalizedUserProfile,
        out string? matchedProtectedRoot)
    {
        matchedProtectedRoot = null;
        if (normalizedPath is null)
        {
            return RedactedLogPathScope.Other;
        }

        if (normalizedConcertRoot is not null
            && IsSameOrDescendant(normalizedPath, normalizedConcertRoot))
        {
            matchedProtectedRoot = normalizedConcertRoot;
            return RedactedLogPathScope.ConcertRoot;
        }

        if (normalizedUserProfile is not null
            && IsSameOrDescendant(normalizedPath, normalizedUserProfile))
        {
            matchedProtectedRoot = normalizedUserProfile;
            return RedactedLogPathScope.UserProfile;
        }

        if (IsUncPath(normalizedPath))
        {
            matchedProtectedRoot = Path.GetPathRoot(normalizedPath);
            return RedactedLogPathScope.Unc;
        }

        return RedactedLogPathScope.LocalAbsolute;
    }

    private static string? TryNormalizeFullyQualifiedPath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        try
        {
            return Path.IsPathFullyQualified(path)
                ? Path.GetFullPath(path)
                : null;
        }
        catch (Exception exception) when (exception is
            ArgumentException or
            NotSupportedException or
            PathTooLongException)
        {
            return null;
        }
    }

    private static bool IsSameOrDescendant(
        string normalizedPath,
        string normalizedRoot)
    {
        string comparablePath = Path.TrimEndingDirectorySeparator(
            normalizedPath);
        string comparableRoot = Path.TrimEndingDirectorySeparator(
            normalizedRoot);
        if (string.Equals(
            comparablePath,
            comparableRoot,
            StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        string rootPrefix = Path.EndsInDirectorySeparator(comparableRoot)
            ? comparableRoot
            : string.Concat(comparableRoot, Path.DirectorySeparatorChar);
        return comparablePath.StartsWith(
            rootPrefix,
            StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsUncPath(string normalizedPath)
    {
        if (normalizedPath.StartsWith(
            @"\\?\UNC\",
            StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return normalizedPath.StartsWith(@"\\", StringComparison.Ordinal)
            && !normalizedPath.StartsWith(
                @"\\?\",
                StringComparison.OrdinalIgnoreCase)
            && !normalizedPath.StartsWith(
                @"\\.\",
                StringComparison.OrdinalIgnoreCase);
    }

    private static string? TryGetSafeFileName(
        string path,
        string? normalizedPath,
        string? matchedProtectedRoot)
    {
        if (normalizedPath is not null)
        {
            string? pathRoot = Path.GetPathRoot(normalizedPath);
            if (IsSamePath(normalizedPath, pathRoot)
                || IsSamePath(normalizedPath, matchedProtectedRoot))
            {
                return null;
            }
        }

        try
        {
            string fileName = Path.GetFileName(path);
            if (string.IsNullOrWhiteSpace(fileName)
                || fileName is "." or ".."
                || fileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0
                || !string.Equals(
                    fileName,
                    Path.GetFileName(fileName),
                    StringComparison.Ordinal))
            {
                return null;
            }

            return fileName;
        }
        catch (Exception exception) when (exception is
            ArgumentException or
            NotSupportedException or
            PathTooLongException)
        {
            return null;
        }
    }

    private static bool IsSamePath(string path, string? otherPath)
    {
        return otherPath is not null
            && string.Equals(
                Path.TrimEndingDirectorySeparator(path),
                Path.TrimEndingDirectorySeparator(otherPath),
                StringComparison.OrdinalIgnoreCase);
    }
}
