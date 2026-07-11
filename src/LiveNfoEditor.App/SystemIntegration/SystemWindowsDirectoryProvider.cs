namespace LiveNfoEditor.App.SystemIntegration;

public sealed class SystemWindowsDirectoryProvider : IWindowsDirectoryProvider
{
    public string WindowsDirectory => Environment.GetFolderPath(
        Environment.SpecialFolder.Windows,
        Environment.SpecialFolderOption.DoNotVerify);
}
