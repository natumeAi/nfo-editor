using LiveNfoEditor.App.Dialogs;
using LiveNfoEditor.App.Lifecycle;
using LiveNfoEditor.App.SystemIntegration;
using LiveNfoEditor.App.ViewModels;
using LiveNfoEditor.App.Views;
using Microsoft.Extensions.DependencyInjection;

namespace LiveNfoEditor.App.Tests;

public sealed class ApplicationDependencyInjectionTests
{
    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Unit)]
    public void AddLiveNfoEditorApplicationReturnsSameCollection()
    {
        var services = new ServiceCollection();

        IServiceCollection result = services.AddLiveNfoEditorApplication();

        Assert.Same(services, result);
    }

    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Unit)]
    public void AddLiveNfoEditorApplicationRejectsNull()
    {
        IServiceCollection? services = null;

        Assert.Throws<ArgumentNullException>(
            () => services!.AddLiveNfoEditorApplication());
    }

    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Unit)]
    public void AddLiveNfoEditorApplicationRegistersAppServicesAsSingletons()
    {
        var services = new ServiceCollection();

        services.AddLiveNfoEditorApplication();

        AssertSingleton<IWindowsDirectoryProvider, SystemWindowsDirectoryProvider>(
            services);
        AssertSingleton<
            IExplorerSelectProcessLauncher,
            WindowsExplorerSelectProcessLauncher>(services);
        AssertSingleton<IFileRevealService, WindowsFileRevealService>(services);
        AssertSingleton<IMonitorWorkingAreaSource, WindowsMonitorWorkingAreaSource>(
            services);
        AssertSingleton<IWorkingAreaProvider, WindowsWorkingAreaProvider>(services);
        AssertSingleton<IImagePreviewSourceFactory, WpfImagePreviewSourceFactory>(
            services);
        AssertSingleton<IAppDialogService, WpfAppDialogService>(services);
        AssertSingleton<IWindowPlacementAdapter, WpfWindowPlacementAdapter>(services);
        AssertSingleton<
            IApplicationLifecycleService,
            WpfApplicationLifecycleService>(services);
        AssertSingleton<MainWindowViewModel, MainWindowViewModel>(services);
        AssertSingleton<MainWindow, MainWindow>(services);
    }

    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Integration)]
    public void ApplicationContainerBuildsAndResolvesNonWindowServices()
    {
        var services = new ServiceCollection();
        services.AddLiveNfoEditorApplication();

        using ServiceProvider provider = services.BuildServiceProvider(
            new ServiceProviderOptions
            {
                ValidateOnBuild = true,
                ValidateScopes = true,
            });

        Assert.IsType<SystemWindowsDirectoryProvider>(
            provider.GetRequiredService<IWindowsDirectoryProvider>());
        Assert.IsType<WindowsExplorerSelectProcessLauncher>(
            provider.GetRequiredService<IExplorerSelectProcessLauncher>());
        Assert.IsType<WindowsFileRevealService>(
            provider.GetRequiredService<IFileRevealService>());
        Assert.IsType<WindowsMonitorWorkingAreaSource>(
            provider.GetRequiredService<IMonitorWorkingAreaSource>());
        Assert.IsType<WindowsWorkingAreaProvider>(
            provider.GetRequiredService<IWorkingAreaProvider>());
        Assert.IsType<WpfImagePreviewSourceFactory>(
            provider.GetRequiredService<IImagePreviewSourceFactory>());
        Assert.IsType<WpfAppDialogService>(
            provider.GetRequiredService<IAppDialogService>());
        Assert.IsType<WpfWindowPlacementAdapter>(
            provider.GetRequiredService<IWindowPlacementAdapter>());
        Assert.IsType<WpfApplicationLifecycleService>(
            provider.GetRequiredService<IApplicationLifecycleService>());
        Assert.IsType<MainWindowViewModel>(
            provider.GetRequiredService<MainWindowViewModel>());
    }

    private static void AssertSingleton<TService, TImplementation>(
        ServiceCollection services)
    {
        ServiceDescriptor descriptor = Assert.Single(
            services,
            static descriptor => descriptor.ServiceType == typeof(TService));
        Assert.Equal(typeof(TImplementation), descriptor.ImplementationType);
        Assert.Equal(ServiceLifetime.Singleton, descriptor.Lifetime);
    }
}
