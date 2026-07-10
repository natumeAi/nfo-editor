using LiveNfoEditor.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace LiveNfoEditor.Infrastructure.Tests;

public sealed class DependencyInjectionTests
{
    [Fact]
    public void AddLiveNfoEditorInfrastructureReturnsTheSameCollection()
    {
        IServiceCollection services = new ServiceCollection();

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
}
