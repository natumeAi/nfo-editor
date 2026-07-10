using LiveNfoEditor.Core.Images;

namespace LiveNfoEditor.Infrastructure.Images;

internal static class ImageSavePathValidator
{
    public static bool TryNormalize(
        ImageSaveRequest request,
        out string normalizedRoot,
        out string targetFilePath,
        out string? sourceFilePath)
    {
        normalizedRoot = string.Empty;
        targetFilePath = string.Empty;
        sourceFilePath = null;

        try
        {
            if (!Enum.IsDefined(request.Purpose)
                || !Enum.IsDefined(request.Operation)
                || !Enum.IsDefined(request.ConflictResolution)
                || !ImageManagedPathRules.TryNormalizeRoot(
                    request.ConcertRootPath,
                    out normalizedRoot)
                || request.ExpectedAssets.Any(asset =>
                    asset.Purpose != request.Purpose
                    || !ImageManagedPathRules.IsManagedFileName(
                        asset.FileName,
                        request.Purpose)))
            {
                return false;
            }

            if (request.Operation == ImageSaveOperation.Delete)
            {
                return request.ReplacementSource is null;
            }

            ImageReplacementSource? replacement = request.ReplacementSource;
            if (replacement?.Inspection.IsSuccess != true
                || replacement.Inspection.Purpose != request.Purpose
                || string.IsNullOrWhiteSpace(
                    replacement.Inspection.CanonicalFileName)
                || !ImageManagedPathRules.IsManagedFileName(
                    replacement.Inspection.CanonicalFileName,
                    request.Purpose))
            {
                return false;
            }

            string extension = Path.GetExtension(
                replacement.Inspection.CanonicalFileName);
            if (!string.Equals(extension, ".jpg", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(
                    extension,
                    ".png",
                    StringComparison.OrdinalIgnoreCase)
                || !ImageManagedPathRules.TryCreateManagedPath(
                    normalizedRoot,
                    replacement.Inspection.CanonicalFileName,
                    request.Purpose,
                    out targetFilePath))
            {
                return false;
            }

            sourceFilePath = Path.GetFullPath(replacement.SourceFilePath);
            return !ImageManagedPathRules.HasMediaExtension(sourceFilePath);
        }
        catch (Exception exception) when (
            ImageFileExceptionClassifier.IsExpected(exception))
        {
            normalizedRoot = string.Empty;
            targetFilePath = string.Empty;
            sourceFilePath = null;
            return false;
        }
    }
}
