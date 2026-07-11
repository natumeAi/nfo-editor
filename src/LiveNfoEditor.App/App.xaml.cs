using System.Globalization;
using System.Windows;
using LiveNfoEditor.App.Lifecycle;
using LiveNfoEditor.App.Resources;
using LiveNfoEditor.App.ViewModels;
using LiveNfoEditor.App.Views;
using LiveNfoEditor.Core.Portability;
using Microsoft.Extensions.DependencyInjection;

namespace LiveNfoEditor.App;

public partial class App : Application
{
    private ServiceProvider? serviceProvider;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.GetCultureInfo("zh-CN");
        CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.GetCultureInfo("zh-CN");

        var services = new ServiceCollection();
        services.AddLiveNfoEditorApplication();
        serviceProvider = services.BuildServiceProvider(
            new ServiceProviderOptions
            {
                ValidateOnBuild = true,
                ValidateScopes = true,
            });

        MainWindow window = serviceProvider.GetRequiredService<MainWindow>();
        MainWindowViewModel viewModel =
            serviceProvider.GetRequiredService<MainWindowViewModel>();
        MainWindow = window;
        window.Show();
        await Dispatcher.InvokeAsync(
            static () => { },
            System.Windows.Threading.DispatcherPriority.ApplicationIdle);

        IApplicationLifecycleService lifecycle =
            serviceProvider.GetRequiredService<IApplicationLifecycleService>();
        ApplicationStartupState startup = await lifecycle.LoadAsync(
            CancellationToken.None);
        ApplyStartupStatus(viewModel, startup);

        if (startup.RecentDirectoryStatus == RecentConcertDirectoryStatus.Available
            && startup.RecentConcertDirectory is not null)
        {
            await viewModel.InitializeAsync(
                startup.RecentConcertDirectory,
                CancellationToken.None);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        serviceProvider?.Dispose();
        base.OnExit(e);
    }

    private static void ApplyStartupStatus(
        MainWindowViewModel viewModel,
        ApplicationStartupState startup)
    {
        (string Message, StatusPresentationKind Kind)? status = startup.Status switch
        {
            ApplicationStartupStatus.UsingDefaultSettings =>
                (AppStrings.SettingsUsingDefaults, StatusPresentationKind.Warning),
            ApplicationStartupStatus.NoWorkingArea =>
                (AppStrings.WorkingAreaUnavailable, StatusPresentationKind.Warning),
            ApplicationStartupStatus.WindowPlacementFailed =>
                (AppStrings.WindowPlacementFailed, StatusPresentationKind.Warning),
            ApplicationStartupStatus.Failed =>
                (AppStrings.SettingsLoadFailed, StatusPresentationKind.Warning),
            _ => null,
        };
        if (status.HasValue)
        {
            viewModel.ShowStartupStatus(status.Value.Message, status.Value.Kind);
        }

        if (startup.RecentDirectoryStatus is
            RecentConcertDirectoryStatus.Missing or
            RecentConcertDirectoryStatus.Inaccessible)
        {
            viewModel.ShowStartupStatus(
                AppStrings.RecentDirectoryUnavailable,
                StatusPresentationKind.Warning);
        }
    }
}
