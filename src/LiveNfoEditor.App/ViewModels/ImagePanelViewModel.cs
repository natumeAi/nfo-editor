using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LiveNfoEditor.App.Resources;
using LiveNfoEditor.Core.Images;
using LiveNfoEditor.Core.Workspace;

namespace LiveNfoEditor.App.ViewModels;

public sealed class ImagePanelViewModel : ObservableObject
{
    private readonly MainWindowViewModel owner;
    private readonly ImageAssetPurpose purpose;
    private BitmapSource? previewSource;
    private string statusText;

    internal ImagePanelViewModel(
        MainWindowViewModel owner,
        ImageAssetPurpose purpose)
    {
        this.owner = owner ?? throw new ArgumentNullException(nameof(owner));
        this.purpose = purpose;
        statusText = AppStrings.NoImage;
        SelectCommand = new AsyncRelayCommand(
            () => owner.SelectImageAsync(purpose),
            () => owner.CanEditWorkspace);
        DeleteCommand = new RelayCommand(
            () => owner.DeleteImage(purpose),
            () => owner.CanEditWorkspace && CanDelete);
        KeepCommand = new AsyncRelayCommand(
            () => owner.KeepImageAsync(purpose),
            () => owner.CanEditWorkspace && IsDirty);
    }

    public ImageAssetPurpose Purpose => purpose;

    public string Heading => purpose == ImageAssetPurpose.Poster
        ? AppStrings.Poster
        : AppStrings.Fanart;

    public BitmapSource? PreviewSource
    {
        get => previewSource;
        internal set
        {
            if (SetProperty(ref previewSource, value))
            {
                OnPropertyChanged(nameof(HasPreview));
            }
        }
    }

    public bool HasPreview => PreviewSource is not null;

    public string StatusText
    {
        get => statusText;
        internal set => SetProperty(ref statusText, value);
    }

    public bool HasImage
    {
        get
        {
            WorkspaceImage? image = GetWorkspaceImage();
            return image is not null
                && (image.CurrentAssets.Count > 0
                    || image.IntentKind == ImageEditIntentKind.Replace);
        }
    }

    public bool CanDelete => GetWorkspaceImage()?.CurrentAssets.Count > 0;

    public bool IsDirty => GetWorkspaceImage()?.IsDirty == true;

    public IAsyncRelayCommand SelectCommand { get; }

    public IRelayCommand DeleteCommand { get; }

    public IAsyncRelayCommand KeepCommand { get; }

    internal void RefreshCommands()
    {
        OnPropertyChanged(nameof(HasImage));
        OnPropertyChanged(nameof(CanDelete));
        OnPropertyChanged(nameof(IsDirty));
        SelectCommand.NotifyCanExecuteChanged();
        DeleteCommand.NotifyCanExecuteChanged();
        KeepCommand.NotifyCanExecuteChanged();
    }

    private WorkspaceImage? GetWorkspaceImage()
    {
        ConcertWorkspace? workspace = owner.Workspace;
        if (workspace is null)
        {
            return null;
        }

        return purpose == ImageAssetPurpose.Poster
            ? workspace.Poster
            : workspace.Fanart;
    }
}
