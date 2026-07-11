using LiveNfoEditor.Core.Images;
using LiveNfoEditor.Core.Numbering;

namespace LiveNfoEditor.App.Dialogs;

public interface IAppDialogService
{
    string? SelectConcertDirectory(string? initialDirectory);

    string? SelectImageFile(ImageAssetPurpose purpose);

    UnsavedChangesChoice ConfirmUnsavedChanges();

    bool ConfirmRequiredReloadDiscard();

    bool ConfirmImageDeletion(ImageAssetPurpose purpose);

    bool ConfirmNfoRebuild(string fileName);

    bool ConfirmRenumbering(EpisodeRenumberingPreview preview);

    SaveRecoverySelection? SelectSaveRecovery(
        IReadOnlyList<SaveRecoveryOption> options);

    bool ConfirmForceOverwrite(IReadOnlyList<string> itemNames);

    void ShowMessage(string message, AppMessageKind kind);
}
