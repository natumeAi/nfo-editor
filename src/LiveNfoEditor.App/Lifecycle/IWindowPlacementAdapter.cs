using LiveNfoEditor.Core.Portability;

namespace LiveNfoEditor.App.Lifecycle;

public interface IWindowPlacementAdapter
{
    WindowPlacementApplyResult Apply(WindowPlacement placement);

    WindowPlacementCaptureResult Capture();
}

public enum WindowPlacementApplyStatus
{
    NotRequested,
    Applied,
    WindowUnavailable,
    InvalidPlacement,
    Failed,
}

public sealed class WindowPlacementApplyResult
{
    private WindowPlacementApplyResult(WindowPlacementApplyStatus status)
    {
        Status = status;
    }

    public WindowPlacementApplyStatus Status { get; }

    public bool IsApplied => Status == WindowPlacementApplyStatus.Applied;

    public static WindowPlacementApplyResult Create(
        WindowPlacementApplyStatus status)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status));
        }

        return new WindowPlacementApplyResult(status);
    }
}

public enum WindowPlacementCaptureStatus
{
    Captured,
    WindowUnavailable,
    InvalidBounds,
    Failed,
}

public sealed class WindowPlacementCaptureResult
{
    private WindowPlacementCaptureResult(
        WindowPlacementCaptureStatus status,
        WindowPlacement? placement)
    {
        Status = status;
        Placement = placement;
    }

    public WindowPlacementCaptureStatus Status { get; }

    public bool IsCaptured => Status == WindowPlacementCaptureStatus.Captured;

    public WindowPlacement? Placement { get; }

    public static WindowPlacementCaptureResult CreateSuccess(
        WindowPlacement placement)
    {
        ArgumentNullException.ThrowIfNull(placement);
        return new WindowPlacementCaptureResult(
            WindowPlacementCaptureStatus.Captured,
            placement);
    }

    public static WindowPlacementCaptureResult CreateFailure(
        WindowPlacementCaptureStatus status)
    {
        if (!Enum.IsDefined(status)
            || status == WindowPlacementCaptureStatus.Captured)
        {
            throw new ArgumentOutOfRangeException(nameof(status));
        }

        return new WindowPlacementCaptureResult(status, placement: null);
    }
}
