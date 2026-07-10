using LiveNfoEditor.Core.Parsing;
using LiveNfoEditor.Core.Scanning;
using LiveNfoEditor.Infrastructure;
using LiveNfoEditor.Infrastructure.FileSystem;
using Microsoft.Extensions.DependencyInjection;

namespace LiveNfoEditor.Infrastructure.Tests;

public sealed class DependencyInjectionTests
{
    [Fact]
    public void AddLiveNfoEditorInfrastructureReturnsTheSameCollection()
    {
        var services = new ServiceCollection();

        IServiceCollection result = services.AddLiveNfoEditorInfrastructure();

        Assert.Same(services, result);
    }

    [Fact]
    public void AddLiveNfoEditorInfrastructureRejectsNull()
    {
        IServiceCollection? services = null;

        Assert.Throws<ArgumentNullException>(
            () => services!.AddLiveNfoEditorInfrastructure());
    }

    [Fact]
    public void AddLiveNfoEditorInfrastructureRegistersOnlyCompletedScanServices()
    {
        var services = new ServiceCollection();

        services.AddLiveNfoEditorInfrastructure();

        AssertService<IFilenameParser, EpisodeFilenameParser>(services);
        AssertService<IConcertFolderFileSystem, SystemConcertFolderFileSystem>(services);
        AssertService<IConcertFolderScanner, ConcertFolderScanner>(services);
        Assert.Equal(3, services.Count);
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
