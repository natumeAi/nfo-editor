using System.ComponentModel;
using System.Windows;

namespace LiveNfoEditor.App.Dialogs;

public partial class SaveRecoveryDialog : Window
{
    private readonly IReadOnlyList<SaveRecoveryOption> options;

    public SaveRecoveryDialog(IReadOnlyList<SaveRecoveryOption> options)
    {
        ArgumentNullException.ThrowIfNull(options);
        this.options = options;
        InitializeComponent();
        DataContext = options;
        foreach (SaveRecoveryOption option in options)
        {
            option.PropertyChanged += Option_PropertyChanged;
        }

        Closed += Dialog_Closed;
        UpdateRetryButtonState();
    }

    public SaveRecoverySelection? Selection { get; private set; }

    private void Retry_Click(object sender, RoutedEventArgs e)
    {
        SaveRecoveryOption[] selected = options
            .Where(static option => option.CanRetry && option.IsSelected)
            .ToArray();
        if (selected.Length == 0)
        {
            return;
        }

        Selection = new SaveRecoverySelection(
            selected.Select(static option => option.ItemId),
            selected
                .Where(static option => option.ForceOverwrite)
                .Select(static option => option.ItemId));
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }

    private void Option_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SaveRecoveryOption.IsSelected))
        {
            UpdateRetryButtonState();
        }
    }

    private void Dialog_Closed(object? sender, EventArgs e)
    {
        foreach (SaveRecoveryOption option in options)
        {
            option.PropertyChanged -= Option_PropertyChanged;
        }
    }

    private void UpdateRetryButtonState()
    {
        RetryButton.IsEnabled = options.Any(
            static option => option.CanRetry && option.IsSelected);
    }
}
