using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LiveNfoEditor.App.Resources;
using LiveNfoEditor.Core.Models;
using LiveNfoEditor.Core.Workspace;

namespace LiveNfoEditor.App.ViewModels;

public sealed class DayGroupViewModel : ObservableObject
{
    private static readonly CompositeFormat DayHeaderFormat =
        CompositeFormat.Parse(AppStrings.DayHeaderFormat);
    private readonly MainWindowViewModel owner;
    private readonly WorkspaceDayGroup group;
    private bool isRefreshing;
    private bool isSynchronizingSelection;
    private DateTime? selectedDate;
    private EpisodeItemViewModel? selectedEpisode;

    internal DayGroupViewModel(
        MainWindowViewModel owner,
        WorkspaceDayGroup group,
        IReadOnlyList<EpisodeItemViewModel> episodes)
    {
        this.owner = owner ?? throw new ArgumentNullException(nameof(owner));
        this.group = group ?? throw new ArgumentNullException(nameof(group));
        Episodes = episodes ?? throw new ArgumentNullException(nameof(episodes));
        selectedDate = ToDateTime(group.CurrentValue);
        ClearDateCommand = new RelayCommand(
            ClearDate,
            () => owner.CanEditWorkspace);
        ResetDateCommand = new RelayCommand(
            ResetDate,
            () => owner.CanEditWorkspace && group.IsDirty);
    }

    public Guid Id => group.Id;

    public string Header => string.Format(
        System.Globalization.CultureInfo.CurrentCulture,
        DayHeaderFormat,
        group.DayNumber);

    public IReadOnlyList<EpisodeItemViewModel> Episodes { get; }

    public EpisodeItemViewModel? SelectedEpisode
    {
        get => selectedEpisode;
        set
        {
            if (SetProperty(ref selectedEpisode, value) && !isSynchronizingSelection)
            {
                owner.SelectEpisode(value);
            }
        }
    }

    public DateTime? SelectedDate
    {
        get => selectedDate;
        set
        {
            if (!SetProperty(ref selectedDate, value) || isRefreshing)
            {
                return;
            }

            owner.SetDayAiredDate(
                group.Id,
                value.HasValue ? DateOnly.FromDateTime(value.Value) : null);
            OnPropertyChanged(nameof(IsMixed));
            OnPropertyChanged(nameof(DateStatusText));
            ResetDateCommand.NotifyCanExecuteChanged();
        }
    }

    public bool IsMixed => group.CurrentValueKind == DayDateValueKind.Mixed;

    public string DateStatusText => IsMixed
        ? AppStrings.MixedDate
        : string.Empty;

    public IRelayCommand ClearDateCommand { get; }

    public IRelayCommand ResetDateCommand { get; }

    internal void Refresh()
    {
        isRefreshing = true;
        try
        {
            selectedDate = ToDateTime(group.CurrentValue);
            OnPropertyChanged(nameof(SelectedDate));
            OnPropertyChanged(nameof(IsMixed));
            OnPropertyChanged(nameof(DateStatusText));
            foreach (EpisodeItemViewModel episode in Episodes)
            {
                episode.Refresh();
            }
        }
        finally
        {
            isRefreshing = false;
        }

        ClearDateCommand.NotifyCanExecuteChanged();
        ResetDateCommand.NotifyCanExecuteChanged();
    }

    internal void SynchronizeSelection(EpisodeItemViewModel? episode)
    {
        isSynchronizingSelection = true;
        try
        {
            SelectedEpisode = episode is not null && Episodes.Contains(episode)
                ? episode
                : null;
        }
        finally
        {
            isSynchronizingSelection = false;
        }
    }

    private void ResetDate()
    {
        owner.ResetDayAiredDate(group.Id);
        Refresh();
    }

    private void ClearDate()
    {
        owner.SetDayAiredDate(group.Id, airedDate: null);
        Refresh();
    }

    private static DateTime? ToDateTime(DateOnly? date)
    {
        return date?.ToDateTime(TimeOnly.MinValue);
    }
}
