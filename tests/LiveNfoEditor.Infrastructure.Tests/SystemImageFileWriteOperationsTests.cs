using LiveNfoEditor.Core.Images;
using LiveNfoEditor.Infrastructure.Images;

namespace LiveNfoEditor.Infrastructure.Tests;

public sealed class SystemImageFileWriteOperationsTests
{
    [Fact]
    public async Task TemporaryImageUsesCreateNewAndWhitelistedExtension()
    {
        using var directory = new TemporaryImageDirectory();
        string temporaryPath = directory.GetPath(
            SystemImageFileWriteOperations.TemporaryFilePrefix
            + Guid.NewGuid().ToString("N")
            + ".jpg");
        var operations = new SystemImageFileWriteOperations();
        await using IImageTemporaryFile temporary =
            await operations.CreateTemporaryFileAsync(
                temporaryPath,
                TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<IOException>(
            () => operations.CreateTemporaryFileAsync(
                temporaryPath,
                TestContext.Current.CancellationToken));
        Assert.True(File.Exists(temporaryPath));
    }

    [Theory]
    [InlineData(".live-nfo-editor-image-test.tmp")]
    [InlineData(".live-nfo-editor-test.jpg")]
    [InlineData(".live-nfo-editor-image-test.nfo")]
    [InlineData("poster.jpg")]
    public async Task TemporaryBoundaryRejectsWrongPrefixOrExtension(
        string fileName)
    {
        using var directory = new TemporaryImageDirectory();
        var operations = new SystemImageFileWriteOperations();

        await Assert.ThrowsAsync<ArgumentException>(
            () => operations.CreateTemporaryFileAsync(
                directory.GetPath(fileName),
                TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("folder.jpg")]
    [InlineData("backdrop.png")]
    [InlineData("entry.mkv")]
    [InlineData("entry.strm")]
    [InlineData("tvshow.nfo")]
    public async Task DeleteBoundaryRejectsNonManagedAndMediaPaths(
        string fileName)
    {
        using var directory = new TemporaryImageDirectory();
        string filePath = directory.GetPath(fileName);
        File.WriteAllBytes(filePath, [1, 2, 3]);
        var operations = new SystemImageFileWriteOperations();

        await Assert.ThrowsAsync<ArgumentException>(
            () => operations.DeleteManagedFileAsync(
                filePath,
                TestContext.Current.CancellationToken));
        Assert.Equal([1, 2, 3], File.ReadAllBytes(filePath));
    }

    [Fact]
    public async Task TemporaryCopyRejectsMediaSourceWithoutReadingIt()
    {
        using var directory = new TemporaryImageDirectory();
        string mediaPath = directory.GetPath("entry.strm");
        File.WriteAllBytes(mediaPath, [1, 2, 3]);
        string temporaryPath = directory.GetPath(
            SystemImageFileWriteOperations.TemporaryFilePrefix
            + Guid.NewGuid().ToString("N")
            + ".png");
        var operations = new SystemImageFileWriteOperations();
        await using IImageTemporaryFile temporary =
            await operations.CreateTemporaryFileAsync(
                temporaryPath,
                TestContext.Current.CancellationToken);
        await using var mediaLock = new FileStream(
            mediaPath,
            FileMode.Open,
            FileAccess.ReadWrite,
            FileShare.None);

        await Assert.ThrowsAsync<ArgumentException>(
            () => temporary.CopyFromAsync(
                mediaPath,
                TestContext.Current.CancellationToken));
        Assert.Equal(3, mediaLock.Length);
    }

    [Fact]
    public async Task CommitBoundaryRejectsNfoAndMediaTargets()
    {
        using var directory = new TemporaryImageDirectory();
        string temporaryPath = directory.GetPath(
            SystemImageFileWriteOperations.TemporaryFilePrefix
            + Guid.NewGuid().ToString("N")
            + ".jpg");
        File.WriteAllBytes(temporaryPath, [1]);
        var operations = new SystemImageFileWriteOperations();

        await Assert.ThrowsAsync<ArgumentException>(
            () => operations.MoveFileAsync(
                temporaryPath,
                directory.GetPath("tvshow.nfo"),
                TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<ArgumentException>(
            () => operations.MoveFileAsync(
                temporaryPath,
                directory.GetPath("entry.mkv"),
                TestContext.Current.CancellationToken));
        Assert.True(File.Exists(temporaryPath));
    }

    [Theory]
    [InlineData(".jpg", "poster.jpeg")]
    [InlineData(".png", "poster.jpg")]
    public async Task CommitBoundaryRequiresCanonicalMatchingImageExtension(
        string temporaryExtension,
        string targetFileName)
    {
        using var directory = new TemporaryImageDirectory();
        string temporaryPath = directory.GetPath(
            SystemImageFileWriteOperations.TemporaryFilePrefix
            + Guid.NewGuid().ToString("N")
            + temporaryExtension);
        File.WriteAllBytes(temporaryPath, [1]);
        var operations = new SystemImageFileWriteOperations();

        await Assert.ThrowsAsync<ArgumentException>(
            () => operations.MoveFileAsync(
                temporaryPath,
                directory.GetPath(targetFileName),
                TestContext.Current.CancellationToken));

        Assert.True(File.Exists(temporaryPath));
        Assert.False(File.Exists(directory.GetPath(targetFileName)));
    }

    [Fact]
    public async Task CopyFlushAndCloseReleaseBothHandles()
    {
        using var directory = new TemporaryImageDirectory();
        string sourcePath = directory.GetPath("selected.bin");
        ArtificialImageFiles.Write(sourcePath, ImageActualFormat.Png);
        string temporaryPath = directory.GetPath(
            SystemImageFileWriteOperations.TemporaryFilePrefix
            + Guid.NewGuid().ToString("N")
            + ".png");
        var operations = new SystemImageFileWriteOperations();
        IImageTemporaryFile temporary =
            await operations.CreateTemporaryFileAsync(
                temporaryPath,
                TestContext.Current.CancellationToken);

        await temporary.CopyFromAsync(
            sourcePath,
            TestContext.Current.CancellationToken);
        await temporary.FlushAsync(TestContext.Current.CancellationToken);
        await temporary.DisposeAsync();

        File.Delete(sourcePath);
        File.Delete(temporaryPath);
        Assert.False(File.Exists(sourcePath));
        Assert.False(File.Exists(temporaryPath));
    }
}
