using LiveNfoEditor.App.Lifecycle;
using LiveNfoEditor.App.SystemIntegration;
using LiveNfoEditor.Core.Portability;

namespace LiveNfoEditor.App.Tests;

[Trait(TestTraits.TestType, TestTraits.Unit)]
public sealed class WpfApplicationLifecycleServiceTests
{
    [Fact]
    public async Task LoadAsyncPreservesCapturedPhysicalInitialSizeAtHighDpi()
    {
        var shownWindowAtTwoHundredPercent = new WindowPlacement(
            new WindowBounds(800, 280, 2240, 1520),
            WindowPlacementState.Normal);
        var adapter = new StubWindowPlacementAdapter(
            WindowPlacementCaptureResult.CreateSuccess(
                shownWindowAtTwoHundredPercent));
        var service = CreateService(
            ApplicationSettings.Default,
            [new WindowBounds(0, 0, 3840, 2080)],
            adapter);

        ApplicationStartupState result = await service.LoadAsync(
            TestContext.Current.CancellationToken);

        Assert.Equal(ApplicationStartupStatus.Ready, result.Status);
        Assert.Equal(
            WindowPlacementNormalizationStatus.Unchanged,
            result.NormalizationStatus);
        Assert.Equal(WindowPlacementApplyStatus.Applied, result.WindowPlacementStatus);
        Assert.Equal(1, adapter.CaptureCount);
        Assert.Equal(shownWindowAtTwoHundredPercent.Bounds, adapter.AppliedPlacement?.Bounds);
    }

    [Fact]
    public async Task LoadAsyncClampsCapturedHighDpiInitialSizeToSmallWorkingArea()
    {
        var shownWindowAtTwoHundredPercent = new WindowPlacement(
            new WindowBounds(-160, -120, 2240, 1520),
            WindowPlacementState.Normal);
        var adapter = new StubWindowPlacementAdapter(
            WindowPlacementCaptureResult.CreateSuccess(
                shownWindowAtTwoHundredPercent));
        var service = CreateService(
            ApplicationSettings.Default,
            [new WindowBounds(0, 0, 1920, 1040)],
            adapter);

        ApplicationStartupState result = await service.LoadAsync(
            TestContext.Current.CancellationToken);

        Assert.Equal(
            WindowPlacementNormalizationStatus.Adjusted,
            result.NormalizationStatus);
        Assert.Equal(
            new WindowBounds(0, 0, 1920, 1040),
            adapter.AppliedPlacement?.Bounds);
    }

    [Fact]
    public async Task LoadAsyncDoesNotReplaceSavedPhysicalPlacementWithShownWindow()
    {
        var savedPlacement = new WindowPlacement(
            new WindowBounds(2080, 120, 1600, 1000),
            WindowPlacementState.Maximized);
        var adapter = new StubWindowPlacementAdapter(
            WindowPlacementCaptureResult.CreateSuccess(
                new WindowPlacement(
                    new WindowBounds(100, 100, 1120, 760),
                    WindowPlacementState.Normal)));
        var service = CreateService(
            ApplicationSettings.Create(null, savedPlacement),
            [
                new WindowBounds(0, 0, 1920, 1040),
                new WindowBounds(1920, 0, 2560, 1400),
            ],
            adapter);

        ApplicationStartupState result = await service.LoadAsync(
            TestContext.Current.CancellationToken);

        Assert.Equal(ApplicationStartupStatus.Ready, result.Status);
        Assert.Equal(0, adapter.CaptureCount);
        Assert.Equal(savedPlacement.Bounds, adapter.AppliedPlacement?.Bounds);
        Assert.Equal(savedPlacement.State, adapter.AppliedPlacement?.State);
    }

    private static WpfApplicationLifecycleService CreateService(
        ApplicationSettings settings,
        IReadOnlyList<WindowBounds> workingAreas,
        StubWindowPlacementAdapter adapter)
    {
        return new WpfApplicationLifecycleService(
            new StubSettingsService(settings),
            new StubRecentDirectoryService(),
            new WindowPlacementNormalizer(),
            new StubWorkingAreaProvider(workingAreas),
            adapter);
    }

    private sealed class StubSettingsService : ISettingsService
    {
        public StubSettingsService(ApplicationSettings settings)
        {
            Current = settings;
        }

        public ApplicationSettings Current { get; }

        public Task<SettingsLoadResult> LoadAsync(
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(SettingsLoadResult.Create(
                SettingsLoadStatus.MissingUsingDefaults,
                Current));
        }

        public Task<SettingsSaveResult> SaveAsync(
            ApplicationSettings settings,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    private sealed class StubRecentDirectoryService :
        IRecentConcertDirectoryService
    {
        public Task<RecentConcertDirectoryResult> CheckAsync(
            string? directoryPath,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(RecentConcertDirectoryResult.Create(
                RecentConcertDirectoryStatus.NotConfigured));
        }
    }

    private sealed class StubWorkingAreaProvider : IWorkingAreaProvider
    {
        private readonly IReadOnlyList<WindowBounds> workingAreas;

        public StubWorkingAreaProvider(
            IReadOnlyList<WindowBounds> workingAreas)
        {
            this.workingAreas = workingAreas;
        }

        public IReadOnlyList<WindowBounds> GetWorkingAreas() => workingAreas;
    }

    private sealed class StubWindowPlacementAdapter : IWindowPlacementAdapter
    {
        private readonly WindowPlacementCaptureResult captureResult;

        public StubWindowPlacementAdapter(
            WindowPlacementCaptureResult captureResult)
        {
            this.captureResult = captureResult;
        }

        public int CaptureCount { get; private set; }

        public WindowPlacement? AppliedPlacement { get; private set; }

        public WindowPlacementApplyResult Apply(WindowPlacement placement)
        {
            AppliedPlacement = placement;
            return WindowPlacementApplyResult.Create(
                WindowPlacementApplyStatus.Applied);
        }

        public WindowPlacementCaptureResult Capture()
        {
            CaptureCount++;
            return captureResult;
        }
    }
}
