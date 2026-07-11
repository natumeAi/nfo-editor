using LiveNfoEditor.Core.Images;
using LiveNfoEditor.Core.Nfo;
using LiveNfoEditor.Core.Numbering;
using LiveNfoEditor.Core.Parsing;
using LiveNfoEditor.Core.Portability;
using LiveNfoEditor.Core.Saving;
using LiveNfoEditor.Core.Scanning;
using LiveNfoEditor.Core.Validation;
using LiveNfoEditor.Core.Workspace;
using LiveNfoEditor.Infrastructure.FileSystem;
using LiveNfoEditor.Infrastructure.Images;
using LiveNfoEditor.Infrastructure.Nfo;
using LiveNfoEditor.Infrastructure.Portability;
using Microsoft.Extensions.DependencyInjection;

namespace LiveNfoEditor.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddLiveNfoEditorInfrastructure(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddSingleton<IFilenameParser, EpisodeFilenameParser>();
        services.AddSingleton<IEpisodeNumberingService, EpisodeNumberingService>();
        services.AddSingleton<IMetadataValidationService, MetadataValidationService>();
        services.AddSingleton<IConcertFolderFileSystem, SystemConcertFolderFileSystem>();
        services.AddSingleton<IConcertFolderScanner, ConcertFolderScanner>();
        services.AddSingleton<IImageAssetService, ImageAssetService>();
        services.AddSingleton<IImageFileReadOperations, SystemImageFileReadOperations>();
        services.AddSingleton<IImageAssetScanner, ImageAssetScanner>();
        services.AddSingleton<IImageFileConflictDetector, ImageFileConflictDetector>();
        services.AddSingleton<IImageFileWriteOperations, SystemImageFileWriteOperations>();
        services.AddSingleton<IImageSaveRequestValidator, ImageSaveRequestValidator>();
        services.AddSingleton<IImageFileSaveService, ImageFileSaveService>();
        services.AddSingleton<IImageSavePlanService, ImageSavePlanService>();
        services.AddSingleton<INfoFileSystem, SystemNfoFileSystem>();
        services.AddSingleton<INfoFileMetadataProvider, SystemNfoFileMetadataProvider>();
        services.AddSingleton<INfoFileWriteOperations, SystemNfoFileWriteOperations>();
        services.AddSingleton<INfoDocumentService, NfoDocumentService>();
        services.AddSingleton<INfoSaveRequestValidator, NfoSaveRequestValidator>();
        services.AddSingleton<INfoFileConflictDetector, NfoFileConflictDetector>();
        services.AddSingleton<INfoFileSaveService, NfoFileSaveService>();
        services.AddSingleton<INfoRebuildService, NfoRebuildService>();
        services.AddSingleton<INfoSaveProblemMapper, NfoSaveProblemMapper>();
        services.AddSingleton<INfoSavePlanService, NfoSavePlanService>();
        services.AddSingleton<INfoSaveOrchestrator, NfoSaveOrchestrator>();
        services.AddSingleton<IConcertSavePlanService, ConcertSavePlanService>();
        services.AddSingleton<IConcertSaveOrchestrator, ConcertSaveOrchestrator>();
        services.AddSingleton<IConcertWorkspaceService, ConcertWorkspaceService>();
        services.AddSingleton<IApplicationPathProvider, ApplicationPathProvider>();
        services.AddSingleton<ILogPathRedactor, LogPathRedactor>();
        services.AddSingleton<IAppLogService, RollingAppLogService>();
        services.AddSingleton<IAppLogDirectoryService, AppLogDirectoryService>();
        services.AddSingleton<ISettingsService, PortableSettingsService>();
        services.AddSingleton<
            IRecentConcertDirectoryService,
            RecentConcertDirectoryService>();
        services.AddSingleton<IWindowPlacementNormalizer, WindowPlacementNormalizer>();

        return services;
    }
}
