using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using LiveNfoEditor.App.Lifecycle;
using LiveNfoEditor.Core.Portability;

namespace LiveNfoEditor.App.Tests;

[Collection(WpfStaTestGroup.Name)]
[Trait(TestTraits.TestType, TestTraits.Integration)]
public sealed class WpfWindowPlacementAdapterTests
{
    [Fact]
    public Task ApplyAndCaptureRoundTripsShownWindowNormalAndMaximizedBounds()
    {
        return StaTestThread.RunAsync(RunRoundTripAsync);
    }

    private static async Task RunRoundTripAsync()
    {
        var parameters = new HwndSourceParameters(
            "LiveNfoEditor placement integration test")
        {
            PositionX = 120,
            PositionY = 120,
            Width = 640,
            Height = 480,
            WindowStyle = unchecked((int)0x10CF0000),
        };
        using var source = new HwndSource(parameters)
        {
            RootVisual = new DrawingVisual(),
        };

        await PumpDispatcherAsync();
        Assert.NotEqual(nint.Zero, source.Handle);

        var adapter = new WpfWindowPlacementAdapter(() => source.Handle);
        WindowPlacementCaptureResult initialCapture = adapter.Capture();
        Assert.Equal(
            WindowPlacementCaptureStatus.Captured,
            initialCapture.Status);
        WindowBounds initialBounds = Assert.IsType<WindowPlacement>(
            initialCapture.Placement).Bounds;
        var requestedBounds = new WindowBounds(
            initialBounds.Left + 16,
            initialBounds.Top + 16,
            Math.Max(320, initialBounds.Width - 64),
            Math.Max(240, initialBounds.Height - 48));

        WindowPlacementApplyResult normalApply = adapter.Apply(
            new WindowPlacement(
                requestedBounds,
                WindowPlacementState.Normal));
        await PumpDispatcherAsync();

        Assert.Equal(WindowPlacementApplyStatus.Applied, normalApply.Status);
        AssertCapturedPlacement(
            adapter.Capture(),
            requestedBounds,
            WindowPlacementState.Normal);

        WindowPlacementApplyResult maximizedApply = adapter.Apply(
            new WindowPlacement(
                requestedBounds,
                WindowPlacementState.Maximized));
        await PumpDispatcherAsync();

        Assert.Equal(
            WindowPlacementApplyStatus.Applied,
            maximizedApply.Status);
        AssertCapturedPlacement(
            adapter.Capture(),
            requestedBounds,
            WindowPlacementState.Maximized);

        WindowPlacementApplyResult restoredApply = adapter.Apply(
            new WindowPlacement(
                requestedBounds,
                WindowPlacementState.Normal));
        await PumpDispatcherAsync();

        Assert.Equal(
            WindowPlacementApplyStatus.Applied,
            restoredApply.Status);
        AssertCapturedPlacement(
            adapter.Capture(),
            requestedBounds,
            WindowPlacementState.Normal);
    }

    private static void AssertCapturedPlacement(
        WindowPlacementCaptureResult result,
        WindowBounds expectedBounds,
        WindowPlacementState expectedState)
    {
        Assert.Equal(WindowPlacementCaptureStatus.Captured, result.Status);
        WindowPlacement placement = Assert.IsType<WindowPlacement>(
            result.Placement);
        Assert.Equal(expectedState, placement.State);
        AssertClose(expectedBounds.Left, placement.Bounds.Left);
        AssertClose(expectedBounds.Top, placement.Bounds.Top);
        AssertClose(expectedBounds.Width, placement.Bounds.Width);
        AssertClose(expectedBounds.Height, placement.Bounds.Height);
    }

    private static void AssertClose(double expected, double actual)
    {
        Assert.InRange(actual, expected - 2, expected + 2);
    }

    private static async Task PumpDispatcherAsync()
    {
        await Dispatcher.CurrentDispatcher.InvokeAsync(
            static () => { },
            DispatcherPriority.ApplicationIdle);
    }
}
