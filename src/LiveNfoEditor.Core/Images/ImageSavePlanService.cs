namespace LiveNfoEditor.Core.Images;

public sealed class ImageSavePlanService : IImageSavePlanService
{
    public ImageSavePlan CreatePlan(
        string concertRootPath,
        ImageSessionState session,
        ImageSaveConflictResolution conflictResolution =
            ImageSaveConflictResolution.CheckForConflict)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(concertRootPath);
        ArgumentNullException.ThrowIfNull(session);
        if (!Enum.IsDefined(conflictResolution))
        {
            throw new ArgumentOutOfRangeException(nameof(conflictResolution));
        }

        List<ImageSaveRequest> items = [];
        AddIfChanged(
            items,
            concertRootPath,
            session.Poster,
            conflictResolution);
        AddIfChanged(
            items,
            concertRootPath,
            session.Fanart,
            conflictResolution);
        return new ImageSavePlan(items);
    }

    private static void AddIfChanged(
        List<ImageSaveRequest> items,
        string concertRootPath,
        ImageEditState state,
        ImageSaveConflictResolution conflictResolution)
    {
        if (state.Intent.Kind == ImageEditIntentKind.Keep)
        {
            return;
        }

        if (state.Intent.Kind == ImageEditIntentKind.Delete)
        {
            if (state.CurrentAssets.Count > 0)
            {
                items.Add(
                    new ImageSaveRequest(
                        concertRootPath,
                        state.Purpose,
                        ImageSaveOperation.Delete,
                        state.CurrentAssets,
                        replacementSource: null,
                        conflictResolution));
            }

            return;
        }

        ImageReplacementSource replacement = state.Intent.Replacement
            ?? throw new InvalidOperationException(
                "A replacement intent requires a validated source.");
        if (IsNoOperation(concertRootPath, state, replacement))
        {
            return;
        }

        items.Add(
            new ImageSaveRequest(
                concertRootPath,
                state.Purpose,
                ImageSaveOperation.Replace,
                state.CurrentAssets,
                replacement,
                conflictResolution));
    }

    private static bool IsNoOperation(
        string concertRootPath,
        ImageEditState state,
        ImageReplacementSource replacement)
    {
        if (state.CurrentAssets.Count != 1)
        {
            return false;
        }

        ImageManagedAsset current = state.CurrentAssets[0];
        string canonicalFileName = replacement.Inspection.CanonicalFileName!;
        if (!string.Equals(
            current.FileName,
            canonicalFileName,
            StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        try
        {
            string currentPath = Path.GetFullPath(
                Path.Combine(concertRootPath, current.FileName));
            string sourcePath = Path.GetFullPath(replacement.SourceFilePath);
            return string.Equals(
                currentPath,
                sourcePath,
                StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception exception) when (
            exception is ArgumentException or
                NotSupportedException or
                IOException)
        {
            return false;
        }
    }
}
