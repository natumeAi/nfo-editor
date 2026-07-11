namespace LiveNfoEditor.Core.Portability;

public sealed class WindowPlacement
{
    public WindowPlacement(WindowBounds bounds, WindowPlacementState state)
    {
        if (!Enum.IsDefined(state))
        {
            throw new ArgumentOutOfRangeException(nameof(state));
        }

        Bounds = bounds;
        State = state;
    }

    public WindowBounds Bounds { get; }

    public WindowPlacementState State { get; }
}
