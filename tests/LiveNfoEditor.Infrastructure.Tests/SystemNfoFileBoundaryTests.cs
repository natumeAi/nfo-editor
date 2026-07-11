using LiveNfoEditor.Infrastructure.Nfo;

namespace LiveNfoEditor.Infrastructure.Tests;

[Trait(TestTraits.TestType, TestTraits.Unit)]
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

    [Theory]
    [InlineData("create")]
    [InlineData("delete")]
    public async Task WriteOperationRejectsNonApplicationTemporaryPath(
        string operation)
    {
        var operations = new SystemNfoFileWriteOperations();

        Func<Task> action = operation switch
        {
            "create" => () => operations.CreateTemporaryFileAsync(
                @"X:\Concert\entry.mkv",
                TestContext.Current.CancellationToken),
            "delete" => () => operations.DeleteFileIfExistsAsync(
                @"X:\Concert\other.tmp",
                TestContext.Current.CancellationToken),
            _ => throw new ArgumentOutOfRangeException(nameof(operation)),
        };

        await Assert.ThrowsAsync<ArgumentException>(action);
    }

    [Theory]
    [InlineData("replace", @"X:\Concert\entry.mkv")]
    [InlineData("replace", @"X:\Concert\entry.strm")]
    [InlineData("replace", @"X:\Other\tvshow.nfo")]
    [InlineData("move", @"X:\Concert\entry.mkv")]
    [InlineData("move", @"X:\Concert\entry.strm")]
    [InlineData("move", @"X:\Other\tvshow.nfo")]
    public async Task CommitOperationsRejectMediaOrDifferentDirectoryTarget(
        string operation,
        string targetPath)
    {
        var operations = new SystemNfoFileWriteOperations();
        const string temporaryPath =
            @"X:\Concert\.live-nfo-editor-0123456789abcdef.tmp";

        Func<Task> action = operation switch
        {
            "replace" => () => operations.ReplaceFileAsync(
                temporaryPath,
                targetPath,
                TestContext.Current.CancellationToken),
            "move" => () => operations.MoveFileAsync(
                temporaryPath,
                targetPath,
                TestContext.Current.CancellationToken),
            _ => throw new ArgumentOutOfRangeException(nameof(operation)),
        };

        await Assert.ThrowsAsync<ArgumentException>(action);
    }
}
