using System.Security;
using LiveNfoEditor.Core.Portability;
using LiveNfoEditor.Infrastructure.Portability;

namespace LiveNfoEditor.Infrastructure.Tests;

public sealed class RecentConcertDirectoryServiceTests
{
    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Unit)]
    public async Task CheckReturnsNotConfiguredWithoutFilesystemAccess()
    {
        var access = new FakeDirectoryAccess();
        var service = new RecentConcertDirectoryService(access);

        RecentConcertDirectoryResult result = await service.CheckAsync(
            directoryPath: null,
            CancellationToken.None);

        Assert.Equal(RecentConcertDirectoryStatus.NotConfigured, result.Status);
        Assert.Equal(0, access.Calls);
    }

    [Theory]
    [Trait(TestTraits.TestType, TestTraits.Unit)]
    [InlineData("")]
    [InlineData("relative\\concert")]
    public async Task CheckRejectsInvalidPathWithoutFilesystemAccess(string path)
    {
        var access = new FakeDirectoryAccess();
        var service = new RecentConcertDirectoryService(access);

        RecentConcertDirectoryResult result = await service.CheckAsync(
            path,
            CancellationToken.None);

        Assert.Equal(RecentConcertDirectoryStatus.Inaccessible, result.Status);
        Assert.Equal(0, access.Calls);
    }

    [Theory]
    [Trait(TestTraits.TestType, TestTraits.Unit)]
    [InlineData(FileAttributes.Directory, RecentConcertDirectoryStatus.Available)]
    [InlineData(FileAttributes.Normal, RecentConcertDirectoryStatus.Missing)]
    public async Task CheckMapsDirectoryAttributes(
        FileAttributes attributes,
        RecentConcertDirectoryStatus expectedStatus)
    {
        var access = new FakeDirectoryAccess { Attributes = attributes };
        var service = new RecentConcertDirectoryService(access);

        RecentConcertDirectoryResult result = await service.CheckAsync(
            ArtificialAbsolutePath(),
            CancellationToken.None);

        Assert.Equal(expectedStatus, result.Status);
        Assert.Equal(1, access.Calls);
    }

    [Theory]
    [Trait(TestTraits.TestType, TestTraits.Unit)]
    [InlineData(typeof(FileNotFoundException), RecentConcertDirectoryStatus.Missing)]
    [InlineData(typeof(DirectoryNotFoundException), RecentConcertDirectoryStatus.Missing)]
    [InlineData(typeof(UnauthorizedAccessException), RecentConcertDirectoryStatus.Inaccessible)]
    [InlineData(typeof(SecurityException), RecentConcertDirectoryStatus.Inaccessible)]
    [InlineData(typeof(IOException), RecentConcertDirectoryStatus.Inaccessible)]
    [InlineData(typeof(ArgumentException), RecentConcertDirectoryStatus.Inaccessible)]
    [InlineData(typeof(NotSupportedException), RecentConcertDirectoryStatus.Inaccessible)]
    public async Task CheckMapsFilesystemFailureWithoutThrowing(
        Type exceptionType,
        RecentConcertDirectoryStatus expectedStatus)
    {
        var access = new FakeDirectoryAccess
        {
            Exception = (Exception)Activator.CreateInstance(exceptionType)!,
        };
        var service = new RecentConcertDirectoryService(access);

        RecentConcertDirectoryResult result = await service.CheckAsync(
            ArtificialAbsolutePath(),
            CancellationToken.None);

        Assert.Equal(expectedStatus, result.Status);
    }

    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Unit)]
    public async Task CheckHonorsCancellationWithoutFilesystemAccess()
    {
        var access = new FakeDirectoryAccess();
        var service = new RecentConcertDirectoryService(access);
        using var source = new CancellationTokenSource();
        source.Cancel();

        RecentConcertDirectoryResult result = await service.CheckAsync(
            ArtificialAbsolutePath(),
            source.Token);

        Assert.Equal(RecentConcertDirectoryStatus.Canceled, result.Status);
        Assert.Equal(0, access.Calls);
    }

    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Integration)]
    public async Task SystemBoundaryChecksDirectoryWithoutEnumeratingItsContents()
    {
        string root = Path.Combine(
            Path.GetTempPath(),
            "LiveNfoEditor.Tests",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        string lockedMediaPath = Path.Combine(root, "ARTIFICIAL.mkv");
        await File.WriteAllBytesAsync(
            lockedMediaPath,
            Array.Empty<byte>(),
            TestContext.Current.CancellationToken);
        try
        {
            await using var lockedMedia = new FileStream(
                lockedMediaPath,
                FileMode.Open,
                FileAccess.ReadWrite,
                FileShare.None);
            var service = new RecentConcertDirectoryService();

            RecentConcertDirectoryResult result = await service.CheckAsync(
                root,
                CancellationToken.None);

            Assert.Equal(RecentConcertDirectoryStatus.Available, result.Status);
            Assert.Equal(0, lockedMedia.Length);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static string ArtificialAbsolutePath()
    {
        return Path.Combine(
            Path.GetPathRoot(Environment.SystemDirectory)!,
            "Artificial Concert");
    }

    private sealed class FakeDirectoryAccess : IRecentConcertDirectoryAccess
    {
        public FileAttributes Attributes { get; init; } = FileAttributes.Directory;

        public Exception? Exception { get; init; }

        public int Calls { get; private set; }

        public Task<FileAttributes> GetAttributesAsync(
            string directoryPath,
            CancellationToken cancellationToken)
        {
            Calls++;
            if (Exception is not null)
            {
                throw Exception;
            }

            return Task.FromResult(Attributes);
        }
    }
}
