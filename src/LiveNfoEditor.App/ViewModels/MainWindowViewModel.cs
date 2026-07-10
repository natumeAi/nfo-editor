using CommunityToolkit.Mvvm.ComponentModel;
using LiveNfoEditor.App.Resources;

namespace LiveNfoEditor.App.ViewModels;

public sealed class MainWindowViewModel : ObservableObject
{
    public MainWindowViewModel()
    {
        WindowTitle = AppStrings.WindowTitle;
        ReadyMessage = AppStrings.ReadyMessage;
    }

    public string WindowTitle { get; }

    public string ReadyMessage { get; }
}
