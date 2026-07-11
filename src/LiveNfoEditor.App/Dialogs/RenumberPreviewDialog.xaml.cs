using System.Windows;

namespace LiveNfoEditor.App.Dialogs;

public partial class RenumberPreviewDialog : Window
{
    public RenumberPreviewDialog(IReadOnlyList<RenumberPreviewRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        InitializeComponent();
        DataContext = rows;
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
