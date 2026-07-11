using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LiveNfoEditor.App.Resources;
using LiveNfoEditor.Core.Nfo;
using LiveNfoEditor.Core.Workspace;

namespace LiveNfoEditor.App.ViewModels;

public sealed class EpisodeItemViewModel : ObservableObject
{
    private readonly MainWindowViewModel owner;
    private readonly WorkspaceEpisode episode;
    private string title;
    private string plot;
    private DateTime? airedDate;

    internal EpisodeItemViewModel(
        MainWindowViewModel owner,
        WorkspaceEpisode episode)
    {
        this.owner = owner ?? throw new ArgumentNullException(nameof(owner));
        this.episode = episode ?? throw new ArgumentNullException(nameof(episode));
        title = episode.Title;
        plot = episode.Plot ?? string.Empty;
        airedDate = ToDateTime(episode.AiredDate);
        LocateNfoCommand = new AsyncRelayCommand(
            () => owner.LocateNfoAsync(episode.NfoFilePath),
            () => owner.CanUseWorkspaceCommands && CanLocateNfo);
        RebuildNfoCommand = new RelayCommand(
            () => owner.RequestNfoRebuild(
                episode.Id,
                Path.GetFileName(episode.NfoFilePath)),
            () => CanRebuild && owner.CanEditWorkspace);
    }

    public Guid Id => episode.Id;

    public string VideoFileName => episode.MediaFileName;

    public string Title
    {
        get => title;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            if (SetProperty(ref title, value))
            {
                owner.SetEpisodeTitle(episode.Id, value);
            }
        }
    }

    public int? SeasonNumber => episode.SeasonNumber;

    public string Plot
    {
        get => plot;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            if (SetProperty(ref plot, value))
            {
                owner.SetEpisodePlot(episode.Id, string.IsNullOrEmpty(value) ? null : value);
            }
        }
    }

    public int? EpisodeNumber => episode.EpisodeNumber;

    public string SeasonEpisodeText => UiText.FormatSeasonEpisode(
        episode.SeasonNumber,
        episode.EpisodeNumber);

    public bool IsUngrouped => !episode.IsGrouped;

    public DateTime? AiredDate
    {
        get => airedDate;
        set
        {
            if (!IsUngrouped || !SetProperty(ref airedDate, value))
            {
                return;
            }

            owner.SetUngroupedEpisodeAiredDate(
                episode.Id,
                value.HasValue ? DateOnly.FromDateTime(value.Value) : null);
        }
    }

    public string NfoStatusText => episode.IsRebuildRequested
        ? AppStrings.NfoPendingRebuild
        : UiText.FormatNfoStatus(episode.LoadStatus);

    public bool CanLocateNfo => episode.LoadStatus != NfoDocumentLoadStatus.Missing;

    public string ItemStatusText
    {
        get
        {
            string issueText = owner.GetEpisodeIssueText(episode.MediaFileName);
            return string.IsNullOrEmpty(issueText)
                ? NfoStatusText
                : string.Concat(NfoStatusText, " · ", issueText);
        }
    }

    public bool HasNfoProblem => episode.LoadStatus is not (
        NfoDocumentLoadStatus.Valid or NfoDocumentLoadStatus.Missing);

    public bool CanRebuild => !episode.IsRebuildRequested
        && episode.LoadStatus is
            NfoDocumentLoadStatus.MalformedXml or
            NfoDocumentLoadStatus.UnexpectedRootElement or
            NfoDocumentLoadStatus.NamespaceNotSupported or
            NfoDocumentLoadStatus.UnsupportedEncoding;

    public IAsyncRelayCommand LocateNfoCommand { get; }

    public IRelayCommand RebuildNfoCommand { get; }

    internal WorkspaceEpisode Model => episode;

    internal void Refresh()
    {
        title = episode.Title;
        plot = episode.Plot ?? string.Empty;
        airedDate = ToDateTime(episode.AiredDate);
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(Plot));
        OnPropertyChanged(nameof(SeasonNumber));
        OnPropertyChanged(nameof(EpisodeNumber));
        OnPropertyChanged(nameof(SeasonEpisodeText));
        OnPropertyChanged(nameof(AiredDate));
        OnPropertyChanged(nameof(NfoStatusText));
        OnPropertyChanged(nameof(CanLocateNfo));
        OnPropertyChanged(nameof(ItemStatusText));
        OnPropertyChanged(nameof(HasNfoProblem));
        OnPropertyChanged(nameof(CanRebuild));
        LocateNfoCommand.NotifyCanExecuteChanged();
        RebuildNfoCommand.NotifyCanExecuteChanged();
    }

    private static DateTime? ToDateTime(DateOnly? date)
    {
        return date?.ToDateTime(TimeOnly.MinValue);
    }
}
