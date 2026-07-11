using LiveNfoEditor.Core.Portability;

namespace LiveNfoEditor.Infrastructure.Portability;

public sealed class ApplicationPathProvider : IApplicationPathProvider
{
    private readonly IAppEnvironmentPaths environmentPaths;

    public ApplicationPathProvider()
        : this(new SystemAppEnvironmentPaths())
    {
    }

    internal ApplicationPathProvider(IAppEnvironmentPaths environmentPaths)
    {
        ArgumentNullException.ThrowIfNull(environmentPaths);
        this.environmentPaths = environmentPaths;
    }

    public PortableDataPaths GetPaths()
    {
        return PortableDataPaths.Create(
            environmentPaths.ApplicationBaseDirectory);
    }
}
