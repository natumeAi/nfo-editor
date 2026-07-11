using LiveNfoEditor.App.SystemIntegration;
using LiveNfoEditor.Core.Portability;

namespace LiveNfoEditor.App.Tests;

[Trait(TestTraits.TestType, TestTraits.Unit)]
public sealed class WindowsWorkingAreaProviderTests
{
    [Fact]
    public void GetWorkingAreasPreservesAdjacentPhysicalTopologyAcrossMixedDpi()
    {
        var source = new StubMonitorWorkingAreaSource(
            MonitorWorkingAreaQueryResult.CreateSuccess(
            [
                new MonitorWorkingAreaPixels(
                    Left: 0,
                    Top: 0,
                    Width: 1920,
                    Height: 1080,
                    DpiX: 96,
                    DpiY: 96,
                    IsPrimary: true),
                new MonitorWorkingAreaPixels(
                    Left: 1920,
                    Top: 0,
                    Width: 2560,
                    Height: 1440,
                    DpiX: 144,
                    DpiY: 144),
            ]));
        var provider = new WindowsWorkingAreaProvider(source);

        IReadOnlyList<WindowBounds> result = provider.GetWorkingAreas();

        Assert.Equal(
            [
                new WindowBounds(0, 0, 1920, 1080),
                new WindowBounds(1920, 0, 2560, 1440),
            ],
            result);
        Assert.True(result[0].Left + result[0].Width <= result[1].Left);
        Assert.Equal(1, source.QueryCount);
    }

    [Fact]
    public void GetWorkingAreasReturnsPrimaryFirstWithStableSecondaryOrder()
    {
        var source = new StubMonitorWorkingAreaSource(
            MonitorWorkingAreaQueryResult.CreateSuccess(
            [
                new MonitorWorkingAreaPixels(-1280, 0, 1280, 1024, 96, 96),
                new MonitorWorkingAreaPixels(1920, 0, 1920, 1080, 144, 144),
                new MonitorWorkingAreaPixels(
                    0,
                    0,
                    1920,
                    1040,
                    96,
                    96,
                    IsPrimary: true),
            ]));
        var provider = new WindowsWorkingAreaProvider(source);

        IReadOnlyList<WindowBounds> result = provider.GetWorkingAreas();

        Assert.Equal(
            [
                new WindowBounds(0, 0, 1920, 1040),
                new WindowBounds(-1280, 0, 1280, 1024),
                new WindowBounds(1920, 0, 1920, 1080),
            ],
            result);
    }

    [Fact]
    public void GetWorkingAreasFiltersInvalidMonitorDataAndPreservesValidOrder()
    {
        var source = new StubMonitorWorkingAreaSource(
            MonitorWorkingAreaQueryResult.CreateSuccess(
            [
                new MonitorWorkingAreaPixels(0, 0, 0, 1080, 96, 96),
                new MonitorWorkingAreaPixels(10, 20, 800, 600, 96, 96),
                new MonitorWorkingAreaPixels(0, 0, 1920, 1080, 0, 96),
                new MonitorWorkingAreaPixels(-1024, 40, 1024, 768, 96, 96),
            ]));
        var provider = new WindowsWorkingAreaProvider(source);

        IReadOnlyList<WindowBounds> result = provider.GetWorkingAreas();

        Assert.Equal(
            [
                new WindowBounds(10, 20, 800, 600),
                new WindowBounds(-1024, 40, 1024, 768),
            ],
            result);
    }

    [Fact]
    public void GetWorkingAreasReturnsEmptyWhenMonitorQueryIsUnavailable()
    {
        var provider = new WindowsWorkingAreaProvider(
            new StubMonitorWorkingAreaSource(
                MonitorWorkingAreaQueryResult.CreateUnavailable()));

        IReadOnlyList<WindowBounds> result = provider.GetWorkingAreas();

        Assert.Empty(result);
    }

    [Fact]
    public void GetWorkingAreasReturnsEmptyWhenMonitorQueryThrows()
    {
        var provider = new WindowsWorkingAreaProvider(
            new StubMonitorWorkingAreaSource(
                new InvalidOperationException("Artificial query failure.")));

        IReadOnlyList<WindowBounds> result = provider.GetWorkingAreas();

        Assert.Empty(result);
    }

    private sealed class StubMonitorWorkingAreaSource : IMonitorWorkingAreaSource
    {
        private readonly MonitorWorkingAreaQueryResult? result;
        private readonly Exception? exception;

        public StubMonitorWorkingAreaSource(MonitorWorkingAreaQueryResult result)
        {
            this.result = result;
        }

        public StubMonitorWorkingAreaSource(Exception exception)
        {
            this.exception = exception;
        }

        public int QueryCount { get; private set; }

        public MonitorWorkingAreaQueryResult Query()
        {
            QueryCount++;
            if (exception is not null)
            {
                throw exception;
            }

            return result ?? throw new InvalidOperationException(
                "The artificial monitor result was not configured.");
        }
    }
}
