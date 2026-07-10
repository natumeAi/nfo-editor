using LiveNfoEditor.Core.Nfo;
using LiveNfoEditor.Core.Parsing;
using LiveNfoEditor.Core.Scanning;
using LiveNfoEditor.Infrastructure.FileSystem;
using LiveNfoEditor.Infrastructure.Nfo;
using Microsoft.Extensions.DependencyInjection;

namespace LiveNfoEditor.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddLiveNfoEditorInfrastructure(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddSingleton<IFilenameParser, EpisodeFilenameParser>();
        services.AddSingleton<IConcertFolderFileSystem, SystemConcertFolderFileSystem>();
        services.AddSingleton<IConcertFolderScanner, ConcertFolderScanner>();
        services.AddSingleton<INfoFileSystem, SystemNfoFileSystem>();
        services.AddSingleton<INfoDocumentService, NfoDocumentService>();

        return services;
    }
}
