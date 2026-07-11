using LiveNfoEditor.App.Dialogs;
using LiveNfoEditor.App.Lifecycle;
using LiveNfoEditor.App.SystemIntegration;
using LiveNfoEditor.App.ViewModels;
using LiveNfoEditor.App.Views;
using LiveNfoEditor.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace LiveNfoEditor.App;

public static class DependencyInjection
{
    public static IServiceCollection AddLiveNfoEditorApplication(
        this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddLiveNfoEditorInfrastructure();
        services.AddSingleton<IWindowsDirectoryProvider, SystemWindowsDirectoryProvider>();
        services.AddSingleton<
            IExplorerSelectProcessLauncher,
            WindowsExplorerSelectProcessLauncher>();
        services.AddSingleton<IFileRevealService, WindowsFileRevealService>();
        services.AddSingleton<IMonitorWorkingAreaSource, WindowsMonitorWorkingAreaSource>();
        services.AddSingleton<IWorkingAreaProvider, WindowsWorkingAreaProvider>();
        services.AddSingleton<
            IImagePreviewSourceFactory,
            WpfImagePreviewSourceFactory>();
        services.AddSingleton<IAppDialogService, WpfAppDialogService>();
        services.AddSingleton<IWindowPlacementAdapter, WpfWindowPlacementAdapter>();
        services.AddSingleton<
            IApplicationLifecycleService,
            WpfApplicationLifecycleService>();
        services.AddSingleton<MainWindowViewModel>();
        services.AddSingleton<MainWindow>();

        return services;
    }
}
