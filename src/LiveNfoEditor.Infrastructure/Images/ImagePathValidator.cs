using LiveNfoEditor.Core.Images;

namespace LiveNfoEditor.Infrastructure.Images;

internal static class ImagePathValidator
{
    private static readonly string[] ManagedExtensions = [".jpg", ".jpeg", ".png"];

    public static ImageInspectionStatus? TryNormalizeSourcePath(
        ImageReadRequest request,
        out string normalizedSourcePath)
    {
        normalizedSourcePath = string.Empty;

        if (!Enum.IsDefined(request.Purpose))
        {
            return ImageInspectionStatus.InvalidPurpose;
        }

        if (!Enum.IsDefined(request.SourceKind))
        {
            return ImageInspectionStatus.InvalidSourceKind;
        }

        if (string.IsNullOrWhiteSpace(request.ConcertRootPath)
            || string.IsNullOrWhiteSpace(request.SourceFilePath))
        {
            return ImageInspectionStatus.PathNotAllowed;
        }

        try
        {
            string normalizedRoot = NormalizeDirectoryPath(request.ConcertRootPath);
            normalizedSourcePath = Path.GetFullPath(request.SourceFilePath);

            if (HasMediaExtension(normalizedSourcePath)
                || !DerivedTargetsStayInsideRoot(normalizedRoot, request.Purpose))
            {
                normalizedSourcePath = string.Empty;
                return ImageInspectionStatus.PathNotAllowed;
            }

            if (request.SourceKind == ImageSourceKind.ExplicitUserSelection)
            {
                return null;
            }

            string? sourceDirectory = Path.GetDirectoryName(normalizedSourcePath);
            if (sourceDirectory is null
                || !string.Equals(
                    NormalizeDirectoryPath(sourceDirectory),
                    normalizedRoot,
                    StringComparison.OrdinalIgnoreCase)
                || !IsManagedFileName(
                    Path.GetFileName(normalizedSourcePath),
                    request.Purpose))
            {
                normalizedSourcePath = string.Empty;
                return ImageInspectionStatus.PathNotAllowed;
            }

            return null;
        }
        catch (Exception exception) when (ImageReadExceptionMapper.IsPathFailure(exception))
        {
            normalizedSourcePath = string.Empty;
            return ImageInspectionStatus.PathNotAllowed;
        }
    }

    private static bool DerivedTargetsStayInsideRoot(
        string normalizedRoot,
        ImageAssetPurpose purpose)
    {
        string baseName = purpose switch
        {
            ImageAssetPurpose.Poster => "poster",
            ImageAssetPurpose.Fanart => "fanart",
            _ => string.Empty,
        };

        if (baseName.Length == 0)
        {
            return false;
        }

        return IsDirectChild(normalizedRoot, baseName + ".jpg")
            && IsDirectChild(normalizedRoot, baseName + ".png");
    }

    private static bool IsDirectChild(string normalizedRoot, string fileName)
    {
        string targetPath = Path.GetFullPath(Path.Combine(normalizedRoot, fileName));
        string? targetDirectory = Path.GetDirectoryName(targetPath);
        return targetDirectory is not null
            && string.Equals(
                NormalizeDirectoryPath(targetDirectory),
                normalizedRoot,
                StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsManagedFileName(
        string fileName,
        ImageAssetPurpose purpose)
    {
        string expectedBaseName = purpose == ImageAssetPurpose.Poster
            ? "poster"
            : "fanart";
        return string.Equals(
                Path.GetFileNameWithoutExtension(fileName),
                expectedBaseName,
                StringComparison.OrdinalIgnoreCase)
            && ManagedExtensions.Contains(
                Path.GetExtension(fileName),
                StringComparer.OrdinalIgnoreCase);
    }

    private static bool HasMediaExtension(string filePath)
    {
        string extension = Path.GetExtension(filePath);
        return string.Equals(extension, ".mkv", StringComparison.OrdinalIgnoreCase)
            || string.Equals(extension, ".strm", StringComparison.OrdinalIgnoreCase);
    }

    private static string NormalizeDirectoryPath(string path)
    {
        return Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
    }
}
