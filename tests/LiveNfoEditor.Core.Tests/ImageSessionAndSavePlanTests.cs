using LiveNfoEditor.Core.Images;
using LiveNfoEditor.Core.Models;

namespace LiveNfoEditor.Core.Tests;

public sealed class ImageSessionAndSavePlanTests
{
    private static readonly DateTimeOffset SnapshotTime =
        new(2026, 7, 10, 12, 0, 0, TimeSpan.FromHours(8));

    [Fact]
    public void FileSnapshotNormalizesUtcAndHash()
    {
        ImageFileSnapshot snapshot = ImageFileSnapshot.CreateExisting(
            length: 123,
            SnapshotTime,
            new string('a', 64));

        Assert.True(snapshot.Exists);
        Assert.Equal(123, snapshot.Length);
        Assert.Equal(SnapshotTime.ToUniversalTime(), snapshot.LastWriteTimeUtc);
        Assert.Equal(new string('A', 64), snapshot.Sha256Hash);
        Assert.False(ImageFileSnapshot.Missing.Exists);
    }

    [Theory]
    [InlineData("")]
    [InlineData("ABC")]
    public void FileSnapshotRejectsInvalidSha256(string hash)
    {
        Assert.Throws<ArgumentException>(
            () => ImageFileSnapshot.CreateExisting(1, SnapshotTime, hash));
    }

    [Fact]
    public void ReplacementSourceRequiresSuccessfulStageFourAInspection()
    {
        ImageInspectionResult failure = ImageInspectionResult.CreateFailure(
            ImageInspectionStatus.InvalidContent);

        Assert.Throws<ArgumentException>(
            () => new ImageReplacementSource(@"X:\picked.jpg", failure));
    }

    [Fact]
    public void ReplacementAndDeletionInputsAreMutuallyExclusive()
    {
        ImageReplacementSource replacement = CreateReplacement(
            ImageAssetPurpose.Poster,
            ImageActualFormat.Jpeg,
            @"X:\picked.jpg");

        Assert.Throws<ArgumentException>(
            () => new ImageSaveRequest(
                @"X:\concert",
                ImageAssetPurpose.Poster,
                ImageSaveOperation.Delete,
                [],
                replacement));
        Assert.Throws<ArgumentException>(
            () => new ImageSaveRequest(
                @"X:\concert",
                ImageAssetPurpose.Poster,
                ImageSaveOperation.Replace,
                [],
                replacementSource: null));
    }

    [Fact]
    public void EditStateRejectsAssetsAndReplacementForAnotherPurpose()
    {
        ImageManagedAsset fanart = CreateAsset(
            "fanart.jpg",
            ImageAssetPurpose.Fanart);
        ImageReplacementSource fanartReplacement = CreateReplacement(
            ImageAssetPurpose.Fanart,
            ImageActualFormat.Jpeg,
            @"X:\fanart.jpg");

        Assert.Throws<ArgumentException>(
            () => new ImageEditState(
                ImageAssetPurpose.Poster,
                [fanart]));
        Assert.Throws<ArgumentException>(
            () => new ImageEditState(
                ImageAssetPurpose.Poster,
                [],
                ImageEditIntent.Replace(fanartReplacement)));
    }

    [Fact]
    public void ConcertEditSessionCarriesImageSessionWithoutChangingOtherModels()
    {
        var imageSession = new ImageSessionState(
            new ImageEditState(
                ImageAssetPurpose.Poster,
                [CreateAsset("poster.jpg", ImageAssetPurpose.Poster)]),
            new ImageEditState(ImageAssetPurpose.Fanart, []),
            [new ImageUnmanagedAssetNotice("folder.jpg")]);
        var session = new ConcertEditSession(
            @"X:\concert",
            new ShowMetadata("演唱会"),
            [],
            images: imageSession);

        Assert.Same(imageSession, session.Images);
        Assert.Equal("poster.jpg", Assert.Single(session.Images.Poster.CurrentAssets).FileName);
        Assert.Equal("folder.jpg", Assert.Single(session.Images.UnmanagedNotices).FileName);
    }

    [Fact]
    public void ConcertEditSessionUsesAnEmptyImageSessionByDefault()
    {
        var session = new ConcertEditSession(
            @"X:\concert",
            new ShowMetadata("演唱会"),
            []);

        Assert.Empty(session.Images.Poster.CurrentAssets);
        Assert.Empty(session.Images.Fanart.CurrentAssets);
        Assert.Equal(ImageEditIntentKind.Keep, session.Images.Poster.Intent.Kind);
    }

    [Fact]
    public void SavePlanExcludesKeepAndDeleteWhenNothingExists()
    {
        var session = new ImageSessionState(
            new ImageEditState(ImageAssetPurpose.Poster, []),
            new ImageEditState(
                ImageAssetPurpose.Fanart,
                [],
                ImageEditIntent.Delete()));
        var service = new ImageSavePlanService();

        ImageSavePlan plan = service.CreatePlan(@"X:\concert", session);

        Assert.False(plan.HasChanges);
        Assert.Empty(plan.Items);
    }

    [Fact]
    public void SavePlanIncludesExplicitDeleteOnlyWhenManagedAssetsExist()
    {
        var poster = new ImageEditState(
            ImageAssetPurpose.Poster,
            [
                CreateAsset("POSTER.JPEG", ImageAssetPurpose.Poster),
                CreateAsset("poster.png", ImageAssetPurpose.Poster),
            ],
            ImageEditIntent.Delete());
        var session = new ImageSessionState(
            poster,
            new ImageEditState(ImageAssetPurpose.Fanart, []));

        ImageSaveRequest item = Assert.Single(
            new ImageSavePlanService()
                .CreatePlan(@"X:\concert", session)
                .Items);

        Assert.Equal(ImageSaveOperation.Delete, item.Operation);
        Assert.Null(item.ReplacementSource);
        Assert.Equal(2, item.ExpectedAssets.Count);
    }

    [Fact]
    public void SavePlanTreatsTheSoleCanonicalSourceTargetAsNoOperation()
    {
        ImageReplacementSource replacement = CreateReplacement(
            ImageAssetPurpose.Poster,
            ImageActualFormat.Jpeg,
            @"X:\concert\poster.jpg");
        var poster = new ImageEditState(
            ImageAssetPurpose.Poster,
            [CreateAsset("POSTER.JPG", ImageAssetPurpose.Poster)],
            ImageEditIntent.Replace(replacement));
        var session = new ImageSessionState(
            poster,
            new ImageEditState(ImageAssetPurpose.Fanart, []));

        ImageSavePlan plan = new ImageSavePlanService().CreatePlan(
            @"X:\concert",
            session);

        Assert.Empty(plan.Items);
    }

    [Fact]
    public void SavePlanKeepsSameTargetReplacementWhenVariantsNeedCleanup()
    {
        ImageReplacementSource replacement = CreateReplacement(
            ImageAssetPurpose.Poster,
            ImageActualFormat.Jpeg,
            @"X:\concert\poster.jpg");
        var poster = new ImageEditState(
            ImageAssetPurpose.Poster,
            [
                CreateAsset("poster.jpg", ImageAssetPurpose.Poster),
                CreateAsset("poster.png", ImageAssetPurpose.Poster),
            ],
            ImageEditIntent.Replace(replacement));
        var session = new ImageSessionState(
            poster,
            new ImageEditState(ImageAssetPurpose.Fanart, []));

        ImageSaveRequest item = Assert.Single(
            new ImageSavePlanService()
                .CreatePlan(@"X:\concert", session)
                .Items);

        Assert.Equal(ImageSaveOperation.Replace, item.Operation);
        Assert.Equal(2, item.ExpectedAssets.Count);
    }

    [Theory]
    [InlineData(ImageActualFormat.Jpeg, "poster.jpg")]
    [InlineData(ImageActualFormat.Png, "poster.png")]
    public void SavePlanReusesStageFourAActualFormatAndCanonicalName(
        ImageActualFormat actualFormat,
        string expectedTargetName)
    {
        ImageReplacementSource replacement = CreateReplacement(
            ImageAssetPurpose.Poster,
            actualFormat,
            @"X:\picked.wrong-extension");
        var poster = new ImageEditState(
            ImageAssetPurpose.Poster,
            [],
            ImageEditIntent.Replace(replacement));
        var session = new ImageSessionState(
            poster,
            new ImageEditState(ImageAssetPurpose.Fanart, []));

        ImageSaveRequest item = Assert.Single(
            new ImageSavePlanService()
                .CreatePlan(@"X:\concert", session)
                .Items);

        Assert.Same(replacement, item.ReplacementSource);
        Assert.Equal(
            expectedTargetName,
            item.ReplacementSource!.Inspection.CanonicalFileName);
    }

    [Fact]
    public void SavePlanOrdersPosterBeforeFanartAndCarriesForceChoice()
    {
        var session = new ImageSessionState(
            new ImageEditState(
                ImageAssetPurpose.Poster,
                [CreateAsset("poster.jpg", ImageAssetPurpose.Poster)],
                ImageEditIntent.Delete()),
            new ImageEditState(
                ImageAssetPurpose.Fanart,
                [CreateAsset("fanart.png", ImageAssetPurpose.Fanart)],
                ImageEditIntent.Delete()));

        ImageSavePlan plan = new ImageSavePlanService().CreatePlan(
            @"X:\concert",
            session,
            ImageSaveConflictResolution.ForceOverwrite);

        Assert.Equal(
            [ImageAssetPurpose.Poster, ImageAssetPurpose.Fanart],
            plan.Items.Select(static item => item.Purpose));
        Assert.All(
            plan.Items,
            static item => Assert.Equal(
                ImageSaveConflictResolution.ForceOverwrite,
                item.ConflictResolution));
    }

    [Fact]
    public void ConflictResultAndSaveResultExposeOnlyStructuredFileNames()
    {
        var conflict = new ImageFileConflictResult(
            ImageFileConflictStatus.ContentChanged,
            ["poster.jpg"],
            "poster.jpg");
        ImageSaveResult result = ImageSaveResult.Create(
            ImageSaveStatus.Conflict,
            ImageAssetPurpose.Poster,
            conflictStatus: conflict.Status);

        Assert.Equal("poster.jpg", conflict.AffectedFileName);
        Assert.Equal(
            [
                ImageSaveRecoveryAction.Reload,
                ImageSaveRecoveryAction.CancelSave,
                ImageSaveRecoveryAction.ForceOverwrite,
            ],
            result.RecoveryActions);
        Assert.DoesNotContain(
            result.GetType().GetProperties(),
            property => property.PropertyType == typeof(Exception)
                || property.PropertyType == typeof(byte[])
                || property.Name.Contains("Path", StringComparison.Ordinal));
    }

    [Fact]
    public void SaveResultRejectsContradictoryCommitState()
    {
        Assert.Throws<ArgumentException>(
            () => ImageSaveResult.Create(
                ImageSaveStatus.Saved,
                ImageAssetPurpose.Poster));
        Assert.Throws<ArgumentException>(
            () => ImageSaveResult.Create(
                ImageSaveStatus.Canceled,
                ImageAssetPurpose.Poster,
                ImageTemporaryFileStage.Closed,
                ImageTargetWriteOutcome.Moved));
        Assert.Throws<ArgumentException>(
            () => ImageSaveResult.Create(
                ImageSaveStatus.MoveFailed,
                ImageAssetPurpose.Poster,
                ImageTemporaryFileStage.Created,
                ImageTargetWriteOutcome.Unknown));
    }

    private static ImageManagedAsset CreateAsset(
        string fileName,
        ImageAssetPurpose purpose)
    {
        ImageActualFormat format = string.Equals(
            Path.GetExtension(fileName),
            ".png",
            StringComparison.OrdinalIgnoreCase)
            ? ImageActualFormat.Png
            : ImageActualFormat.Jpeg;
        return new ImageManagedAsset(
            fileName,
            purpose,
            ImageFileSnapshot.CreateExisting(
                100,
                SnapshotTime,
                new string('A', 64)),
            ImageInspectionResult.CreateSuccess(
                purpose,
                format,
                100,
                50));
    }

    private static ImageReplacementSource CreateReplacement(
        ImageAssetPurpose purpose,
        ImageActualFormat format,
        string sourceFilePath)
    {
        return new ImageReplacementSource(
            sourceFilePath,
            ImageInspectionResult.CreateSuccess(
                purpose,
                format,
                100,
                50));
    }
}
