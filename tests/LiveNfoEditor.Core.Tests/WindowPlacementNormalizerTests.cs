using LiveNfoEditor.Core.Portability;

namespace LiveNfoEditor.Core.Tests;

public sealed class WindowPlacementNormalizerTests
{
    private readonly WindowPlacementNormalizer normalizer = new();

    [Fact]
    public void NormalizeKeepsVisibleNormalPlacementUnchanged()
    {
        var placement = Placement(100, 120, 900, 600, WindowPlacementState.Normal);

        WindowPlacementNormalizationResult result = normalizer.Normalize(
            placement,
            [new WindowBounds(0, 0, 1920, 1040)]);

        Assert.Equal(WindowPlacementNormalizationStatus.Unchanged, result.Status);
        AssertPlacement(result.Placement, 100, 120, 900, 600, WindowPlacementState.Normal);
    }

    [Fact]
    public void NormalizeNeverRestoresMinimizedState()
    {
        var placement = Placement(100, 120, 900, 600, WindowPlacementState.Minimized);

        WindowPlacementNormalizationResult result = normalizer.Normalize(
            placement,
            [new WindowBounds(0, 0, 1920, 1040)]);

        Assert.Equal(WindowPlacementNormalizationStatus.Adjusted, result.Status);
        AssertPlacement(result.Placement, 100, 120, 900, 600, WindowPlacementState.Normal);
    }

    [Fact]
    public void NormalizePreservesMaximizedState()
    {
        var placement = Placement(80, 90, 1200, 800, WindowPlacementState.Maximized);

        WindowPlacementNormalizationResult result = normalizer.Normalize(
            placement,
            [new WindowBounds(0, 0, 1920, 1040)]);

        Assert.Equal(WindowPlacementNormalizationStatus.Unchanged, result.Status);
        Assert.Equal(WindowPlacementState.Maximized, result.Placement!.State);
    }

    [Theory]
    [InlineData(-2000, 100, 800, 600, 0, 100, 800, 600)]
    [InlineData(1800, 900, 800, 600, 1120, 440, 800, 600)]
    [InlineData(-100, -100, 800, 600, 0, 0, 800, 600)]
    [InlineData(100, 100, 2400, 1400, 0, 0, 1920, 1040)]
    public void NormalizeClampsPlacementInsideWorkingArea(
        double left,
        double top,
        double width,
        double height,
        double expectedLeft,
        double expectedTop,
        double expectedWidth,
        double expectedHeight)
    {
        WindowPlacementNormalizationResult result = normalizer.Normalize(
            Placement(left, top, width, height, WindowPlacementState.Normal),
            [new WindowBounds(0, 0, 1920, 1040)]);

        Assert.Equal(WindowPlacementNormalizationStatus.Adjusted, result.Status);
        AssertPlacement(
            result.Placement,
            expectedLeft,
            expectedTop,
            expectedWidth,
            expectedHeight,
            WindowPlacementState.Normal);
    }

    [Fact]
    public void NormalizeUsesClosestWorkingAreaWhenDisplayWasRemoved()
    {
        var placement = Placement(2500, 100, 800, 600, WindowPlacementState.Normal);
        WindowBounds[] workAreas =
        [
            new WindowBounds(0, 0, 1920, 1040),
            new WindowBounds(-1600, 0, 1600, 900),
        ];

        WindowPlacementNormalizationResult result = normalizer.Normalize(
            placement,
            workAreas);

        AssertPlacement(result.Placement, 1120, 100, 800, 600, WindowPlacementState.Normal);
    }

    [Fact]
    public void NormalizeUsesIntersectingNegativeCoordinateDisplay()
    {
        var placement = Placement(-1500, 100, 1000, 700, WindowPlacementState.Normal);
        WindowBounds[] workAreas =
        [
            new WindowBounds(0, 0, 1920, 1040),
            new WindowBounds(-1600, 0, 1600, 900),
        ];

        WindowPlacementNormalizationResult result = normalizer.Normalize(
            placement,
            workAreas);

        Assert.Equal(WindowPlacementNormalizationStatus.Unchanged, result.Status);
        AssertPlacement(result.Placement, -1500, 100, 1000, 700, WindowPlacementState.Normal);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void NormalizeCentersDefaultForMissingOrInvalidPlacement(bool missing)
    {
        WindowPlacement? placement = missing
            ? null
            : Placement(double.NaN, 0, 800, 600, WindowPlacementState.Maximized);

        WindowPlacementNormalizationResult result = normalizer.Normalize(
            placement,
            [new WindowBounds(100, 50, 800, 600)]);

        Assert.Equal(WindowPlacementNormalizationStatus.Defaulted, result.Status);
        AssertPlacement(result.Placement, 100, 50, 800, 600, WindowPlacementState.Normal);
    }

    [Fact]
    public void NormalizeCentersDefaultWithoutUpscalingOnLargeDisplay()
    {
        WindowPlacementNormalizationResult result = normalizer.Normalize(
            placement: null,
            [new WindowBounds(0, 0, 1920, 1080)]);

        AssertPlacement(result.Placement, 448, 180, 1024, 720, WindowPlacementState.Normal);
    }

    [Fact]
    public void NormalizeReturnsNoPlacementWithoutValidWorkingArea()
    {
        WindowBounds[] workAreas =
        [
            new WindowBounds(0, 0, 0, 600),
            new WindowBounds(double.NaN, 0, 800, 600),
        ];

        WindowPlacementNormalizationResult result = normalizer.Normalize(
            Placement(10, 10, 800, 600, WindowPlacementState.Minimized),
            workAreas);

        Assert.Equal(WindowPlacementNormalizationStatus.NoWorkingArea, result.Status);
        Assert.Null(result.Placement);
    }

    [Fact]
    public void NormalizeRejectsNullWorkingAreaCollection()
    {
        Assert.Throws<ArgumentNullException>(
            () => normalizer.Normalize(placement: null, workingAreas: null!));
    }

    private static WindowPlacement Placement(
        double left,
        double top,
        double width,
        double height,
        WindowPlacementState state)
    {
        return new WindowPlacement(
            new WindowBounds(left, top, width, height),
            state);
    }

    private static void AssertPlacement(
        WindowPlacement? placement,
        double left,
        double top,
        double width,
        double height,
        WindowPlacementState state)
    {
        Assert.NotNull(placement);
        Assert.Equal(new WindowBounds(left, top, width, height), placement.Bounds);
        Assert.Equal(state, placement.State);
    }
}
