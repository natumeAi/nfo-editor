using LiveNfoEditor.Core.Images;
using LiveNfoEditor.Core.Models;

namespace LiveNfoEditor.Core.Tests;

public sealed class ImageSessionAndSavePlanTests
{
    public enum InvalidImageSaveResultCase
    {
        SavedWithoutCommit,
        CanceledAfterMove,
        MoveFailedBeforeClose,
    }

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

    [Theory]
    [InlineData(ImageSaveOperation.Delete, true)]
    [InlineData(ImageSaveOperation.Replace, false)]
    public void ReplacementAndDeletionInputsAreMutuallyExclusive(
        ImageSaveOperation operation,
        bool includeReplacement)
    {
        ImageReplacementSource replacement = CreateReplacement(
            ImageAssetPurpose.Poster,
            ImageActualFormat.Jpeg,
            @"X:\picked.jpg");

        Assert.Throws<ArgumentException>(
            () => new ImageSaveRequest(
                @"X:\concert",
                ImageAssetPurpose.Poster,
                operation,
                [],
                includeReplacement ? replacement : null));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EditStateRejectsAssetsAndReplacementForAnotherPurpose(
        bool useMismatchedAsset)
    {
        ImageManagedAsset fanart = CreateAsset(
            "fanart.jpg",
            ImageAssetPurpose.Fanart);
        ImageReplacementSource fanartReplacement = CreateReplacement(
            ImageAssetPurpose.Fanart,
            ImageActualFormat.Jpeg,
            @"X:\fanart.jpg");

        Action create = useMismatchedAsset
            ? () => _ = new ImageEditState(ImageAssetPurpose.Poster, [fanart])
            : () => _ = new ImageEditState(
                ImageAssetPurpose.Poster,
                [],
                ImageEditIntent.Replace(fanartReplacement));

        Assert.Throws<ArgumentException>(create);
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

    [Theory]
    [InlineData(ImageAssetPurpose.Poster, ImageEditIntentKind.Keep)]
    [InlineData(ImageAssetPurpose.Fanart, ImageEditIntentKind.Delete)]
    public void SavePlanExcludesUnchangedStateWhenNothingExists(
        ImageAssetPurpose purpose,
        ImageEditIntentKind intentKind)
    {
        var testedState = new ImageEditState(
            purpose,
            [],
            intentKind == ImageEditIntentKind.Delete
                ? ImageEditIntent.Delete()
                : null);
        var session = new ImageSessionState(
            purpose == ImageAssetPurpose.Poster
                ? testedState
                : new ImageEditState(ImageAssetPurpose.Poster, []),
            purpose == ImageAssetPurpose.Fanart
                ? testedState
                : new ImageEditState(ImageAssetPurpose.Fanart, []));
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

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    public void SavePlanHandlesCanonicalSourceTargetAccordingToRemainingVariants(
        bool includeVariantToClean,
        int expectedItemCount)
    {
        ImageReplacementSource replacement = CreateReplacement(
            ImageAssetPurpose.Poster,
            ImageActualFormat.Jpeg,
            @"X:\concert\poster.jpg");
        var currentAssets = new List<ImageManagedAsset>
        {
            CreateAsset("POSTER.JPG", ImageAssetPurpose.Poster),
        };
        if (includeVariantToClean)
        {
            currentAssets.Add(CreateAsset("poster.png", ImageAssetPurpose.Poster));
        }

        var poster = new ImageEditState(
            ImageAssetPurpose.Poster,
            currentAssets,
            ImageEditIntent.Replace(replacement));
        var session = new ImageSessionState(
            poster,
            new ImageEditState(ImageAssetPurpose.Fanart, []));

        ImageSavePlan plan = new ImageSavePlanService().CreatePlan(
            @"X:\concert",
            session);

        Assert.Equal(expectedItemCount, plan.Items.Count);
        if (includeVariantToClean)
        {
            ImageSaveRequest item = Assert.Single(plan.Items);
            Assert.Equal(ImageSaveOperation.Replace, item.Operation);
            Assert.Equal(2, item.ExpectedAssets.Count);
        }
    }

    [Fact]
    public void SavePlanCarriesTheStageFourAInspectionWithoutRecomputingIt()
    {
        ImageReplacementSource replacement = CreateReplacement(
            ImageAssetPurpose.Poster,
            ImageActualFormat.Jpeg,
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
        Assert.Same(replacement.Inspection, item.ReplacementSource!.Inspection);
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

    [Theory]
    [InlineData(InvalidImageSaveResultCase.SavedWithoutCommit)]
    [InlineData(InvalidImageSaveResultCase.CanceledAfterMove)]
    [InlineData(InvalidImageSaveResultCase.MoveFailedBeforeClose)]
    public void SaveResultRejectsContradictoryCommitState(
        InvalidImageSaveResultCase testCase)
    {
        Action create = testCase switch
        {
            InvalidImageSaveResultCase.SavedWithoutCommit =>
                () => ImageSaveResult.Create(
                ImageSaveStatus.Saved,
                ImageAssetPurpose.Poster),
            InvalidImageSaveResultCase.CanceledAfterMove =>
                () => ImageSaveResult.Create(
                ImageSaveStatus.Canceled,
                ImageAssetPurpose.Poster,
                ImageTemporaryFileStage.Closed,
                ImageTargetWriteOutcome.Moved),
            InvalidImageSaveResultCase.MoveFailedBeforeClose =>
                () => ImageSaveResult.Create(
                ImageSaveStatus.MoveFailed,
                ImageAssetPurpose.Poster,
                ImageTemporaryFileStage.Created,
                ImageTargetWriteOutcome.Unknown),
            _ => throw new ArgumentOutOfRangeException(nameof(testCase)),
        };

        Assert.Throws<ArgumentException>(create);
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
