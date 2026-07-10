using System.Windows;
using LiveNfoEditor.App.ViewModels;

namespace LiveNfoEditor.App.Views;

public partial class MainWindow : Window
{
    public MainWindow(MainWindowViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
