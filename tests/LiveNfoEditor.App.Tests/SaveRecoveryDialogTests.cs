using System.Windows;
using System.Windows.Controls;
using LiveNfoEditor.App.Dialogs;
using LiveNfoEditor.App.Resources;

namespace LiveNfoEditor.App.Tests;

[Collection(WpfStaTestGroup.Name)]
[Trait(TestTraits.TestType, TestTraits.Integration)]
public sealed class SaveRecoveryDialogTests
{
    [Fact]
    public Task RetryButtonTracksWhetherAnyRetryableItemIsSelected()
    {
        return StaTestThread.RunAsync(() =>
        {
            var option = new SaveRecoveryOption(
                Guid.NewGuid(),
                "tvshow.nfo",
                "保存冲突",
                canRetry: true,
                canForceOverwrite: true);
            var dialog = new SaveRecoveryDialog([option]);
            dialog.Measure(new Size(760, 500));
            dialog.Arrange(new Rect(0, 0, 760, 500));
            dialog.UpdateLayout();
            Button retryButton = FindRetryButton(dialog)
                ?? throw new Xunit.Sdk.XunitException(
                    "The retry button was not found.");

            Assert.True(retryButton.IsEnabled);
            option.IsSelected = false;
            Assert.False(retryButton.IsEnabled);
            Assert.False(option.CanSelectForceOverwrite);
            option.IsSelected = true;
            Assert.True(retryButton.IsEnabled);
            Assert.True(option.CanSelectForceOverwrite);

            dialog.Close();
            return Task.CompletedTask;
        });
    }

    private static Button? FindRetryButton(DependencyObject parent)
    {
        foreach (object child in LogicalTreeHelper.GetChildren(parent))
        {
            if (child is Button button
                && string.Equals(
                    button.Content as string,
                    AppStrings.RetrySelected,
                    StringComparison.Ordinal))
            {
                return button;
            }

            if (child is DependencyObject dependencyObject)
            {
                Button? descendant = FindRetryButton(dependencyObject);
                if (descendant is not null)
                {
                    return descendant;
                }
            }
        }

        return null;
    }
}
