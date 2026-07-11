using LiveNfoEditor.Core.Images;
using LiveNfoEditor.Core.Nfo;
using LiveNfoEditor.Core.Numbering;
using LiveNfoEditor.Core.Parsing;
using LiveNfoEditor.Core.Portability;
using LiveNfoEditor.Core.Saving;
using LiveNfoEditor.Core.Scanning;
using LiveNfoEditor.Core.Validation;
using LiveNfoEditor.Core.Workspace;
using LiveNfoEditor.Infrastructure;
using LiveNfoEditor.Infrastructure.FileSystem;
using LiveNfoEditor.Infrastructure.Images;
using LiveNfoEditor.Infrastructure.Nfo;
using LiveNfoEditor.Infrastructure.Portability;
using Microsoft.Extensions.DependencyInjection;

namespace LiveNfoEditor.Infrastructure.Tests;

public sealed class DependencyInjectionTests
{
    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Unit)]
    public void AddLiveNfoEditorInfrastructureReturnsTheSameCollection()
    {
        var services = new ServiceCollection();

        IServiceCollection result = services.AddLiveNfoEditorInfrastructure();

        Assert.Same(services, result);
    }

    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Unit)]
    public void AddLiveNfoEditorInfrastructureRejectsNull()
    {
        IServiceCollection? services = null;

        Assert.Throws<ArgumentNullException>(
            () => services!.AddLiveNfoEditorInfrastructure());
    }

    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Unit)]
    public void AddLiveNfoEditorInfrastructureRegistersCompletedServices()
    {
        var services = new ServiceCollection();

        services.AddLiveNfoEditorInfrastructure();

        AssertService<IFilenameParser, EpisodeFilenameParser>(services);
        AssertService<IEpisodeNumberingService, EpisodeNumberingService>(services);
        AssertService<IMetadataValidationService, MetadataValidationService>(services);
        AssertService<IConcertFolderFileSystem, SystemConcertFolderFileSystem>(services);
        AssertService<IConcertFolderScanner, ConcertFolderScanner>(services);
        AssertService<IImageAssetService, ImageAssetService>(services);
        AssertService<IImageFileReadOperations, SystemImageFileReadOperations>(services);
        AssertService<IImageAssetScanner, ImageAssetScanner>(services);
        AssertService<IImageFileConflictDetector, ImageFileConflictDetector>(services);
        AssertService<IImageFileWriteOperations, SystemImageFileWriteOperations>(services);
        AssertService<IImageSaveRequestValidator, ImageSaveRequestValidator>(services);
        AssertService<IImageFileSaveService, ImageFileSaveService>(services);
        AssertService<IImageSavePlanService, ImageSavePlanService>(services);
        AssertService<INfoFileSystem, SystemNfoFileSystem>(services);
        AssertService<INfoFileMetadataProvider, SystemNfoFileMetadataProvider>(services);
        AssertService<INfoFileWriteOperations, SystemNfoFileWriteOperations>(services);
        AssertService<INfoDocumentService, NfoDocumentService>(services);
        AssertService<INfoSaveRequestValidator, NfoSaveRequestValidator>(services);
        AssertService<INfoFileConflictDetector, NfoFileConflictDetector>(services);
        AssertService<INfoFileSaveService, NfoFileSaveService>(services);
        AssertService<INfoRebuildService, NfoRebuildService>(services);
        AssertService<INfoSaveProblemMapper, NfoSaveProblemMapper>(services);
        AssertService<INfoSavePlanService, NfoSavePlanService>(services);
        AssertService<INfoSaveOrchestrator, NfoSaveOrchestrator>(services);
        AssertService<IConcertSavePlanService, ConcertSavePlanService>(services);
        AssertService<IConcertSaveOrchestrator, ConcertSaveOrchestrator>(services);
        AssertService<IConcertWorkspaceService, ConcertWorkspaceService>(services);
        AssertService<IApplicationPathProvider, ApplicationPathProvider>(services);
        AssertService<ILogPathRedactor, LogPathRedactor>(services);
        AssertService<IAppLogService, RollingAppLogService>(services);
        AssertService<IAppLogDirectoryService, AppLogDirectoryService>(services);
        AssertService<ISettingsService, PortableSettingsService>(services);
        AssertService<
            IRecentConcertDirectoryService,
            RecentConcertDirectoryService>(services);
        AssertService<IWindowPlacementNormalizer, WindowPlacementNormalizer>(services);
        Assert.Equal(34, services.Count);
    }

    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Integration)]
    public void AddLiveNfoEditorInfrastructureBuildsAndResolvesCompletedServices()
    {
        var services = new ServiceCollection();
        services.AddLiveNfoEditorInfrastructure();

        using ServiceProvider provider = services.BuildServiceProvider(
            new ServiceProviderOptions
            {
                ValidateOnBuild = true,
                ValidateScopes = true,
            });

        Assert.IsType<NfoDocumentService>(provider.GetRequiredService<INfoDocumentService>());
        Assert.IsType<ImageAssetService>(
            provider.GetRequiredService<IImageAssetService>());
        Assert.IsType<ImageAssetScanner>(
            provider.GetRequiredService<IImageAssetScanner>());
        Assert.IsType<ImageFileConflictDetector>(
            provider.GetRequiredService<IImageFileConflictDetector>());
        Assert.IsType<ImageSaveRequestValidator>(
            provider.GetRequiredService<IImageSaveRequestValidator>());
        Assert.IsType<ImageFileSaveService>(
            provider.GetRequiredService<IImageFileSaveService>());
        Assert.IsType<ImageSavePlanService>(
            provider.GetRequiredService<IImageSavePlanService>());
        Assert.IsType<NfoFileConflictDetector>(
            provider.GetRequiredService<INfoFileConflictDetector>());
        Assert.IsType<NfoFileSaveService>(
            provider.GetRequiredService<INfoFileSaveService>());
        Assert.IsType<NfoRebuildService>(provider.GetRequiredService<INfoRebuildService>());
        Assert.IsType<NfoSaveRequestValidator>(
            provider.GetRequiredService<INfoSaveRequestValidator>());
        Assert.IsType<NfoSaveProblemMapper>(
            provider.GetRequiredService<INfoSaveProblemMapper>());
        Assert.IsType<NfoSavePlanService>(
            provider.GetRequiredService<INfoSavePlanService>());
        Assert.IsType<NfoSaveOrchestrator>(
            provider.GetRequiredService<INfoSaveOrchestrator>());
        Assert.IsType<ConcertSavePlanService>(
            provider.GetRequiredService<IConcertSavePlanService>());
        Assert.IsType<ConcertSaveOrchestrator>(
            provider.GetRequiredService<IConcertSaveOrchestrator>());
        Assert.IsType<ConcertWorkspaceService>(
            provider.GetRequiredService<IConcertWorkspaceService>());
        Assert.IsType<ApplicationPathProvider>(
            provider.GetRequiredService<IApplicationPathProvider>());
        Assert.IsType<LogPathRedactor>(
            provider.GetRequiredService<ILogPathRedactor>());
        Assert.IsType<RollingAppLogService>(
            provider.GetRequiredService<IAppLogService>());
        Assert.IsType<AppLogDirectoryService>(
            provider.GetRequiredService<IAppLogDirectoryService>());
        Assert.IsType<PortableSettingsService>(
            provider.GetRequiredService<ISettingsService>());
        Assert.IsType<RecentConcertDirectoryService>(
            provider.GetRequiredService<IRecentConcertDirectoryService>());
        Assert.IsType<WindowPlacementNormalizer>(
            provider.GetRequiredService<IWindowPlacementNormalizer>());

        Assert.All(
            services.Select(static descriptor => descriptor.ServiceType).Distinct(),
            serviceType => Assert.NotNull(provider.GetRequiredService(serviceType)));
    }

    private static void AssertService<TService, TImplementation>(
        ServiceCollection services)
    {
        ServiceDescriptor descriptor = Assert.Single(
            services,
            static descriptor => descriptor.ServiceType == typeof(TService));
        Assert.Equal(typeof(TImplementation), descriptor.ImplementationType);
        Assert.Equal(ServiceLifetime.Singleton, descriptor.Lifetime);
    }
}
