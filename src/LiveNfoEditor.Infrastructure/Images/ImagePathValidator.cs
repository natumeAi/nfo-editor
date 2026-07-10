using LiveNfoEditor.Core.Images;

namespace LiveNfoEditor.Infrastructure.Images;

internal static class ImagePathValidator
{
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
                    StringComparison.OrdinalIgnoreCase))
            {
                normalizedSourcePath = string.Empty;
                return ImageInspectionStatus.PathNotAllowed;
            }

            string sourceFileName = Path.GetFileName(normalizedSourcePath);
            bool sourceIsAllowed = request.SourceKind switch
            {
                ImageSourceKind.ManagedAsset =>
                    IsManagedFileName(sourceFileName, request.Purpose),
                ImageSourceKind.ApplicationTemporaryCopy =>
                    ImageManagedPathRules.IsApplicationTemporaryFileName(
                        sourceFileName),
                _ => false,
            };
            if (sourceIsAllowed)
            {
                return null;
            }

            normalizedSourcePath = string.Empty;
            return ImageInspectionStatus.PathNotAllowed;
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
        return ImageManagedPathRules.IsManagedFileName(fileName, purpose);
    }

    private static bool HasMediaExtension(string filePath)
    {
        return ImageManagedPathRules.HasMediaExtension(filePath);
    }

    private static string NormalizeDirectoryPath(string path)
    {
        return Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
    }
}
