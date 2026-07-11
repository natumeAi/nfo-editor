namespace LiveNfoEditor.Infrastructure.Portability;

internal sealed class SystemAppEnvironmentPaths : IAppEnvironmentPaths
{
    public string ApplicationBaseDirectory => AppContext.BaseDirectory;

    public string TemporaryDirectory => Path.GetTempPath();

    public string UserProfileDirectory => Environment.GetFolderPath(
        Environment.SpecialFolder.UserProfile,
        Environment.SpecialFolderOption.DoNotVerify);

    public string WindowsDirectory => Environment.GetFolderPath(
        Environment.SpecialFolder.Windows,
        Environment.SpecialFolderOption.DoNotVerify);
}
