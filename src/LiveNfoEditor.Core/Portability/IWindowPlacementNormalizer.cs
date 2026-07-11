namespace LiveNfoEditor.Core.Portability;

public interface IWindowPlacementNormalizer
{
    WindowPlacementNormalizationResult Normalize(
        WindowPlacement? placement,
        IReadOnlyList<WindowBounds> workingAreas);
}
