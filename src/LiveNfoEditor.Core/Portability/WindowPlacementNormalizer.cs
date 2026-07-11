namespace LiveNfoEditor.Core.Portability;

public sealed class WindowPlacementNormalizer : IWindowPlacementNormalizer
{
    private const double DefaultWidth = 1024;
    private const double DefaultHeight = 720;

    public WindowPlacementNormalizationResult Normalize(
        WindowPlacement? placement,
        IReadOnlyList<WindowBounds> workingAreas)
    {
        ArgumentNullException.ThrowIfNull(workingAreas);
        WindowBounds[] validWorkingAreas = workingAreas
            .Where(static area => area.IsValid)
            .ToArray();
        if (validWorkingAreas.Length == 0)
        {
            return WindowPlacementNormalizationResult.Create(
                WindowPlacementNormalizationStatus.NoWorkingArea,
                placement: null);
        }

        if (placement is null || !placement.Bounds.IsValid)
        {
            WindowBounds primary = validWorkingAreas[0];
            double width = Math.Min(DefaultWidth, primary.Width);
            double height = Math.Min(DefaultHeight, primary.Height);
            var defaultBounds = new WindowBounds(
                primary.Left + ((primary.Width - width) / 2),
                primary.Top + ((primary.Height - height) / 2),
                width,
                height);
            return WindowPlacementNormalizationResult.Create(
                WindowPlacementNormalizationStatus.Defaulted,
                new WindowPlacement(defaultBounds, WindowPlacementState.Normal));
        }

        WindowBounds original = placement.Bounds;
        WindowBounds target = SelectTargetWorkingArea(original, validWorkingAreas);
        double normalizedWidth = Math.Min(original.Width, target.Width);
        double normalizedHeight = Math.Min(original.Height, target.Height);
        double normalizedLeft = Math.Clamp(
            original.Left,
            target.Left,
            target.Left + target.Width - normalizedWidth);
        double normalizedTop = Math.Clamp(
            original.Top,
            target.Top,
            target.Top + target.Height - normalizedHeight);
        var normalizedBounds = new WindowBounds(
            normalizedLeft,
            normalizedTop,
            normalizedWidth,
            normalizedHeight);
        WindowPlacementState normalizedState = placement.State == WindowPlacementState.Minimized
            ? WindowPlacementState.Normal
            : placement.State;
        bool unchanged = original == normalizedBounds
            && placement.State == normalizedState;

        return WindowPlacementNormalizationResult.Create(
            unchanged
                ? WindowPlacementNormalizationStatus.Unchanged
                : WindowPlacementNormalizationStatus.Adjusted,
            new WindowPlacement(normalizedBounds, normalizedState));
    }

    private static WindowBounds SelectTargetWorkingArea(
        WindowBounds bounds,
        WindowBounds[] workingAreas)
    {
        WindowBounds selected = workingAreas[0];
        double bestIntersection = IntersectionArea(bounds, selected);
        double bestDistance = CenterDistanceSquared(bounds, selected);

        for (int index = 1; index < workingAreas.Length; index++)
        {
            WindowBounds candidate = workingAreas[index];
            double intersection = IntersectionArea(bounds, candidate);
            double distance = CenterDistanceSquared(bounds, candidate);
            if (intersection > bestIntersection
                || (intersection == bestIntersection && distance < bestDistance))
            {
                selected = candidate;
                bestIntersection = intersection;
                bestDistance = distance;
            }
        }

        return selected;
    }

    private static double IntersectionArea(WindowBounds first, WindowBounds second)
    {
        double width = Math.Max(
            0,
            Math.Min(first.Left + first.Width, second.Left + second.Width)
                - Math.Max(first.Left, second.Left));
        double height = Math.Max(
            0,
            Math.Min(first.Top + first.Height, second.Top + second.Height)
                - Math.Max(first.Top, second.Top));
        return width * height;
    }

    private static double CenterDistanceSquared(WindowBounds first, WindowBounds second)
    {
        double horizontal = (first.Left + (first.Width / 2))
            - (second.Left + (second.Width / 2));
        double vertical = (first.Top + (first.Height / 2))
            - (second.Top + (second.Height / 2));
        return (horizontal * horizontal) + (vertical * vertical);
    }
}
