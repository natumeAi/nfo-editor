using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using LiveNfoEditor.App.Resources;
using LiveNfoEditor.Core.Images;
using LiveNfoEditor.Core.Numbering;
using Microsoft.Win32;

namespace LiveNfoEditor.App.Dialogs;

public sealed class WpfAppDialogService : IAppDialogService
{
    private static readonly CompositeFormat RebuildMessageFormat =
        CompositeFormat.Parse(AppStrings.RebuildNfoMessageFormat);
    private static readonly CompositeFormat ForceOverwriteMessageFormat =
        CompositeFormat.Parse(AppStrings.ForceOverwriteMessageFormat);
    private static readonly CompositeFormat EpisodeNumberFormat =
        CompositeFormat.Parse(AppStrings.EpisodeNumberFormat);

    public string? SelectConcertDirectory(string? initialDirectory)
    {
        var dialog = new OpenFolderDialog
        {
            Multiselect = false,
            Title = AppStrings.SelectConcertDirectoryTitle,
        };
        if (!string.IsNullOrWhiteSpace(initialDirectory)
            && Path.IsPathFullyQualified(initialDirectory))
        {
            dialog.InitialDirectory = initialDirectory;
        }

        return ShowDialog(dialog) == true
            ? dialog.FolderName
            : null;
    }

    public string? SelectImageFile(ImageAssetPurpose purpose)
    {
        var dialog = new OpenFileDialog
        {
            CheckFileExists = true,
            Filter = AppStrings.ImageFileFilter,
            Multiselect = false,
            Title = purpose switch
            {
                ImageAssetPurpose.Poster => AppStrings.SelectPosterTitle,
                ImageAssetPurpose.Fanart => AppStrings.SelectFanartTitle,
                _ => throw new ArgumentOutOfRangeException(nameof(purpose)),
            },
        };

        return ShowDialog(dialog) == true
            ? dialog.FileName
            : null;
    }

    public UnsavedChangesChoice ConfirmUnsavedChanges()
    {
        var dialog = new UnsavedChangesDialog();
        SetOwner(dialog);
        _ = dialog.ShowDialog();
        return dialog.Choice;
    }

    public bool ConfirmRequiredReloadDiscard()
    {
        return Confirm(
            AppStrings.RequiredReloadTitle,
            AppStrings.RequiredReloadDiscardMessage);
    }

    public bool ConfirmImageDeletion(ImageAssetPurpose purpose)
    {
        string message = purpose switch
        {
            ImageAssetPurpose.Poster => AppStrings.DeletePosterMessage,
            ImageAssetPurpose.Fanart => AppStrings.DeleteFanartMessage,
            _ => throw new ArgumentOutOfRangeException(nameof(purpose)),
        };
        return Confirm(AppStrings.DeleteImageTitle, message);
    }

    public bool ConfirmNfoRebuild(string fileName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        string displayName = Path.GetFileName(fileName);
        string message = string.Format(
            CultureInfo.CurrentCulture,
            RebuildMessageFormat,
            displayName);
        return Confirm(AppStrings.RebuildNfoTitle, message);
    }

    public bool ConfirmRenumbering(EpisodeRenumberingPreview preview)
    {
        ArgumentNullException.ThrowIfNull(preview);
        RenumberPreviewRow[] rows = preview.Items
            .Select(static item => RenumberPreviewRow.FromItem(
                item,
                FormatEpisodeNumber))
            .ToArray();
        var dialog = new RenumberPreviewDialog(rows);
        SetOwner(dialog);
        return dialog.ShowDialog() == true;
    }

    public SaveRecoverySelection? SelectSaveRecovery(
        IReadOnlyList<SaveRecoveryOption> options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var dialog = new SaveRecoveryDialog(options);
        SetOwner(dialog);
        return dialog.ShowDialog() == true
            ? dialog.Selection
            : null;
    }

    public bool ConfirmForceOverwrite(IReadOnlyList<string> itemNames)
    {
        ArgumentNullException.ThrowIfNull(itemNames);
        if (itemNames.Count == 0)
        {
            return false;
        }

        string itemList = string.Join(
            Environment.NewLine,
            itemNames.Select(static itemName => $"- {itemName}"));
        string message = string.Format(
            CultureInfo.CurrentCulture,
            ForceOverwriteMessageFormat,
            itemList);
        return Confirm(AppStrings.ForceOverwriteTitle, message);
    }

    public void ShowMessage(string message, AppMessageKind kind)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        (string Title, MessageBoxImage Image) presentation = kind switch
        {
            AppMessageKind.Information => (
                AppStrings.InformationTitle,
                MessageBoxImage.Information),
            AppMessageKind.Warning => (
                AppStrings.WarningTitle,
                MessageBoxImage.Warning),
            AppMessageKind.Error => (
                AppStrings.ErrorTitle,
                MessageBoxImage.Error),
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };

        Window? owner = GetOwner();
        if (owner is null)
        {
            _ = MessageBox.Show(
                message,
                presentation.Title,
                MessageBoxButton.OK,
                presentation.Image);
            return;
        }

        _ = MessageBox.Show(
            owner,
            message,
            presentation.Title,
            MessageBoxButton.OK,
            presentation.Image);
    }

    private static string FormatEpisodeNumber(int? season, int? episode)
    {
        return season.HasValue && episode.HasValue
            ? string.Format(
                CultureInfo.InvariantCulture,
                EpisodeNumberFormat,
                season.Value,
                episode.Value)
            : AppStrings.NumberNotSet;
    }

    private static bool Confirm(string title, string message)
    {
        var dialog = new ConfirmationDialog(title, message);
        SetOwner(dialog);
        return dialog.ShowDialog() == true;
    }

    private static bool? ShowDialog(CommonDialog dialog)
    {
        Window? owner = GetOwner();
        return owner is null
            ? dialog.ShowDialog()
            : dialog.ShowDialog(owner);
    }

    private static void SetOwner(Window dialog)
    {
        Window? owner = GetOwner();
        if (owner is not null && !ReferenceEquals(owner, dialog))
        {
            dialog.Owner = owner;
        }
    }

    private static Window? GetOwner()
    {
        return Application.Current?.MainWindow;
    }
}
