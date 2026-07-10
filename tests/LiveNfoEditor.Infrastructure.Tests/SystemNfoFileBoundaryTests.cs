using LiveNfoEditor.Infrastructure.Nfo;

namespace LiveNfoEditor.Infrastructure.Tests;

public sealed class SystemNfoFileBoundaryTests
{
    [Theory]
    [InlineData(@"X:\Concert\entry.mkv")]
    [InlineData(@"X:\Concert\entry.STRM")]
    public async Task ContentReaderRejectsMediaPathBeforeFileAccess(string mediaPath)
    {
        var fileSystem = new SystemNfoFileSystem();

        await Assert.ThrowsAsync<ArgumentException>(
            async () => await fileSystem.ReadFileAsync(
                mediaPath,
                TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData(@"X:\Concert\entry.mkv")]
    [InlineData(@"X:\Concert\entry.strm")]
    public async Task MetadataProviderRejectsMediaPathBeforeFileAccess(string mediaPath)
    {
        var metadataProvider = new SystemNfoFileMetadataProvider();

        await Assert.ThrowsAsync<ArgumentException>(
            async () => await metadataProvider.GetMetadataAsync(
                mediaPath,
                TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task WriteOperationsRejectNonApplicationTemporaryPath()
    {
        var operations = new SystemNfoFileWriteOperations();

        await Assert.ThrowsAsync<ArgumentException>(
            async () => await operations.CreateTemporaryFileAsync(
                @"X:\Concert\entry.mkv",
                TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<ArgumentException>(
            async () => await operations.DeleteFileIfExistsAsync(
                @"X:\Concert\other.tmp",
                TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData(@"X:\Concert\entry.mkv")]
    [InlineData(@"X:\Concert\entry.strm")]
    [InlineData(@"X:\Other\tvshow.nfo")]
    public async Task CommitOperationsRejectMediaOrDifferentDirectoryTarget(
        string targetPath)
    {
        var operations = new SystemNfoFileWriteOperations();
        const string temporaryPath =
            @"X:\Concert\.live-nfo-editor-0123456789abcdef.tmp";

        await Assert.ThrowsAsync<ArgumentException>(
            async () => await operations.ReplaceFileAsync(
                temporaryPath,
                targetPath,
                TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<ArgumentException>(
            async () => await operations.MoveFileAsync(
                temporaryPath,
                targetPath,
                TestContext.Current.CancellationToken));
    }
}
