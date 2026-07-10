using Microsoft.Extensions.DependencyInjection;

namespace LiveNfoEditor.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddLiveNfoEditorInfrastructure(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        return services;
    }
}
