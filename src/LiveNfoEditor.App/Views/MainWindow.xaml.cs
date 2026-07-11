using System.ComponentModel;
using System.Windows;
using System.Windows.Media;
using LiveNfoEditor.App.Dialogs;
using LiveNfoEditor.App.Lifecycle;
using LiveNfoEditor.App.Resources;
using LiveNfoEditor.App.ViewModels;

namespace LiveNfoEditor.App.Views;

public partial class MainWindow : Window
{
    private readonly MainWindowViewModel viewModel;
    private readonly IApplicationLifecycleService lifecycleService;
    private readonly IAppDialogService dialogService;
    private bool closeApproved;
    private bool closeCheckInProgress;

    public MainWindow(
        MainWindowViewModel viewModel,
        IApplicationLifecycleService lifecycleService,
        IAppDialogService dialogService)
    {
        this.viewModel = viewModel
            ?? throw new ArgumentNullException(nameof(viewModel));
        this.lifecycleService = lifecycleService
            ?? throw new ArgumentNullException(nameof(lifecycleService));
        this.dialogService = dialogService
            ?? throw new ArgumentNullException(nameof(dialogService));
        InitializeComponent();
        DataContext = viewModel;
    }

    private async void Window_Closing(object? sender, CancelEventArgs e)
    {
        if (closeApproved)
        {
            return;
        }

        e.Cancel = true;
        if (closeCheckInProgress)
        {
            return;
        }

        closeCheckInProgress = true;
        try
        {
            if (!await viewModel.CanCloseAsync())
            {
                return;
            }

            ApplicationLifecycleSaveResult result =
                await lifecycleService.SaveAsync(
                    viewModel.Workspace?.ConcertDirectory,
                    CancellationToken.None);
            string? warning = UiText.FormatLifecycleSaveWarning(result);
            if (warning is not null)
            {
                dialogService.ShowMessage(
                    warning,
                    AppMessageKind.Warning);
            }

            closeApproved = true;
            _ = Dispatcher.BeginInvoke(Close);
        }
        finally
        {
            closeCheckInProgress = false;
        }
    }

    private void Window_DpiChanged(object sender, DpiChangedEventArgs e)
    {
        InvalidateVisual();
    }
}
