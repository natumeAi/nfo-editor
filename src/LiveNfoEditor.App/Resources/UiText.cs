using System.Globalization;
using System.IO;
using System.Text;
using LiveNfoEditor.App.Lifecycle;
using LiveNfoEditor.App.SystemIntegration;
using LiveNfoEditor.App.ViewModels;
using LiveNfoEditor.Core.Images;
using LiveNfoEditor.Core.Models;
using LiveNfoEditor.Core.Nfo;
using LiveNfoEditor.Core.Portability;
using LiveNfoEditor.Core.Saving;
using LiveNfoEditor.Core.Workspace;

namespace LiveNfoEditor.App.Resources;

public static class UiText
{
    private static readonly CompositeFormat DayHeaderFormat =
        CompositeFormat.Parse(AppStrings.DayHeaderFormat);
    private static readonly CompositeFormat IssueWithTargetFormat =
        CompositeFormat.Parse(AppStrings.IssueWithTargetFormat);
    private static readonly CompositeFormat EpisodeNumberFormat =
        CompositeFormat.Parse(AppStrings.EpisodeNumberFormat);

    public static string FormatNfoStatus(NfoDocumentLoadStatus status)
    {
        string key = status switch
        {
            NfoDocumentLoadStatus.Valid => "NfoStatusValid",
            NfoDocumentLoadStatus.Missing => "NfoStatusMissing",
            NfoDocumentLoadStatus.MalformedXml => "NfoStatusMalformed",
            NfoDocumentLoadStatus.UnexpectedRootElement => "NfoStatusWrongRoot",
            NfoDocumentLoadStatus.NamespaceNotSupported => "NfoStatusNamespace",
            NfoDocumentLoadStatus.UnsupportedEncoding => "NfoStatusEncoding",
            NfoDocumentLoadStatus.AccessFailed => "NfoStatusAccessFailed",
            NfoDocumentLoadStatus.Canceled => "StatusCanceled",
            _ => "UnknownStatus",
        };
        return AppStrings.GetRequiredString(key);
    }

    public static bool CanRebuild(NfoDocumentLoadStatus status)
    {
        return status is
            NfoDocumentLoadStatus.MalformedXml or
            NfoDocumentLoadStatus.UnexpectedRootElement or
            NfoDocumentLoadStatus.NamespaceNotSupported or
            NfoDocumentLoadStatus.UnsupportedEncoding;
    }

    public static string FormatImageStatus(ImageInspectionStatus status)
    {
        string key = status switch
        {
            ImageInspectionStatus.Success => "ImageStatusReady",
            ImageInspectionStatus.Canceled => "StatusCanceled",
            ImageInspectionStatus.FileNotFound => "ImageStatusMissing",
            ImageInspectionStatus.AccessDenied => "ImageStatusAccessDenied",
            ImageInspectionStatus.FileLocked => "ImageStatusLocked",
            ImageInspectionStatus.AccessFailed => "ImageStatusAccessFailed",
            ImageInspectionStatus.PathNotAllowed => "ImageStatusPathNotAllowed",
            ImageInspectionStatus.InvalidPurpose => "ImageStatusInvalidRequest",
            ImageInspectionStatus.InvalidSourceKind => "ImageStatusInvalidRequest",
            ImageInspectionStatus.EmptyFile => "ImageStatusEmpty",
            ImageInspectionStatus.EncodedFileTooLarge => "ImageStatusTooLarge",
            ImageInspectionStatus.UnsupportedFormat => "ImageStatusUnsupported",
            ImageInspectionStatus.InvalidContent => "ImageStatusInvalidContent",
            ImageInspectionStatus.SourceDimensionsExceeded => "ImageStatusDimensions",
            ImageInspectionStatus.PixelCountExceeded => "ImageStatusDimensions",
            ImageInspectionStatus.InvalidPreviewDimensions => "ImageStatusPreviewFailed",
            ImageInspectionStatus.PreviewDimensionsExceeded => "ImageStatusPreviewFailed",
            _ => "UnknownStatus",
        };
        return AppStrings.GetRequiredString(key);
    }

    public static string FormatWorkspaceProblem(ConcertWorkspaceProblem problem)
    {
        ArgumentNullException.ThrowIfNull(problem);
        string key = problem.Code switch
        {
            ConcertWorkspaceProblemCode.MediaBasenameConflict =>
                "WorkspaceProblemMediaConflict",
            ConcertWorkspaceProblemCode.DirectoryNotFound =>
                "WorkspaceProblemDirectoryMissing",
            ConcertWorkspaceProblemCode.PathIsNotDirectory =>
                "WorkspaceProblemNotDirectory",
            ConcertWorkspaceProblemCode.DirectoryAccessFailed =>
                "WorkspaceProblemDirectoryAccess",
            ConcertWorkspaceProblemCode.NfoMalformedXml => "NfoProblemMalformed",
            ConcertWorkspaceProblemCode.NfoUnexpectedRootElement =>
                "NfoProblemWrongRoot",
            ConcertWorkspaceProblemCode.NfoNamespaceNotSupported =>
                "NfoProblemNamespace",
            ConcertWorkspaceProblemCode.NfoUnsupportedEncoding =>
                "NfoProblemEncoding",
            ConcertWorkspaceProblemCode.NfoAccessFailed => "NfoProblemAccess",
            ConcertWorkspaceProblemCode.DuplicateManagedElement =>
                "NfoProblemDuplicateField",
            ConcertWorkspaceProblemCode.InvalidManagedValue =>
                "NfoProblemInvalidField",
            ConcertWorkspaceProblemCode.ImagePathNotAllowed =>
                "ImageProblemPathNotAllowed",
            ConcertWorkspaceProblemCode.ImageDirectoryNotFound =>
                "ImageProblemDirectoryMissing",
            ConcertWorkspaceProblemCode.ImageAccessDenied =>
                "ImageProblemAccessDenied",
            ConcertWorkspaceProblemCode.ImageAccessFailed =>
                "ImageProblemAccessFailed",
            ConcertWorkspaceProblemCode.Canceled => "StatusCanceled",
            _ => "UnknownProblem",
        };
        return AppStrings.GetRequiredString(key);
    }

    public static bool IsWorkspaceProblemError(ConcertWorkspaceProblemCode code)
    {
        return code is not (
            ConcertWorkspaceProblemCode.DuplicateManagedElement or
            ConcertWorkspaceProblemCode.InvalidManagedValue);
    }

    public static string GetWorkspaceProblemTarget(
        ConcertWorkspace workspace,
        ConcertWorkspaceProblem problem)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        ArgumentNullException.ThrowIfNull(problem);
        if (!problem.ItemId.HasValue)
        {
            return string.Empty;
        }

        return GetWorkspaceItemTarget(workspace, problem.ItemId.Value);
    }

    public static string GetWorkspaceItemTarget(
        ConcertWorkspace workspace,
        Guid itemId)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        if (itemId == workspace.Show.Id)
        {
            return Path.GetFileName(workspace.Show.NfoFilePath);
        }

        WorkspaceEpisode? episode = workspace.Episodes.FirstOrDefault(
            item => item.Id == itemId);
        if (episode is not null)
        {
            return Path.GetFileName(episode.NfoFilePath);
        }

        return itemId == workspace.Poster.Id
            ? AppStrings.Poster
            : itemId == workspace.Fanart.Id
                ? AppStrings.Fanart
                : string.Empty;
    }

    public static string FormatValidationIssue(ValidationIssue issue)
    {
        ArgumentNullException.ThrowIfNull(issue);
        string message = FormatValidationIssueMessage(issue);
        string target = issue.TargetFileName
            ?? (issue.TargetDayNumber.HasValue
                ? string.Format(
                    CultureInfo.CurrentCulture,
                    DayHeaderFormat,
                    issue.TargetDayNumber.Value)
                : string.Empty);
        return string.IsNullOrEmpty(target)
            ? message
            : string.Format(
                CultureInfo.CurrentCulture,
                IssueWithTargetFormat,
                target,
                message);
    }

    public static string FormatValidationIssueMessage(ValidationIssue issue)
    {
        ArgumentNullException.ThrowIfNull(issue);
        string key = issue.Code switch
        {
            ValidationIssueCode.NonConformingFilename => "ValidationFilename",
            ValidationIssueCode.PartWithoutDay => "ValidationPartWithoutDay",
            ValidationIssueCode.DuplicateDayPart => "ValidationDuplicateDayPart",
            ValidationIssueCode.MediaBasenameConflict => "ValidationMediaConflict",
            ValidationIssueCode.EpisodeNumberConflict => "ValidationNumberConflict",
            ValidationIssueCode.EpisodeNumberOrderMismatch =>
                "ValidationNumberOrder",
            ValidationIssueCode.EpisodeNumberUnavailable =>
                "ValidationNumberUnavailable",
            ValidationIssueCode.ShowTitleRequired => "ValidationShowTitle",
            ValidationIssueCode.InvalidShowYear => "ValidationYear",
            ValidationIssueCode.EpisodeTitleRequired => "ValidationEpisodeTitle",
            ValidationIssueCode.MixedDayDates => "ValidationMixedDate",
            _ => "UnknownProblem",
        };
        return AppStrings.GetRequiredString(key);
    }

    public static string FormatSeasonEpisode(int? season, int? episode)
    {
        if (!season.HasValue || !episode.HasValue)
        {
            return AppStrings.NumberNotSet;
        }

        return string.Format(
            CultureInfo.InvariantCulture,
            EpisodeNumberFormat,
            season.Value,
            episode.Value);
    }

    public static string FormatWorkspaceLoadStatus(
        ConcertWorkspaceLoadStatus status,
        IReadOnlyList<ConcertWorkspaceProblem> problems)
    {
        ArgumentNullException.ThrowIfNull(problems);
        if (problems.Count > 0)
        {
            return FormatWorkspaceProblem(problems[0]);
        }

        string key = status switch
        {
            ConcertWorkspaceLoadStatus.Loaded => "StatusLoaded",
            ConcertWorkspaceLoadStatus.MediaBasenameConflict =>
                "WorkspaceProblemMediaConflict",
            ConcertWorkspaceLoadStatus.ScanFailed => "WorkspaceProblemDirectoryAccess",
            ConcertWorkspaceLoadStatus.Canceled => "StatusCanceled",
            _ => "UnknownStatus",
        };
        return AppStrings.GetRequiredString(key);
    }

    public static string FormatWorkspaceSaveStatus(ConcertWorkspaceSaveStatus status)
    {
        string key = status switch
        {
            ConcertWorkspaceSaveStatus.NothingToSave => "SaveStatusNothing",
            ConcertWorkspaceSaveStatus.Succeeded => "SaveStatusSucceeded",
            ConcertWorkspaceSaveStatus.PartiallySucceeded => "SaveStatusPartial",
            ConcertWorkspaceSaveStatus.Failed => "SaveStatusFailed",
            ConcertWorkspaceSaveStatus.Conflict => "SaveStatusConflict",
            ConcertWorkspaceSaveStatus.Canceled => "StatusCanceled",
            ConcertWorkspaceSaveStatus.MediaChanged => "SaveStatusMediaChanged",
            ConcertWorkspaceSaveStatus.RequiresReload => "SaveStatusRequiresReload",
            _ => "UnknownStatus",
        };
        return AppStrings.GetRequiredString(key);
    }

    public static StatusPresentationKind GetSaveStatusKind(
        ConcertWorkspaceSaveStatus status)
    {
        return status switch
        {
            ConcertWorkspaceSaveStatus.Succeeded or
            ConcertWorkspaceSaveStatus.NothingToSave =>
                StatusPresentationKind.Success,
            ConcertWorkspaceSaveStatus.PartiallySucceeded or
            ConcertWorkspaceSaveStatus.Canceled or
            ConcertWorkspaceSaveStatus.RequiresReload =>
                StatusPresentationKind.Warning,
            _ => StatusPresentationKind.Error,
        };
    }

    public static string FormatSaveItemStatus(ConcertSaveItemExecutionStatus status)
    {
        string key = status switch
        {
            ConcertSaveItemExecutionStatus.Succeeded => "SaveItemSucceeded",
            ConcertSaveItemExecutionStatus.PartiallySucceeded => "SaveItemPartial",
            ConcertSaveItemExecutionStatus.Failed => "SaveItemFailed",
            ConcertSaveItemExecutionStatus.Conflict => "SaveItemConflict",
            ConcertSaveItemExecutionStatus.Canceled => "StatusCanceled",
            ConcertSaveItemExecutionStatus.NotAttempted => "SaveItemNotAttempted",
            _ => "UnknownStatus",
        };
        return AppStrings.GetRequiredString(key);
    }

    public static string GetSaveItemName(
        ConcertWorkspace workspace,
        Guid itemId,
        ConcertSaveItemKind kind)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        return kind switch
        {
            ConcertSaveItemKind.ShowNfo => Path.GetFileName(
                workspace.Show.NfoFilePath),
            ConcertSaveItemKind.EpisodeNfo => workspace.Episodes
                .Where(episode => episode.Id == itemId)
                .Select(episode => Path.GetFileName(episode.NfoFilePath))
                .FirstOrDefault()
                ?? AppStrings.EpisodeInformation,
            ConcertSaveItemKind.Poster => AppStrings.Poster,
            ConcertSaveItemKind.Fanart => AppStrings.Fanart,
            _ => AppStrings.UnknownItem,
        };
    }

    public static string FormatSaveProblem(ConcertSaveProblemCode code)
    {
        string key = code switch
        {
            ConcertSaveProblemCode.DomainValidationFailed =>
                "SaveProblemValidation",
            ConcertSaveProblemCode.DuplicateTarget => "SaveProblemDuplicateTarget",
            ConcertSaveProblemCode.CandidateSourceUnavailable =>
                "SaveProblemSourceUnavailable",
            ConcertSaveProblemCode.CandidateMissing => "SaveProblemCandidate",
            ConcertSaveProblemCode.MalformedXml => "NfoProblemMalformed",
            ConcertSaveProblemCode.UnexpectedRootElement => "NfoProblemWrongRoot",
            ConcertSaveProblemCode.NamespaceNotSupported => "NfoProblemNamespace",
            ConcertSaveProblemCode.UnsupportedEncoding => "NfoProblemEncoding",
            ConcertSaveProblemCode.InvalidMetadata => "SaveProblemValidation",
            ConcertSaveProblemCode.InvalidPath => "SaveProblemInvalidPath",
            ConcertSaveProblemCode.InvalidImageRequest => "ImageStatusInvalidRequest",
            ConcertSaveProblemCode.AccessFailed => "SaveProblemAccess",
            ConcertSaveProblemCode.Canceled => "StatusCanceled",
            ConcertSaveProblemCode.ExternalTargetCreated or
            ConcertSaveProblemCode.ExternalTargetDeleted or
            ConcertSaveProblemCode.ExternalLengthChanged or
            ConcertSaveProblemCode.ExternalLastWriteTimeChanged or
            ConcertSaveProblemCode.ExternalContentChanged => "SaveProblemConflict",
            ConcertSaveProblemCode.TemporaryFileCreateFailed or
            ConcertSaveProblemCode.TemporaryFileWriteFailed or
            ConcertSaveProblemCode.TemporaryFileCopyFailed or
            ConcertSaveProblemCode.TemporaryFileFlushFailed or
            ConcertSaveProblemCode.TemporaryFileCloseFailed =>
                "SaveProblemTemporaryFile",
            ConcertSaveProblemCode.ReplaceFailed or
            ConcertSaveProblemCode.MoveFailed => "SaveProblemCommit",
            ConcertSaveProblemCode.DeleteFailed or
            ConcertSaveProblemCode.ImageVariantCleanupFailed or
            ConcertSaveProblemCode.ImageVariantDeleteFailed =>
                "SaveProblemCleanup",
            ConcertSaveProblemCode.TemporaryFileCleanupFailed =>
                "SaveProblemTemporaryCleanup",
            ConcertSaveProblemCode.NotAttempted => "SaveItemNotAttempted",
            _ => "UnknownProblem",
        };
        return AppStrings.GetRequiredString(key);
    }

    public static string FormatFileRevealStatus(FileRevealStatus status)
    {
        string key = status switch
        {
            FileRevealStatus.Revealed => "FileRevealSucceeded",
            FileRevealStatus.InvalidNfoPath => "FileRevealInvalidPath",
            FileRevealStatus.WindowsDirectoryUnavailable => "FileRevealUnavailable",
            FileRevealStatus.LaunchFailed => "FileRevealFailed",
            FileRevealStatus.Canceled => "StatusCanceled",
            _ => "UnknownStatus",
        };
        return AppStrings.GetRequiredString(key);
    }

    public static string FormatLogDirectoryStatus(AppLogDirectoryOpenStatus status)
    {
        string key = status switch
        {
            AppLogDirectoryOpenStatus.Opened => "LogDirectoryOpened",
            AppLogDirectoryOpenStatus.DirectoryUnavailable =>
                "LogDirectoryUnavailable",
            AppLogDirectoryOpenStatus.LaunchFailed => "LogDirectoryLaunchFailed",
            AppLogDirectoryOpenStatus.Canceled => "StatusCanceled",
            _ => "UnknownStatus",
        };
        return AppStrings.GetRequiredString(key);
    }

    public static string? FormatLifecycleSaveWarning(
        ApplicationLifecycleSaveResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (result.Status != ApplicationLifecycleSaveStatus.Persisted)
        {
            return result.Status switch
            {
                ApplicationLifecycleSaveStatus.Canceled =>
                    AppStrings.SettingsSaveCanceled,
                ApplicationLifecycleSaveStatus.InvalidSettings =>
                    AppStrings.SettingsSaveInvalid,
                ApplicationLifecycleSaveStatus.InMemoryOnly =>
                    AppStrings.SettingsNotPersisted,
                _ => AppStrings.SettingsSaveFailed,
            };
        }

        return result.WindowCaptureStatus == WindowPlacementCaptureStatus.Captured
            ? null
            : AppStrings.WindowPlacementNotPersisted;
    }
}
