using System.Windows;

namespace LiveNfoEditor.App.Dialogs;

public partial class ConfirmationDialog : Window
{
    public ConfirmationDialog(string title, string message)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);

        InitializeComponent();
        Title = title;
        MessageTextBlock.Text = message;
    }

    private void Confirm_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }
}
