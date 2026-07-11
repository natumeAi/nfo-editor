using CommunityToolkit.Mvvm.ComponentModel;
namespace LiveNfoEditor.App.Dialogs;

public sealed class SaveRecoveryOption : ObservableObject
{
    private bool isSelected;
    private bool forceOverwrite;

    public SaveRecoveryOption(
        Guid itemId,
        string itemName,
        string statusText,
        bool canRetry,
        bool canForceOverwrite)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(itemName);
        ArgumentException.ThrowIfNullOrWhiteSpace(statusText);

        if (itemId == Guid.Empty)
        {
            throw new ArgumentException(
                "A save recovery option requires an item identity.",
                nameof(itemId));
        }

        ItemId = itemId;
        ItemName = itemName;
        StatusText = statusText;
        CanRetry = canRetry;
        CanForceOverwrite = canForceOverwrite;
        isSelected = canRetry;
    }

    public Guid ItemId { get; }

    public string ItemName { get; }

    public string StatusText { get; }

    public bool CanRetry { get; }

    public bool CanForceOverwrite { get; }

    public bool CanSelectForceOverwrite => CanForceOverwrite && IsSelected;

    public bool IsSelected
    {
        get => isSelected;
        set
        {
            if (SetProperty(ref isSelected, value))
            {
                OnPropertyChanged(nameof(CanSelectForceOverwrite));
                if (!value)
                {
                    ForceOverwrite = false;
                }
            }
        }
    }

    public bool ForceOverwrite
    {
        get => forceOverwrite;
        set => SetProperty(
            ref forceOverwrite,
            value && CanForceOverwrite && IsSelected);
    }
}
