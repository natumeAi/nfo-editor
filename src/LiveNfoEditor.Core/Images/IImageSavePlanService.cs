namespace LiveNfoEditor.Core.Images;

public interface IImageSavePlanService
{
    ImageSavePlan CreatePlan(
        string concertRootPath,
        ImageSessionState session,
        ImageSaveConflictResolution conflictResolution =
            ImageSaveConflictResolution.CheckForConflict);
}
