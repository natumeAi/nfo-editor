namespace LiveNfoEditor.Infrastructure.Portability;

internal interface IAppEnvironmentPaths
{
    string ApplicationBaseDirectory { get; }

    string TemporaryDirectory { get; }

    string UserProfileDirectory { get; }

    string WindowsDirectory { get; }
}
