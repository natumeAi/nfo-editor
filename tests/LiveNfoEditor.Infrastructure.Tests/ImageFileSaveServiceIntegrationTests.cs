using LiveNfoEditor.Core.Images;
using LiveNfoEditor.Infrastructure.Images;

namespace LiveNfoEditor.Infrastructure.Tests;

[Trait(TestTraits.TestType, TestTraits.Integration)]
public sealed class ImageFileSaveServiceIntegrationTests
{
    [Fact]
    public async Task MissingTargetIsCopiedIntoPlaceWithoutChangingTheSource()
    {
        using var root = new TemporaryImageDirectory();
        using var sourceDirectory = new TemporaryImageDirectory();
        string sourcePath = sourceDirectory.GetPath("selected.bin");
        ArtificialImageFiles.Write(sourcePath, ImageActualFormat.Jpeg);
        byte[] sourceBytes = File.ReadAllBytes(sourcePath);
        var sourceInfo = new FileInfo(sourcePath);
        long sourceLength = sourceInfo.Length;
        DateTime sourceTime = sourceInfo.LastWriteTimeUtc;
        ImageSaveRequest request = await CreateReplaceRequestAsync(
            root.RootPath,
            ImageAssetPurpose.Poster,
            sourcePath,
            ImageActualFormat.Jpeg,
            []);

        ImageSaveResult result = await CreateService().SaveAsync(
            request,
            TestContext.Current.CancellationToken);

        Assert.Equal(ImageSaveStatus.Saved, result.Status);
        Assert.Equal(ImageTargetWriteOutcome.Moved, result.TargetWriteOutcome);
        Assert.Equal(sourceBytes, File.ReadAllBytes(root.GetPath("poster.jpg")));
        Assert.Equal(sourceBytes, File.ReadAllBytes(sourcePath));
        sourceInfo.Refresh();
        Assert.Equal(sourceLength, sourceInfo.Length);
        Assert.Equal(sourceTime, sourceInfo.LastWriteTimeUtc);
        AssertNoTemporaryOrBackupFiles(root.RootPath);
    }

    [Fact]
    public async Task ExistingTargetIsSafelyReplacedWithoutBackup()
    {
        using var root = new TemporaryImageDirectory();
        using var sourceDirectory = new TemporaryImageDirectory();
        string targetPath = root.GetPath("poster.jpg");
        string sourcePath = sourceDirectory.GetPath("selected.png-name");
        ArtificialImageFiles.Write(targetPath, ImageActualFormat.Jpeg, 8, 4);
        ArtificialImageFiles.Write(sourcePath, ImageActualFormat.Jpeg, 20, 10);
        ImageManagedAsset expected = await ScanSingleAsync(
            root,
            ImageAssetPurpose.Poster);
        byte[] expectedBytes = File.ReadAllBytes(sourcePath);
        ImageSaveRequest request = await CreateReplaceRequestAsync(
            root.RootPath,
            ImageAssetPurpose.Poster,
            sourcePath,
            ImageActualFormat.Jpeg,
            [expected]);

        ImageSaveResult result = await CreateService().SaveAsync(
            request,
            TestContext.Current.CancellationToken);

        Assert.Equal(ImageSaveStatus.Saved, result.Status);
        Assert.Equal(
            ImageTargetWriteOutcome.Replaced,
            result.TargetWriteOutcome);
        Assert.Equal(expectedBytes, File.ReadAllBytes(targetPath));
        AssertNoTemporaryOrBackupFiles(root.RootPath);
    }

    [Fact]
    public async Task SoleSourceThatIsAlreadyTheCanonicalTargetIsNoOperation()
    {
        using var root = new TemporaryImageDirectory();
        string targetPath = root.GetPath("poster.jpg");
        ArtificialImageFiles.Write(targetPath, ImageActualFormat.Jpeg);
        ImageManagedAsset expected = await ScanSingleAsync(
            root,
            ImageAssetPurpose.Poster);
        byte[] bytes = File.ReadAllBytes(targetPath);
        DateTime lastWriteTimeUtc = File.GetLastWriteTimeUtc(targetPath);
        ImageSaveRequest request = await CreateReplaceRequestAsync(
            root.RootPath,
            ImageAssetPurpose.Poster,
            targetPath,
            ImageActualFormat.Jpeg,
            [expected]);

        ImageSaveResult result = await CreateService().SaveAsync(
            request,
            TestContext.Current.CancellationToken);

        Assert.Equal(ImageSaveStatus.NoChanges, result.Status);
        Assert.Equal(bytes, File.ReadAllBytes(targetPath));
        Assert.Equal(lastWriteTimeUtc, File.GetLastWriteTimeUtc(targetPath));
        AssertNoTemporaryOrBackupFiles(root.RootPath);
    }

    [Fact]
    public async Task SourceTargetMatchUsesSafeTemporaryCopyWhenVariantCleanupIsNeeded()
    {
        using var root = new TemporaryImageDirectory();
        string targetPath = root.GetPath("poster.jpg");
        ArtificialImageFiles.Write(targetPath, ImageActualFormat.Jpeg);
        ArtificialImageFiles.Write(
            root.GetPath("poster.png"),
            ImageActualFormat.Png);
        ImageManagedAsset[] expected = await ScanPurposeAsync(
            root,
            ImageAssetPurpose.Poster);
        byte[] bytes = File.ReadAllBytes(targetPath);
        ImageSaveRequest request = await CreateReplaceRequestAsync(
            root.RootPath,
            ImageAssetPurpose.Poster,
            targetPath,
            ImageActualFormat.Jpeg,
            expected);

        ImageSaveResult result = await CreateService().SaveAsync(
            request,
            TestContext.Current.CancellationToken);

        Assert.Equal(ImageSaveStatus.Saved, result.Status);
        Assert.Equal(bytes, File.ReadAllBytes(targetPath));
        Assert.False(File.Exists(root.GetPath("poster.png")));
        Assert.Equal(
            ImageVariantDeleteStatus.Deleted,
            Assert.Single(result.VariantResults).Status);
        AssertNoTemporaryOrBackupFiles(root.RootPath);
    }

    [Fact]
    public async Task NewImageCommitsBeforeDeletingOnlySamePurposeManagedVariants()
    {
        using var root = new TemporaryImageDirectory();
        using var sourceDirectory = new TemporaryImageDirectory();
        ArtificialImageFiles.Write(
            root.GetPath("poster.jpeg"),
            ImageActualFormat.Jpeg);
        ArtificialImageFiles.Write(
            root.GetPath("poster.png"),
            ImageActualFormat.Png);
        ArtificialImageFiles.Write(
            root.GetPath("fanart.png"),
            ImageActualFormat.Png);
        ArtificialImageFiles.Write(
            root.GetPath("folder.jpg"),
            ImageActualFormat.Jpeg);
        ArtificialImageFiles.Write(
            root.GetPath("backdrop.jpg"),
            ImageActualFormat.Jpeg);
        string sourcePath = sourceDirectory.GetPath("selected");
        ArtificialImageFiles.Write(sourcePath, ImageActualFormat.Jpeg);
        ImageManagedAsset[] expected = await ScanPurposeAsync(
            root,
            ImageAssetPurpose.Poster);
        ImageSaveRequest request = await CreateReplaceRequestAsync(
            root.RootPath,
            ImageAssetPurpose.Poster,
            sourcePath,
            ImageActualFormat.Jpeg,
            expected);

        ImageSaveResult result = await CreateService().SaveAsync(
            request,
            TestContext.Current.CancellationToken);

        Assert.Equal(ImageSaveStatus.Saved, result.Status);
        Assert.True(File.Exists(root.GetPath("poster.jpg")));
        Assert.False(File.Exists(root.GetPath("poster.jpeg")));
        Assert.False(File.Exists(root.GetPath("poster.png")));
        Assert.True(File.Exists(root.GetPath("fanart.png")));
        Assert.True(File.Exists(root.GetPath("folder.jpg")));
        Assert.True(File.Exists(root.GetPath("backdrop.jpg")));
        Assert.Equal(2, result.VariantResults.Count);
    }

    [Fact]
    public async Task CleanupFailureIsPartialSuccessAndDoesNotRollbackNewImage()
    {
        using var root = new TemporaryImageDirectory();
        using var sourceDirectory = new TemporaryImageDirectory();
        string oldVariant = root.GetPath("poster.png");
        ArtificialImageFiles.Write(oldVariant, ImageActualFormat.Png);
        File.SetAttributes(oldVariant, FileAttributes.ReadOnly);
        string sourcePath = sourceDirectory.GetPath("selected");
        ArtificialImageFiles.Write(sourcePath, ImageActualFormat.Jpeg);
        ImageManagedAsset[] expected = await ScanPurposeAsync(
            root,
            ImageAssetPurpose.Poster);
        ImageSaveRequest request = await CreateReplaceRequestAsync(
            root.RootPath,
            ImageAssetPurpose.Poster,
            sourcePath,
            ImageActualFormat.Jpeg,
            expected);

        ImageSaveResult result = await CreateService().SaveAsync(
            request,
            TestContext.Current.CancellationToken);

        Assert.Equal(
            ImageSaveStatus.SavedWithCleanupFailures,
            result.Status);
        Assert.True(result.IsPartialSuccess);
        Assert.True(File.Exists(root.GetPath("poster.jpg")));
        Assert.True(File.Exists(oldVariant));
        Assert.Equal(
            ImageVariantDeleteStatus.Failed,
            Assert.Single(result.VariantResults).Status);
        AssertNoTemporaryOrBackupFiles(root.RootPath);
    }

    [Fact]
    public async Task ExplicitDeleteRemovesOnlyManagedPurposeVariants()
    {
        using var root = new TemporaryImageDirectory();
        ArtificialImageFiles.Write(
            root.GetPath("poster.jpg"),
            ImageActualFormat.Jpeg);
        ArtificialImageFiles.Write(
            root.GetPath("poster.png"),
            ImageActualFormat.Png);
        ArtificialImageFiles.Write(
            root.GetPath("fanart.jpg"),
            ImageActualFormat.Jpeg);
        ArtificialImageFiles.Write(
            root.GetPath("folder.jpg"),
            ImageActualFormat.Jpeg);
        ImageManagedAsset[] expected = await ScanPurposeAsync(
            root,
            ImageAssetPurpose.Poster);
        var request = new ImageSaveRequest(
            root.RootPath,
            ImageAssetPurpose.Poster,
            ImageSaveOperation.Delete,
            expected,
            replacementSource: null);

        ImageSaveResult result = await CreateService().SaveAsync(
            request,
            TestContext.Current.CancellationToken);

        Assert.Equal(ImageSaveStatus.Deleted, result.Status);
        Assert.False(File.Exists(root.GetPath("poster.jpg")));
        Assert.False(File.Exists(root.GetPath("poster.png")));
        Assert.True(File.Exists(root.GetPath("fanart.jpg")));
        Assert.True(File.Exists(root.GetPath("folder.jpg")));
        Assert.All(
            result.VariantResults,
            static item => Assert.Equal(
                ImageVariantDeleteStatus.Deleted,
                item.Status));
    }

    [Fact]
    public async Task DeleteFailurePreservesPerVariantPartialResult()
    {
        using var root = new TemporaryImageDirectory();
        string firstPath = root.GetPath("poster.jpg");
        string lockedPath = root.GetPath("poster.png");
        ArtificialImageFiles.Write(firstPath, ImageActualFormat.Jpeg);
        ArtificialImageFiles.Write(lockedPath, ImageActualFormat.Png);
        File.SetAttributes(lockedPath, FileAttributes.ReadOnly);
        ImageManagedAsset[] expected = await ScanPurposeAsync(
            root,
            ImageAssetPurpose.Poster);
        var request = new ImageSaveRequest(
            root.RootPath,
            ImageAssetPurpose.Poster,
            ImageSaveOperation.Delete,
            expected,
            replacementSource: null);

        ImageSaveResult result = await CreateService().SaveAsync(
            request,
            TestContext.Current.CancellationToken);

        Assert.Equal(ImageSaveStatus.DeletedWithFailures, result.Status);
        Assert.False(File.Exists(firstPath));
        Assert.True(File.Exists(lockedPath));
        Assert.Contains(
            result.VariantResults,
            static item => item.Status == ImageVariantDeleteStatus.Deleted);
        Assert.Contains(
            result.VariantResults,
            static item => item.Status == ImageVariantDeleteStatus.Failed);
    }

    [Fact]
    public async Task ExternalDeletionConflictsAndForceDeleteReportsNoChanges()
    {
        using var root = new TemporaryImageDirectory();
        string targetPath = root.GetPath("poster.jpg");
        ArtificialImageFiles.Write(targetPath, ImageActualFormat.Jpeg);
        ImageManagedAsset expected = await ScanSingleAsync(
            root,
            ImageAssetPurpose.Poster);
        File.Delete(targetPath);
        var normal = new ImageSaveRequest(
            root.RootPath,
            ImageAssetPurpose.Poster,
            ImageSaveOperation.Delete,
            [expected],
            replacementSource: null);
        var forced = new ImageSaveRequest(
            root.RootPath,
            ImageAssetPurpose.Poster,
            ImageSaveOperation.Delete,
            [expected],
            replacementSource: null,
            ImageSaveConflictResolution.ForceOverwrite);

        ImageSaveResult conflict = await CreateService().SaveAsync(
            normal,
            TestContext.Current.CancellationToken);
        ImageSaveResult noChanges = await CreateService().SaveAsync(
            forced,
            TestContext.Current.CancellationToken);

        Assert.Equal(ImageSaveStatus.Conflict, conflict.Status);
        Assert.Equal(
            ImageFileConflictStatus.TargetDeleted,
            conflict.ConflictStatus);
        Assert.Equal(ImageSaveStatus.NoChanges, noChanges.Status);
    }

    [Fact]
    public async Task ExternalCreationConflictsAndExplicitForceOverwriteSucceeds()
    {
        using var root = new TemporaryImageDirectory();
        using var sourceDirectory = new TemporaryImageDirectory();
        string sourcePath = sourceDirectory.GetPath("selected");
        ArtificialImageFiles.Write(sourcePath, ImageActualFormat.Png, 20, 10);
        ImageSaveRequest normal = await CreateReplaceRequestAsync(
            root.RootPath,
            ImageAssetPurpose.Poster,
            sourcePath,
            ImageActualFormat.Png,
            []);
        ImageSaveRequest forced = await CreateReplaceRequestAsync(
            root.RootPath,
            ImageAssetPurpose.Poster,
            sourcePath,
            ImageActualFormat.Png,
            [],
            ImageSaveConflictResolution.ForceOverwrite);
        ArtificialImageFiles.Write(
            root.GetPath("poster.png"),
            ImageActualFormat.Png,
            4,
            2);

        ImageSaveResult conflict = await CreateService().SaveAsync(
            normal,
            TestContext.Current.CancellationToken);
        ImageSaveResult saved = await CreateService().SaveAsync(
            forced,
            TestContext.Current.CancellationToken);

        Assert.Equal(ImageSaveStatus.Conflict, conflict.Status);
        Assert.Equal(
            ImageFileConflictStatus.TargetCreated,
            conflict.ConflictStatus);
        Assert.Equal(ImageSaveStatus.Saved, saved.Status);
        Assert.Equal(
            ImageTargetWriteOutcome.Replaced,
            saved.TargetWriteOutcome);
        Assert.Equal(
            File.ReadAllBytes(sourcePath),
            File.ReadAllBytes(root.GetPath("poster.png")));
    }

    [Fact]
    public async Task SameLengthSameTimestampExternalChangeBlocksReplacement()
    {
        using var root = new TemporaryImageDirectory();
        using var sourceDirectory = new TemporaryImageDirectory();
        string targetPath = root.GetPath("poster.png");
        ArtificialImageFiles.Write(targetPath, ImageActualFormat.Png);
        ImageManagedAsset expected = await ScanSingleAsync(
            root,
            ImageAssetPurpose.Poster);
        byte[] changed = File.ReadAllBytes(targetPath);
        changed[^1] ^= 0x01;
        File.WriteAllBytes(targetPath, changed);
        File.SetLastWriteTimeUtc(
            targetPath,
            expected.Snapshot.LastWriteTimeUtc!.Value.UtcDateTime);
        string sourcePath = sourceDirectory.GetPath("selected");
        ArtificialImageFiles.Write(sourcePath, ImageActualFormat.Png);
        ImageSaveRequest request = await CreateReplaceRequestAsync(
            root.RootPath,
            ImageAssetPurpose.Poster,
            sourcePath,
            ImageActualFormat.Png,
            [expected]);

        ImageSaveResult result = await CreateService().SaveAsync(
            request,
            TestContext.Current.CancellationToken);

        Assert.Equal(ImageSaveStatus.Conflict, result.Status);
        Assert.Equal(
            ImageFileConflictStatus.ContentChanged,
            result.ConflictStatus);
        AssertNoTemporaryOrBackupFiles(root.RootPath);
    }

    [Fact]
    public async Task LockedMediaBodiesAreNeverAccessedDuringImageSave()
    {
        using var root = new TemporaryImageDirectory();
        using var sourceDirectory = new TemporaryImageDirectory();
        string mkvPath = root.GetPath("concert.mkv");
        string strmPath = root.GetPath("remote.strm");
        File.WriteAllBytes(mkvPath, [1, 2, 3]);
        File.WriteAllBytes(strmPath, [4, 5, 6]);
        DateTime mkvTime = File.GetLastWriteTimeUtc(mkvPath);
        DateTime strmTime = File.GetLastWriteTimeUtc(strmPath);
        await using var mkvLock = new FileStream(
            mkvPath,
            FileMode.Open,
            FileAccess.ReadWrite,
            FileShare.None);
        await using var strmLock = new FileStream(
            strmPath,
            FileMode.Open,
            FileAccess.ReadWrite,
            FileShare.None);
        string sourcePath = sourceDirectory.GetPath("selected");
        ArtificialImageFiles.Write(sourcePath, ImageActualFormat.Jpeg);
        ImageSaveRequest request = await CreateReplaceRequestAsync(
            root.RootPath,
            ImageAssetPurpose.Fanart,
            sourcePath,
            ImageActualFormat.Jpeg,
            []);

        ImageSaveResult result = await CreateService().SaveAsync(
            request,
            TestContext.Current.CancellationToken);

        Assert.Equal(ImageSaveStatus.Saved, result.Status);
        Assert.Equal(3, mkvLock.Length);
        Assert.Equal(3, strmLock.Length);
        Assert.Equal(mkvTime, File.GetLastWriteTimeUtc(mkvPath));
        Assert.Equal(strmTime, File.GetLastWriteTimeUtc(strmPath));
    }

    [Fact]
    public async Task SourceLockDuringSaveIsStructuredAndLeavesNoTemporaryFile()
    {
        using var root = new TemporaryImageDirectory();
        using var sourceDirectory = new TemporaryImageDirectory();
        string sourcePath = sourceDirectory.GetPath("selected");
        ArtificialImageFiles.Write(sourcePath, ImageActualFormat.Jpeg);
        ImageSaveRequest request = await CreateReplaceRequestAsync(
            root.RootPath,
            ImageAssetPurpose.Poster,
            sourcePath,
            ImageActualFormat.Jpeg,
            []);
        await using (var sourceLock = new FileStream(
            sourcePath,
            FileMode.Open,
            FileAccess.ReadWrite,
            FileShare.None))
        {
            ImageSaveResult result = await CreateService().SaveAsync(
                request,
                TestContext.Current.CancellationToken);

            Assert.Equal(ImageSaveStatus.AccessFailed, result.Status);
            Assert.Equal(0, sourceLock.Position);
        }

        File.Delete(sourcePath);
        Assert.False(File.Exists(sourcePath));
        AssertNoTemporaryOrBackupFiles(root.RootPath);
    }

    [Fact]
    public async Task TargetLockDuringConflictCheckIsStructuredAndReleasesAllHandles()
    {
        using var root = new TemporaryImageDirectory();
        using var sourceDirectory = new TemporaryImageDirectory();
        string targetPath = root.GetPath("poster.jpg");
        string sourcePath = sourceDirectory.GetPath("selected");
        ArtificialImageFiles.Write(targetPath, ImageActualFormat.Jpeg);
        ArtificialImageFiles.Write(sourcePath, ImageActualFormat.Jpeg);
        ImageManagedAsset expected = await ScanSingleAsync(
            root,
            ImageAssetPurpose.Poster);
        ImageSaveRequest request = await CreateReplaceRequestAsync(
            root.RootPath,
            ImageAssetPurpose.Poster,
            sourcePath,
            ImageActualFormat.Jpeg,
            [expected]);
        await using (var targetLock = new FileStream(
            targetPath,
            FileMode.Open,
            FileAccess.ReadWrite,
            FileShare.None))
        {
            ImageSaveResult result = await CreateService().SaveAsync(
                request,
                TestContext.Current.CancellationToken);

            Assert.Equal(ImageSaveStatus.AccessFailed, result.Status);
            Assert.Equal(0, targetLock.Position);
        }

        File.Delete(targetPath);
        File.Delete(sourcePath);
        Assert.False(File.Exists(targetPath));
        Assert.False(File.Exists(sourcePath));
        AssertNoTemporaryOrBackupFiles(root.RootPath);
    }

    [Fact]
    public async Task PreCanceledSaveLeavesNoHandlesOrTemporaryFiles()
    {
        using var root = new TemporaryImageDirectory();
        using var sourceDirectory = new TemporaryImageDirectory();
        string sourcePath = sourceDirectory.GetPath("selected");
        ArtificialImageFiles.Write(sourcePath, ImageActualFormat.Jpeg);
        ImageSaveRequest request = await CreateReplaceRequestAsync(
            root.RootPath,
            ImageAssetPurpose.Poster,
            sourcePath,
            ImageActualFormat.Jpeg,
            []);
        using var cancellationSource = new CancellationTokenSource();
        await cancellationSource.CancelAsync();

        ImageSaveResult result = await CreateService().SaveAsync(
            request,
            cancellationSource.Token);

        Assert.Equal(ImageSaveStatus.Canceled, result.Status);
        File.Delete(sourcePath);
        Assert.False(File.Exists(sourcePath));
        AssertNoTemporaryOrBackupFiles(root.RootPath);
    }

    private static ImageFileSaveService CreateService()
    {
        var readOperations = new SystemImageFileReadOperations();
        var imageAssetService = new ImageAssetService();
        return new ImageFileSaveService(
            new ImageSaveRequestValidator(imageAssetService),
            new ImageFileConflictDetector(readOperations),
            new SystemImageFileWriteOperations());
    }

    private static async Task<ImageSaveRequest> CreateReplaceRequestAsync(
        string rootPath,
        ImageAssetPurpose purpose,
        string sourcePath,
        ImageActualFormat expectedFormat,
        IEnumerable<ImageManagedAsset> expectedAssets,
        ImageSaveConflictResolution conflictResolution =
            ImageSaveConflictResolution.CheckForConflict)
    {
        ImageInspectionResult inspection = await new ImageAssetService().InspectAsync(
            new ImageReadRequest(
                rootPath,
                sourcePath,
                purpose,
                ImageSourceKind.ExplicitUserSelection),
            TestContext.Current.CancellationToken);
        Assert.True(inspection.IsSuccess);
        Assert.Equal(expectedFormat, inspection.ActualFormat);
        return new ImageSaveRequest(
            rootPath,
            purpose,
            ImageSaveOperation.Replace,
            expectedAssets,
            new ImageReplacementSource(sourcePath, inspection),
            conflictResolution);
    }

    private static async Task<ImageManagedAsset> ScanSingleAsync(
        TemporaryImageDirectory directory,
        ImageAssetPurpose purpose)
    {
        return Assert.Single(await ScanPurposeAsync(directory, purpose));
    }

    private static async Task<ImageManagedAsset[]> ScanPurposeAsync(
        TemporaryImageDirectory directory,
        ImageAssetPurpose purpose)
    {
        ImageScanResult scan = await new ImageAssetScanner(
            new SystemImageFileReadOperations(),
            new ImageAssetService()).ScanAsync(
                directory.RootPath,
                TestContext.Current.CancellationToken);
        Assert.True(scan.IsSuccess);
        return (purpose == ImageAssetPurpose.Poster
                ? scan.Session!.Poster.CurrentAssets
                : scan.Session!.Fanart.CurrentAssets)
            .ToArray();
    }

    private static void AssertNoTemporaryOrBackupFiles(string rootPath)
    {
        string[] names = Directory.EnumerateFiles(rootPath)
            .Select(Path.GetFileName)
            .OfType<string>()
            .ToArray();
        Assert.DoesNotContain(
            names,
            static name => name.StartsWith(
                SystemImageFileWriteOperations.TemporaryFilePrefix,
                StringComparison.Ordinal));
        Assert.DoesNotContain(
            names,
            static name => string.Equals(
                Path.GetExtension(name),
                ".bak",
                StringComparison.OrdinalIgnoreCase));
    }
}
