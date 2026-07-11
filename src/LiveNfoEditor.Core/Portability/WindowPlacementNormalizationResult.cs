namespace LiveNfoEditor.Core.Portability;

public sealed class WindowPlacementNormalizationResult
{
    private WindowPlacementNormalizationResult(
        WindowPlacementNormalizationStatus status,
        WindowPlacement? placement)
    {
        Status = status;
        Placement = placement;
    }

    public WindowPlacementNormalizationStatus Status { get; }

    public WindowPlacement? Placement { get; }

    public static WindowPlacementNormalizationResult Create(
        WindowPlacementNormalizationStatus status,
        WindowPlacement? placement)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status));
        }

        bool requiresPlacement = status != WindowPlacementNormalizationStatus.NoWorkingArea;
        if (requiresPlacement != (placement is not null))
        {
            throw new ArgumentException(
                "The placement must match the normalization status.",
                nameof(placement));
        }

        return new WindowPlacementNormalizationResult(status, placement);
    }
}
