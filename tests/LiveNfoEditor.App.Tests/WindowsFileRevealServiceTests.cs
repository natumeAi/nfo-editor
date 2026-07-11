using LiveNfoEditor.App.SystemIntegration;

namespace LiveNfoEditor.App.Tests;

[Trait(TestTraits.TestType, TestTraits.Unit)]
public sealed class WindowsFileRevealServiceTests
{
    [Fact]
    public async Task RevealAsyncStartsExplorerWithValidatedAbsoluteNfoPath()
    {
        var directoryProvider = new StubWindowsDirectoryProvider(@"C:\Windows");
        var launcher = new RecordingExplorerLauncher(
            ExplorerSelectLaunchResult.Create(ExplorerSelectLaunchStatus.Started));
        var service = new WindowsFileRevealService(directoryProvider, launcher);

        FileRevealResult result = await service.RevealAsync(
            @"C:\Concert\tvshow.NFO",
            CancellationToken.None);

        Assert.Equal(FileRevealStatus.Revealed, result.Status);
        ExplorerSelectRequest request = Assert.Single(launcher.Requests);
        Assert.Equal(@"C:\Windows\explorer.exe", request.ExplorerExecutablePath);
        Assert.Equal(@"C:\Concert\tvshow.NFO", request.TargetFilePath);
        Assert.Equal(1, directoryProvider.ReadCount);
    }

    [Theory]
    [InlineData(@"C:\Concert\episode.mkv")]
    [InlineData(@"C:\Concert\episode.strm")]
    [InlineData("episode.nfo")]
    [InlineData(" ")]
    public async Task RevealAsyncRejectsInvalidOrMediaPathBeforeReadingSystemState(
        string path)
    {
        var directoryProvider = new StubWindowsDirectoryProvider(@"C:\Windows");
        var launcher = new RecordingExplorerLauncher(
            ExplorerSelectLaunchResult.Create(ExplorerSelectLaunchStatus.Started));
        var service = new WindowsFileRevealService(directoryProvider, launcher);

        FileRevealResult result = await service.RevealAsync(
            path,
            CancellationToken.None);

        Assert.Equal(FileRevealStatus.InvalidNfoPath, result.Status);
        Assert.Equal(0, directoryProvider.ReadCount);
        Assert.Empty(launcher.Requests);
    }

    [Fact]
    public async Task RevealAsyncHonorsPreCanceledRequestBeforeReadingSystemState()
    {
        var directoryProvider = new StubWindowsDirectoryProvider(@"C:\Windows");
        var launcher = new RecordingExplorerLauncher(
            ExplorerSelectLaunchResult.Create(ExplorerSelectLaunchStatus.Started));
        var service = new WindowsFileRevealService(directoryProvider, launcher);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        FileRevealResult result = await service.RevealAsync(
            @"C:\Concert\tvshow.nfo",
            cancellation.Token);

        Assert.Equal(FileRevealStatus.Canceled, result.Status);
        Assert.Equal(0, directoryProvider.ReadCount);
        Assert.Empty(launcher.Requests);
    }

    [Fact]
    public async Task RevealAsyncDoesNotLaunchWhenWindowsDirectoryIsUnavailable()
    {
        var launcher = new RecordingExplorerLauncher(
            ExplorerSelectLaunchResult.Create(ExplorerSelectLaunchStatus.Started));
        var service = new WindowsFileRevealService(
            new StubWindowsDirectoryProvider("Windows"),
            launcher);

        FileRevealResult result = await service.RevealAsync(
            @"C:\Concert\tvshow.nfo",
            CancellationToken.None);

        Assert.Equal(FileRevealStatus.WindowsDirectoryUnavailable, result.Status);
        Assert.Empty(launcher.Requests);
    }

    [Theory]
    [InlineData(ExplorerSelectLaunchStatus.Failed, FileRevealStatus.LaunchFailed)]
    [InlineData(ExplorerSelectLaunchStatus.Canceled, FileRevealStatus.Canceled)]
    public async Task RevealAsyncMapsStructuredLauncherOutcome(
        ExplorerSelectLaunchStatus launcherStatus,
        FileRevealStatus expectedStatus)
    {
        var launcher = new RecordingExplorerLauncher(
            ExplorerSelectLaunchResult.Create(launcherStatus));
        var service = new WindowsFileRevealService(
            new StubWindowsDirectoryProvider(@"C:\Windows"),
            launcher);

        FileRevealResult result = await service.RevealAsync(
            @"C:\Concert\tvshow.nfo",
            CancellationToken.None);

        Assert.Equal(expectedStatus, result.Status);
        Assert.Single(launcher.Requests);
    }

    [Fact]
    public async Task RevealAsyncMapsLauncherExceptionWithoutEscapingDetails()
    {
        var launcher = new RecordingExplorerLauncher(
            new InvalidOperationException("Artificial process failure."));
        var service = new WindowsFileRevealService(
            new StubWindowsDirectoryProvider(@"C:\Windows"),
            launcher);

        FileRevealResult result = await service.RevealAsync(
            @"C:\Concert\tvshow.nfo",
            CancellationToken.None);

        Assert.Equal(FileRevealStatus.LaunchFailed, result.Status);
        Assert.Single(launcher.Requests);
    }

    private sealed class StubWindowsDirectoryProvider : IWindowsDirectoryProvider
    {
        private readonly string windowsDirectory;

        public StubWindowsDirectoryProvider(string windowsDirectory)
        {
            this.windowsDirectory = windowsDirectory;
        }

        public int ReadCount { get; private set; }

        public string WindowsDirectory
        {
            get
            {
                ReadCount++;
                return windowsDirectory;
            }
        }
    }

    private sealed class RecordingExplorerLauncher : IExplorerSelectProcessLauncher
    {
        private readonly ExplorerSelectLaunchResult? result;
        private readonly Exception? exception;

        public RecordingExplorerLauncher(ExplorerSelectLaunchResult result)
        {
            this.result = result;
        }

        public RecordingExplorerLauncher(Exception exception)
        {
            this.exception = exception;
        }

        public List<ExplorerSelectRequest> Requests { get; } = [];

        public Task<ExplorerSelectLaunchResult> LaunchAsync(
            ExplorerSelectRequest request,
            CancellationToken cancellationToken)
        {
            Requests.Add(request);
            if (exception is not null)
            {
                throw exception;
            }

            return Task.FromResult(result ?? throw new InvalidOperationException(
                "The artificial launch result was not configured."));
        }
    }
}
