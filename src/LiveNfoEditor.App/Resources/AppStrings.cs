using System.Globalization;
using System.Resources;

namespace LiveNfoEditor.App.Resources;

public static class AppStrings
{
    private static readonly ResourceManager ResourceManager =
        new("LiveNfoEditor.App.Resources.Strings", typeof(AppStrings).Assembly);

    public static string WindowTitle => GetRequiredString(nameof(WindowTitle));

    public static string ReadyMessage => GetRequiredString(nameof(ReadyMessage));

    public static string OpenFolder => GetRequiredString(nameof(OpenFolder));

    public static string Reload => GetRequiredString(nameof(Reload));

    public static string Save => GetRequiredString(nameof(Save));

    public static string Cancel => GetRequiredString(nameof(Cancel));

    public static string Confirm => GetRequiredString(nameof(Confirm));

    public static string Retry => GetRequiredString(nameof(Retry));

    public static string RetrySelected => GetRequiredString(nameof(RetrySelected));

    public static string ForceOverwrite => GetRequiredString(nameof(ForceOverwrite));

    public static string SaveItem => GetRequiredString(nameof(SaveItem));

    public static string ItemStatus => GetRequiredString(nameof(ItemStatus));

    public static string VideoFileName => GetRequiredString(nameof(VideoFileName));

    public static string CurrentNumber => GetRequiredString(nameof(CurrentNumber));

    public static string ProposedNumber => GetRequiredString(nameof(ProposedNumber));

    public static string RenumberPreviewTitle =>
        GetRequiredString(nameof(RenumberPreviewTitle));

    public static string RenumberPreviewMessage =>
        GetRequiredString(nameof(RenumberPreviewMessage));

    public static string SaveRecoveryTitle =>
        GetRequiredString(nameof(SaveRecoveryTitle));

    public static string SaveRecoveryInstruction =>
        GetRequiredString(nameof(SaveRecoveryInstruction));

    public static string SelectConcertDirectoryTitle =>
        GetRequiredString(nameof(SelectConcertDirectoryTitle));

    public static string SelectPosterTitle =>
        GetRequiredString(nameof(SelectPosterTitle));

    public static string SelectFanartTitle =>
        GetRequiredString(nameof(SelectFanartTitle));

    public static string ImageFileFilter =>
        GetRequiredString(nameof(ImageFileFilter));

    public static string UnsavedChangesTitle =>
        GetRequiredString(nameof(UnsavedChangesTitle));

    public static string UnsavedChangesMessage =>
        GetRequiredString(nameof(UnsavedChangesMessage));

    public static string RequiredReloadTitle =>
        GetRequiredString(nameof(RequiredReloadTitle));

    public static string RequiredReloadDiscardMessage =>
        GetRequiredString(nameof(RequiredReloadDiscardMessage));

    public static string Discard => GetRequiredString(nameof(Discard));

    public static string DeleteImageTitle =>
        GetRequiredString(nameof(DeleteImageTitle));

    public static string DeletePosterMessage =>
        GetRequiredString(nameof(DeletePosterMessage));

    public static string DeleteFanartMessage =>
        GetRequiredString(nameof(DeleteFanartMessage));

    public static string RebuildNfoTitle =>
        GetRequiredString(nameof(RebuildNfoTitle));

    public static string RebuildNfoMessageFormat =>
        GetRequiredString(nameof(RebuildNfoMessageFormat));

    public static string ForceOverwriteTitle =>
        GetRequiredString(nameof(ForceOverwriteTitle));

    public static string ForceOverwriteMessageFormat =>
        GetRequiredString(nameof(ForceOverwriteMessageFormat));

    public static string InformationTitle =>
        GetRequiredString(nameof(InformationTitle));

    public static string WarningTitle =>
        GetRequiredString(nameof(WarningTitle));

    public static string ErrorTitle =>
        GetRequiredString(nameof(ErrorTitle));

    public static string NumberNotSet =>
        GetRequiredString(nameof(NumberNotSet));

    public static string EpisodeNumberFormat =>
        GetRequiredString(nameof(EpisodeNumberFormat));

    public static string DayHeaderFormat =>
        GetRequiredString(nameof(DayHeaderFormat));

    public static string DirectoryLoadedFormat =>
        GetRequiredString(nameof(DirectoryLoadedFormat));

    public static string EpisodeInformation =>
        GetRequiredString(nameof(EpisodeInformation));

    public static string Poster => GetRequiredString(nameof(Poster));

    public static string Fanart => GetRequiredString(nameof(Fanart));

    public static string ImagePartialRequiresReload =>
        GetRequiredString(nameof(ImagePartialRequiresReload));

    public static string ImagePartialReloaded =>
        GetRequiredString(nameof(ImagePartialReloaded));

    public static string ImagePartialReloadFailed =>
        GetRequiredString(nameof(ImagePartialReloadFailed));

    public static string ImagePendingDeletion =>
        GetRequiredString(nameof(ImagePendingDeletion));

    public static string ImagePreviewFailed =>
        GetRequiredString(nameof(ImagePreviewFailed));

    public static string ImageReady => GetRequiredString(nameof(ImageReady));

    public static string ImageSelected => GetRequiredString(nameof(ImageSelected));

    public static string InvalidEdit => GetRequiredString(nameof(InvalidEdit));

    public static string IssueWithTargetFormat =>
        GetRequiredString(nameof(IssueWithTargetFormat));

    public static string LoadingDirectory =>
        GetRequiredString(nameof(LoadingDirectory));

    public static string LoadingImage => GetRequiredString(nameof(LoadingImage));

    public static string MediaConflictFormat =>
        GetRequiredString(nameof(MediaConflictFormat));

    public static string MediaConflictStatus =>
        GetRequiredString(nameof(MediaConflictStatus));

    public static string MixedDate => GetRequiredString(nameof(MixedDate));

    public static string NoDirectorySelected =>
        GetRequiredString(nameof(NoDirectorySelected));

    public static string NoImage => GetRequiredString(nameof(NoImage));

    public static string OpeningFileLocation =>
        GetRequiredString(nameof(OpeningFileLocation));

    public static string OpeningLogDirectory =>
        GetRequiredString(nameof(OpeningLogDirectory));

    public static string OperationCanceled =>
        GetRequiredString(nameof(OperationCanceled));

    public static string RebuildUnavailable =>
        GetRequiredString(nameof(RebuildUnavailable));

    public static string NfoPendingRebuild =>
        GetRequiredString(nameof(NfoPendingRebuild));

    public static string ReloadBeforeEditing =>
        GetRequiredString(nameof(ReloadBeforeEditing));

    public static string SaveSucceeded => GetRequiredString(nameof(SaveSucceeded));

    public static string SaveSucceededReloadFailed =>
        GetRequiredString(nameof(SaveSucceededReloadFailed));

    public static string MediaChangedReloadFailed =>
        GetRequiredString(nameof(MediaChangedReloadFailed));

    public static string Saving => GetRequiredString(nameof(Saving));

    public static string UnexpectedOperationFailure =>
        GetRequiredString(nameof(UnexpectedOperationFailure));

    public static string UnknownItem => GetRequiredString(nameof(UnknownItem));

    public static string SettingsUsingDefaults =>
        GetRequiredString(nameof(SettingsUsingDefaults));

    public static string WorkingAreaUnavailable =>
        GetRequiredString(nameof(WorkingAreaUnavailable));

    public static string WindowPlacementFailed =>
        GetRequiredString(nameof(WindowPlacementFailed));

    public static string SettingsLoadFailed =>
        GetRequiredString(nameof(SettingsLoadFailed));

    public static string RecentDirectoryUnavailable =>
        GetRequiredString(nameof(RecentDirectoryUnavailable));

    public static string SettingsNotPersisted =>
        GetRequiredString(nameof(SettingsNotPersisted));

    public static string SettingsSaveCanceled =>
        GetRequiredString(nameof(SettingsSaveCanceled));

    public static string SettingsSaveInvalid =>
        GetRequiredString(nameof(SettingsSaveInvalid));

    public static string SettingsSaveFailed =>
        GetRequiredString(nameof(SettingsSaveFailed));

    public static string WindowPlacementNotPersisted =>
        GetRequiredString(nameof(WindowPlacementNotPersisted));

    public static string CurrentDirectory =>
        GetRequiredString(nameof(CurrentDirectory));

    public static string ShowInformation =>
        GetRequiredString(nameof(ShowInformation));

    public static string ShowTitle => GetRequiredString(nameof(ShowTitle));

    public static string ShowYear => GetRequiredString(nameof(ShowYear));

    public static string ShowPlot => GetRequiredString(nameof(ShowPlot));

    public static string SelectImage => GetRequiredString(nameof(SelectImage));

    public static string DeleteImage => GetRequiredString(nameof(DeleteImage));

    public static string UndoImageChange =>
        GetRequiredString(nameof(UndoImageChange));

    public static string Renumber => GetRequiredString(nameof(Renumber));

    public static string OpenLogs => GetRequiredString(nameof(OpenLogs));

    public static string Problems => GetRequiredString(nameof(Problems));

    public static string UngroupedEpisodes =>
        GetRequiredString(nameof(UngroupedEpisodes));

    public static string AiredDate => GetRequiredString(nameof(AiredDate));

    public static string ClearDate => GetRequiredString(nameof(ClearDate));

    public static string ResetDate => GetRequiredString(nameof(ResetDate));

    public static string DisplayTitle => GetRequiredString(nameof(DisplayTitle));

    public static string EpisodePlot => GetRequiredString(nameof(EpisodePlot));

    public static string EpisodeDetails => GetRequiredString(nameof(EpisodeDetails));

    public static string NoEpisodes => GetRequiredString(nameof(NoEpisodes));

    public static string SeasonEpisode => GetRequiredString(nameof(SeasonEpisode));

    public static string NfoStatus => GetRequiredString(nameof(NfoStatus));

    public static string LocateNfo => GetRequiredString(nameof(LocateNfo));

    public static string RebuildNfo => GetRequiredString(nameof(RebuildNfo));

    public static string Unsaved => GetRequiredString(nameof(Unsaved));

    public static string NoWorkspace => GetRequiredString(nameof(NoWorkspace));

    public static string GetRequiredString(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return ResourceManager.GetString(name, CultureInfo.CurrentUICulture)
            ?? throw new MissingManifestResourceException(
                $"Missing application resource: {name}");
    }
}
