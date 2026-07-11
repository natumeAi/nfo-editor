using LiveNfoEditor.App.Dialogs;

namespace LiveNfoEditor.App.Tests;

[Trait(TestTraits.TestType, TestTraits.Unit)]
public sealed class SaveRecoveryOptionTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ConstructorSelectsOnlyRetryableOption(bool canRetry)
    {
        SaveRecoveryOption option = CreateOption(
            canRetry,
            canForceOverwrite: true);

        Assert.Equal(canRetry, option.IsSelected);
        Assert.False(option.ForceOverwrite);
        Assert.Equal(
            canRetry && option.CanForceOverwrite,
            option.CanSelectForceOverwrite);
    }

    [Fact]
    public void ForceOverwriteRequiresPermissionAndSelection()
    {
        SaveRecoveryOption permitted = CreateOption(
            canRetry: true,
            canForceOverwrite: true);
        SaveRecoveryOption forbidden = CreateOption(
            canRetry: true,
            canForceOverwrite: false);

        permitted.ForceOverwrite = true;
        forbidden.ForceOverwrite = true;

        Assert.True(permitted.ForceOverwrite);
        Assert.False(forbidden.ForceOverwrite);
    }

    [Fact]
    public void DeselectingClearsForceOverwriteAndPreventsReenablingIt()
    {
        SaveRecoveryOption option = CreateOption(
            canRetry: true,
            canForceOverwrite: true);
        option.ForceOverwrite = true;

        option.IsSelected = false;
        option.ForceOverwrite = true;

        Assert.False(option.IsSelected);
        Assert.False(option.ForceOverwrite);
        Assert.False(option.CanSelectForceOverwrite);
    }

    [Fact]
    public void ReselectingDoesNotRestoreEarlierForceOverwriteChoice()
    {
        SaveRecoveryOption option = CreateOption(
            canRetry: true,
            canForceOverwrite: true);
        option.ForceOverwrite = true;
        option.IsSelected = false;

        option.IsSelected = true;

        Assert.True(option.IsSelected);
        Assert.False(option.ForceOverwrite);
        Assert.True(option.CanSelectForceOverwrite);
    }

    [Fact]
    public void SelectionNotifiesForceOverwriteAvailability()
    {
        SaveRecoveryOption option = CreateOption(
            canRetry: true,
            canForceOverwrite: true);
        var notifiedProperties = new List<string?>();
        option.PropertyChanged += (_, e) => notifiedProperties.Add(e.PropertyName);

        option.IsSelected = false;

        Assert.Contains(
            nameof(SaveRecoveryOption.CanSelectForceOverwrite),
            notifiedProperties);
    }

    private static SaveRecoveryOption CreateOption(
        bool canRetry,
        bool canForceOverwrite)
    {
        return new SaveRecoveryOption(
            Guid.NewGuid(),
            "tvshow.nfo",
            "保存失败",
            canRetry,
            canForceOverwrite);
    }
}
