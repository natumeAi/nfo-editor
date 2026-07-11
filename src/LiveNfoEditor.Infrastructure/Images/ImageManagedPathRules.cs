using LiveNfoEditor.Core.Images;

namespace LiveNfoEditor.Infrastructure.Images;

internal static class ImageManagedPathRules
{
    private static readonly string[] ManagedExtensions =
        [".jpg", ".jpeg", ".png"];

    public static bool IsSupportedImageFileName(string fileName)
    {
        return ManagedExtensions.Contains(
            Path.GetExtension(fileName),
            StringComparer.OrdinalIgnoreCase);
    }

    public static bool TryGetPurpose(
        string fileName,
        out ImageAssetPurpose purpose)
    {
        string baseName = Path.GetFileNameWithoutExtension(fileName);
        if (IsSupportedImageFileName(fileName)
            && string.Equals(
                baseName,
                "poster",
                StringComparison.OrdinalIgnoreCase))
        {
            purpose = ImageAssetPurpose.Poster;
            return true;
        }

        if (IsSupportedImageFileName(fileName)
            && string.Equals(
                baseName,
                "fanart",
                StringComparison.OrdinalIgnoreCase))
        {
            purpose = ImageAssetPurpose.Fanart;
            return true;
        }

        purpose = default;
        return false;
    }

    public static bool IsManagedFileName(
        string fileName,
        ImageAssetPurpose purpose)
    {
        return Enum.IsDefined(purpose)
            && TryGetPurpose(fileName, out ImageAssetPurpose actualPurpose)
            && actualPurpose == purpose;
    }

    public static bool IsCanonicalTargetFileName(string fileName)
    {
        if (!TryGetPurpose(fileName, out _))
        {
            return false;
        }

        string extension = Path.GetExtension(fileName);
        return string.Equals(extension, ".jpg", StringComparison.OrdinalIgnoreCase)
            || string.Equals(extension, ".png", StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsApplicationTemporaryFileName(string fileName)
    {
        string extension = Path.GetExtension(fileName);
        return fileName.StartsWith(
                SystemImageFileWriteOperations.TemporaryFilePrefix,
                StringComparison.Ordinal)
            && (string.Equals(
                    extension,
                    ".jpg",
                    StringComparison.OrdinalIgnoreCase)
                || string.Equals(
                    extension,
                    ".png",
                    StringComparison.OrdinalIgnoreCase));
    }

    public static bool TryNormalizeRoot(
        string concertRootPath,
        out string normalizedRoot)
    {
        normalizedRoot = string.Empty;
        try
        {
            if (string.IsNullOrWhiteSpace(concertRootPath)
                || HasMediaExtension(concertRootPath))
            {
                return false;
            }

            normalizedRoot = Path.TrimEndingDirectorySeparator(
                Path.GetFullPath(concertRootPath));
            return normalizedRoot.Length > 0;
        }
        catch (Exception exception) when (
            ImageFileExceptionClassifier.IsExpected(exception))
        {
            normalizedRoot = string.Empty;
            return false;
        }
    }

    public static bool TryCreateManagedPath(
        string normalizedRoot,
        string fileName,
        ImageAssetPurpose purpose,
        out string managedFilePath)
    {
        managedFilePath = string.Empty;
        try
        {
            if (!IsManagedFileName(fileName, purpose)
                || fileName != Path.GetFileName(fileName))
            {
                return false;
            }

            managedFilePath = Path.GetFullPath(
                Path.Combine(normalizedRoot, fileName));
            string? directory = Path.GetDirectoryName(managedFilePath);
            return directory is not null
                && string.Equals(
                    Path.TrimEndingDirectorySeparator(
                        Path.GetFullPath(directory)),
                    normalizedRoot,
                    StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception exception) when (
            ImageFileExceptionClassifier.IsExpected(exception))
        {
            managedFilePath = string.Empty;
            return false;
        }
    }

    public static bool HasMediaExtension(string filePath)
    {
        string extension = Path.GetExtension(filePath);
        return string.Equals(extension, ".mkv", StringComparison.OrdinalIgnoreCase)
            || string.Equals(extension, ".strm", StringComparison.OrdinalIgnoreCase);
    }
}
