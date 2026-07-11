using LiveNfoEditor.Core.Images;
using LiveNfoEditor.Core.Models;
using LiveNfoEditor.Core.Nfo;
using LiveNfoEditor.Core.Saving;
using LiveNfoEditor.Core.Scanning;

namespace LiveNfoEditor.Core.Workspace;

public enum ConcertWorkspaceLoadStatus
{
    Loaded,
    MediaBasenameConflict,
    ScanFailed,
    Canceled,
}

public enum ConcertWorkspaceProblemCode
{
    MediaBasenameConflict,
    DirectoryNotFound,
    PathIsNotDirectory,
    DirectoryAccessFailed,
    NfoMalformedXml,
    NfoUnexpectedRootElement,
    NfoNamespaceNotSupported,
    NfoUnsupportedEncoding,
    NfoAccessFailed,
    DuplicateManagedElement,
    InvalidManagedValue,
    ImagePathNotAllowed,
    ImageDirectoryNotFound,
    ImageAccessDenied,
    ImageAccessFailed,
    Canceled,
}

public enum ConcertWorkspaceProblemScope
{
    Workspace,
    Show,
    Episode,
    Poster,
    Fanart,
}

public enum ConcertWorkspaceRecoveryAction
{
    Reload,
    SelectFolder,
    Rebuild,
    SelectImage,
}

public sealed class ConcertWorkspaceProblem
{
    public ConcertWorkspaceProblem(
        ConcertWorkspaceProblemCode code,
        ConcertWorkspaceProblemScope scope,
        Guid? itemId = null,
        IEnumerable<ConcertWorkspaceRecoveryAction>? recoveryActions = null)
    {
        if (!Enum.IsDefined(code))
        {
            throw new ArgumentOutOfRangeException(nameof(code));
        }

        if (!Enum.IsDefined(scope))
        {
            throw new ArgumentOutOfRangeException(nameof(scope));
        }

        if ((scope == ConcertWorkspaceProblemScope.Workspace) == itemId.HasValue)
        {
            throw new ArgumentException(
                "Only an item-scoped workspace problem has an item identity.",
                nameof(itemId));
        }

        ConcertWorkspaceRecoveryAction[] actionSnapshot =
            [.. recoveryActions ?? []];
        if (actionSnapshot.Any(static action => !Enum.IsDefined(action)))
        {
            throw new ArgumentOutOfRangeException(nameof(recoveryActions));
        }

        Code = code;
        Scope = scope;
        ItemId = itemId;
        RecoveryActions = Array.AsReadOnly(actionSnapshot);
    }

    public ConcertWorkspaceProblemCode Code { get; }

    public ConcertWorkspaceProblemScope Scope { get; }

    public Guid? ItemId { get; }

    public IReadOnlyList<ConcertWorkspaceRecoveryAction> RecoveryActions { get; }
}

public sealed class ConcertWorkspaceLoadResult
{
    private ConcertWorkspaceLoadResult(
        ConcertWorkspaceLoadStatus status,
        ConcertWorkspace? workspace,
        IEnumerable<ConcertWorkspaceProblem> problems,
        IEnumerable<string>? mediaConflictFileNames = null)
    {
        string[] conflictNames = [.. mediaConflictFileNames ?? []];
        if (conflictNames.Any(static fileName =>
            string.IsNullOrWhiteSpace(fileName)
            || fileName != Path.GetFileName(fileName)))
        {
            throw new ArgumentException(
                "Media conflict entries must contain file names only.",
                nameof(mediaConflictFileNames));
        }

        Status = status;
        Workspace = workspace;
        Problems = Array.AsReadOnly(problems.ToArray());
        MediaConflictFileNames = Array.AsReadOnly(conflictNames);
    }

    public ConcertWorkspaceLoadStatus Status { get; }

    public bool IsLoaded => Status == ConcertWorkspaceLoadStatus.Loaded;

    public ConcertWorkspace? Workspace { get; }

    public IReadOnlyList<ConcertWorkspaceProblem> Problems { get; }

    public IReadOnlyList<string> MediaConflictFileNames { get; }

    internal static ConcertWorkspaceLoadResult Loaded(
        ConcertWorkspace workspace,
        IEnumerable<ConcertWorkspaceProblem> problems)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        ArgumentNullException.ThrowIfNull(problems);
        return new ConcertWorkspaceLoadResult(
            ConcertWorkspaceLoadStatus.Loaded,
            workspace,
            problems);
    }

    internal static ConcertWorkspaceLoadResult Failed(
        ConcertWorkspaceLoadStatus status,
        IEnumerable<ConcertWorkspaceProblem> problems,
        IEnumerable<string>? mediaConflictFileNames = null)
    {
        if (status == ConcertWorkspaceLoadStatus.Loaded)
        {
            throw new ArgumentOutOfRangeException(nameof(status));
        }

        ArgumentNullException.ThrowIfNull(problems);
        return new ConcertWorkspaceLoadResult(
            status,
            workspace: null,
            problems,
            mediaConflictFileNames);
    }
}

public enum ConcertWorkspaceSaveStatus
{
    NothingToSave,
    Succeeded,
    PartiallySucceeded,
    Failed,
    Conflict,
    Canceled,
    MediaChanged,
    RequiresReload,
}

public sealed class ConcertWorkspaceSaveProblem
{
    public ConcertWorkspaceSaveProblem(
        ConcertSaveProblemCode code,
        ConcertSaveProblemScope scope,
        Guid? itemId,
        IEnumerable<ConcertSaveRecoveryAction> recoveryActions)
    {
        if (!Enum.IsDefined(code))
        {
            throw new ArgumentOutOfRangeException(nameof(code));
        }

        if (!Enum.IsDefined(scope))
        {
            throw new ArgumentOutOfRangeException(nameof(scope));
        }

        ArgumentNullException.ThrowIfNull(recoveryActions);
        ConcertSaveRecoveryAction[] actionSnapshot = recoveryActions.ToArray();
        if (actionSnapshot.Any(static action => !Enum.IsDefined(action)))
        {
            throw new ArgumentOutOfRangeException(nameof(recoveryActions));
        }

        Code = code;
        Scope = scope;
        ItemId = itemId;
        RecoveryActions = Array.AsReadOnly(actionSnapshot);
    }

    public ConcertSaveProblemCode Code { get; }

    public ConcertSaveProblemScope Scope { get; }

    public Guid? ItemId { get; }

    public IReadOnlyList<ConcertSaveRecoveryAction> RecoveryActions { get; }
}

public sealed class ConcertWorkspaceSaveItemResult
{
    public ConcertWorkspaceSaveItemResult(
        Guid itemId,
        ConcertSaveItemKind kind,
        ConcertSaveItemExecutionStatus status,
        IEnumerable<ConcertWorkspaceSaveProblem> problems)
    {
        if (itemId == Guid.Empty)
        {
            throw new ArgumentException("A save item requires an identity.", nameof(itemId));
        }

        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind));
        }

        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status));
        }

        ArgumentNullException.ThrowIfNull(problems);
        ItemId = itemId;
        Kind = kind;
        Status = status;
        Problems = Array.AsReadOnly(problems.ToArray());
    }

    public Guid ItemId { get; }

    public ConcertSaveItemKind Kind { get; }

    public ConcertSaveItemExecutionStatus Status { get; }

    public IReadOnlyList<ConcertWorkspaceSaveProblem> Problems { get; }
}

public sealed class ConcertWorkspaceSaveResult
{
    internal ConcertWorkspaceSaveResult(
        ConcertWorkspaceSaveStatus status,
        int attemptNumber,
        IEnumerable<ConcertWorkspaceSaveItemResult> items,
        IEnumerable<ConcertWorkspaceSaveProblem> problems,
        bool requiresReload)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status));
        }

        ArgumentOutOfRangeException.ThrowIfNegative(attemptNumber);
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(problems);
        Status = status;
        AttemptNumber = attemptNumber;
        Items = Array.AsReadOnly(items.ToArray());
        Problems = Array.AsReadOnly(problems.ToArray());
        RequiresReload = requiresReload;
    }

    public ConcertWorkspaceSaveStatus Status { get; }

    public int AttemptNumber { get; }

    public IReadOnlyList<ConcertWorkspaceSaveItemResult> Items { get; }

    public IReadOnlyList<ConcertWorkspaceSaveProblem> Problems { get; }

    public bool RequiresReload { get; }
}

public sealed class WorkspaceShow
{
    private readonly ShowEditableSnapshot editableBaseline;

    internal WorkspaceShow(
        ShowMetadata metadata,
        string nfoFilePath,
        NfoDocumentLoadResult<ShowNfoMetadata> loadResult)
    {
        Id = Guid.NewGuid();
        Metadata = metadata;
        NfoFilePath = nfoFilePath;
        LoadStatus = loadResult.Status;
        InitialSnapshot = loadResult.Snapshot;
        LoadedBaseline = loadResult.Metadata;
        Warnings = loadResult.Warnings;
        editableBaseline = ShowEditableSnapshot.From(metadata);
    }

    public Guid Id { get; }

    public string Title => Metadata.Title;

    public int? Year => Metadata.Year;

    public string? Plot => Metadata.Plot;

    public string NfoFilePath { get; }

    public NfoDocumentLoadStatus LoadStatus { get; }

    public IReadOnlyList<NfoLoadWarning> Warnings { get; }

    public bool IsRebuildRequested { get; internal set; }

    public bool IsDirty
    {
        get
        {
            if (IsSaved)
            {
                return false;
            }

            if (LoadStatus == NfoDocumentLoadStatus.Missing || IsRebuildRequested)
            {
                return true;
            }

            return LoadStatus == NfoDocumentLoadStatus.Valid
                && LoadedBaseline is not null
                ? !MatchesLoadedBaseline(LoadedBaseline)
                : !editableBaseline.Matches(Metadata);
        }
    }

    internal ShowMetadata Metadata { get; }

    internal NfoFileSnapshot? InitialSnapshot { get; }

    internal ShowNfoMetadata? LoadedBaseline { get; }

    internal bool IsSaved { get; set; }

    private bool MatchesLoadedBaseline(ShowNfoMetadata baseline)
    {
        return string.Equals(baseline.Title, Metadata.Title, StringComparison.Ordinal)
            && baseline.Year == Metadata.Year
            && string.Equals(baseline.Plot, Metadata.Plot, StringComparison.Ordinal);
    }

    private sealed record ShowEditableSnapshot(string Title, int? Year, string? Plot)
    {
        public static ShowEditableSnapshot From(ShowMetadata metadata)
        {
            return new ShowEditableSnapshot(metadata.Title, metadata.Year, metadata.Plot);
        }

        public bool Matches(ShowMetadata metadata)
        {
            return string.Equals(Title, metadata.Title, StringComparison.Ordinal)
                && Year == metadata.Year
                && string.Equals(Plot, metadata.Plot, StringComparison.Ordinal);
        }
    }
}

public sealed class WorkspaceEpisode
{
    private EpisodeEditableSnapshot editableBaseline;

    internal WorkspaceEpisode(
        EpisodeMetadata metadata,
        string mediaFilePath,
        string nfoFilePath,
        NfoDocumentLoadResult<EpisodeNfoMetadata> loadResult)
    {
        Id = Guid.NewGuid();
        Metadata = metadata;
        MediaFilePath = mediaFilePath;
        NfoFilePath = nfoFilePath;
        LoadStatus = loadResult.Status;
        InitialSnapshot = loadResult.Snapshot;
        LoadedBaseline = loadResult.Metadata;
        Warnings = loadResult.Warnings;
        editableBaseline = EpisodeEditableSnapshot.From(metadata);
    }

    public Guid Id { get; }

    public string MediaFileName => Metadata.VideoFileName;

    public string NfoFilePath { get; }

    public string Title => Metadata.Title;

    public int? SeasonNumber => Metadata.SeasonNumber;

    public int? EpisodeNumber => Metadata.EpisodeNumber;

    public DateOnly? AiredDate => Metadata.AiredDate;

    public string? Plot => Metadata.Plot;

    public int? DayNumber => Metadata.FilenameInfo.DayNumber;

    public int? PartNumber => Metadata.FilenameInfo.PartNumber;

    public bool IsGrouped => Metadata.FilenameInfo.IsGrouped;

    public NfoDocumentLoadStatus LoadStatus { get; }

    public IReadOnlyList<NfoLoadWarning> Warnings { get; }

    public bool IsRebuildRequested { get; internal set; }

    public bool IsDirty
    {
        get
        {
            if (IsSaved)
            {
                return false;
            }

            if (LoadStatus == NfoDocumentLoadStatus.Missing || IsRebuildRequested)
            {
                return true;
            }

            return LoadStatus == NfoDocumentLoadStatus.Valid
                && LoadedBaseline is not null
                ? !MatchesLoadedBaseline(LoadedBaseline)
                : !editableBaseline.Matches(Metadata);
        }
    }

    internal EpisodeMetadata Metadata { get; }

    internal string MediaFilePath { get; }

    internal NfoFileSnapshot? InitialSnapshot { get; }

    internal EpisodeNfoMetadata? LoadedBaseline { get; }

    internal bool IsSaved { get; set; }

    internal void CaptureEditableBaseline()
    {
        editableBaseline = EpisodeEditableSnapshot.From(Metadata);
    }

    private bool MatchesLoadedBaseline(EpisodeNfoMetadata baseline)
    {
        return string.Equals(baseline.Title, Metadata.Title, StringComparison.Ordinal)
            && baseline.SeasonNumber == Metadata.SeasonNumber
            && baseline.EpisodeNumber == Metadata.EpisodeNumber
            && baseline.AiredDate == Metadata.AiredDate
            && string.Equals(baseline.Plot, Metadata.Plot, StringComparison.Ordinal);
    }

    private sealed record EpisodeEditableSnapshot(
        string Title,
        int? SeasonNumber,
        int? EpisodeNumber,
        DateOnly? AiredDate,
        string? Plot)
    {
        public static EpisodeEditableSnapshot From(EpisodeMetadata metadata)
        {
            return new EpisodeEditableSnapshot(
                metadata.Title,
                metadata.SeasonNumber,
                metadata.EpisodeNumber,
                metadata.AiredDate,
                metadata.Plot);
        }

        public bool Matches(EpisodeMetadata metadata)
        {
            return string.Equals(Title, metadata.Title, StringComparison.Ordinal)
                && SeasonNumber == metadata.SeasonNumber
                && EpisodeNumber == metadata.EpisodeNumber
                && AiredDate == metadata.AiredDate
                && string.Equals(Plot, metadata.Plot, StringComparison.Ordinal);
        }
    }
}

public sealed class WorkspaceDayGroup
{
    internal WorkspaceDayGroup(DayGroup group, IEnumerable<Guid> episodeIds)
    {
        Id = Guid.NewGuid();
        Group = group;
        EpisodeIds = Array.AsReadOnly(episodeIds.ToArray());
    }

    public Guid Id { get; }

    public int DayNumber => Group.DayNumber;

    public IReadOnlyList<Guid> EpisodeIds { get; }

    public DayDateValueKind LoadedValueKind => Group.DateState.LoadedValueKind;

    public DateOnly? LoadedValue => Group.DateState.LoadedValue;

    public DayDateValueKind CurrentValueKind => Group.DateState.CurrentValueKind;

    public DateOnly? CurrentValue => Group.DateState.CurrentValue;

    public DayDateEditKind EditKind => Group.DateState.EditKind;

    public bool IsDirty => Group.DateState.HasChanges;

    internal DayGroup Group { get; }
}

public sealed record WorkspaceManagedImage(
    string FileName,
    ImageInspectionStatus InspectionStatus,
    int? PixelWidth,
    int? PixelHeight);

public sealed class WorkspaceImage
{
    internal WorkspaceImage(ImageEditState state)
    {
        Id = Guid.NewGuid();
        State = state;
    }

    public Guid Id { get; }

    public ImageAssetPurpose Purpose => State.Purpose;

    public ImageEditIntentKind IntentKind => State.Intent.Kind;

    public bool IsDirty => !IsSaved && State.Intent.Kind != ImageEditIntentKind.Keep;

    public IReadOnlyList<WorkspaceManagedImage> CurrentAssets => Array.AsReadOnly(
        State.CurrentAssets.Select(static asset => new WorkspaceManagedImage(
            asset.FileName,
            asset.Inspection.Status,
            asset.Inspection.PixelWidth,
            asset.Inspection.PixelHeight)).ToArray());

    internal ImageEditState State { get; set; }

    internal bool IsSaved { get; set; }
}

public sealed class ConcertWorkspace
{
    private readonly Guid ownerId;
    private readonly Dictionary<Guid, WorkspaceEpisode> episodesById;
    private readonly Dictionary<EpisodeMetadata, WorkspaceEpisode> episodesByMetadata;
    private readonly Dictionary<Guid, WorkspaceDayGroup> dayGroupsById;
    private IReadOnlyList<ValidationIssue> validationIssues;

    internal ConcertWorkspace(
        Guid ownerId,
        string rootPath,
        ConcertEditSession session,
        WorkspaceShow show,
        IEnumerable<WorkspaceEpisode> episodes,
        ImageSessionState imageSession,
        IEnumerable<string> mediaFileNames,
        IEnumerable<ValidationIssue> numberingIssues,
        IEnumerable<ValidationIssue> validationIssues,
        IEnumerable<ConcertWorkspaceProblem> problems)
    {
        this.ownerId = ownerId;
        RootPath = rootPath;
        Session = session;
        Show = show;
        WorkspaceEpisode[] episodeSnapshot = episodes.ToArray();
        Episodes = Array.AsReadOnly(episodeSnapshot);
        episodesById = episodeSnapshot.ToDictionary(static episode => episode.Id);
        episodesByMetadata = episodeSnapshot.ToDictionary(static episode => episode.Metadata);
        DayGroups = Array.AsReadOnly(session.DayGroups.Select(group =>
            new WorkspaceDayGroup(
                group,
                group.Episodes.Select(episode => episodesByMetadata[episode].Id)))
            .ToArray());
        dayGroupsById = DayGroups.ToDictionary(static group => group.Id);
        Poster = new WorkspaceImage(imageSession.Poster);
        Fanart = new WorkspaceImage(imageSession.Fanart);
        UnmanagedImageFileNames = Array.AsReadOnly(
            imageSession.UnmanagedNotices.Select(static notice => notice.FileName).ToArray());
        InitialMediaFileNames = mediaFileNames.ToHashSet(StringComparer.OrdinalIgnoreCase);
        NumberingIssues = Array.AsReadOnly(numberingIssues.ToArray());
        this.validationIssues = Array.AsReadOnly(validationIssues.ToArray());
        Problems = Array.AsReadOnly(problems.ToArray());
        Id = Guid.NewGuid();
        DirectoryName = Path.GetFileName(rootPath);
    }

    public Guid Id { get; }

    public string DirectoryName { get; }

    public string ConcertDirectory => RootPath;

    public WorkspaceShow Show { get; }

    public IReadOnlyList<WorkspaceEpisode> Episodes { get; }

    public IReadOnlyList<WorkspaceDayGroup> DayGroups { get; }

    public IReadOnlyList<WorkspaceEpisode> UngroupedEpisodes => Array.AsReadOnly(
        Episodes.Where(static episode => !episode.IsGrouped).ToArray());

    public WorkspaceImage Poster { get; }

    public WorkspaceImage Fanart { get; }

    public IReadOnlyList<string> UnmanagedImageFileNames { get; }

    public IReadOnlyList<ValidationIssue> ValidationIssues => validationIssues;

    public IReadOnlyList<ConcertWorkspaceProblem> Problems { get; }

    public bool IsDirty => Show.IsDirty
        || Episodes.Any(static episode => episode.IsDirty)
        || Poster.IsDirty
        || Fanart.IsDirty;

    public bool RequiresReload { get; internal set; }

    public bool CanEdit => !HasCommittedItems && !RequiresReload;

    public int LatestSaveAttemptNumber => LatestSaveResult?.AttemptNumber ?? 0;

    internal string RootPath { get; }

    internal ConcertEditSession Session { get; }

    internal HashSet<string> InitialMediaFileNames { get; }

    internal IReadOnlyList<ValidationIssue> NumberingIssues { get; set; }

    internal ConcertSavePlan? CurrentSavePlan { get; set; }

    internal ConcertSaveBatchResult? LatestSaveResult { get; set; }

    internal bool HasCommittedItems { get; set; }

    internal SemaphoreSlim OperationGate { get; } = new(1, 1);

    internal bool IsOwnedBy(Guid serviceId) => ownerId == serviceId;

    internal WorkspaceEpisode GetEpisode(Guid episodeId)
    {
        return episodesById.TryGetValue(episodeId, out WorkspaceEpisode? episode)
            ? episode
            : throw new ArgumentException(
                "The episode identity does not belong to this workspace.",
                nameof(episodeId));
    }

    internal WorkspaceDayGroup GetDayGroup(Guid groupId)
    {
        return dayGroupsById.TryGetValue(groupId, out WorkspaceDayGroup? group)
            ? group
            : throw new ArgumentException(
                "The DAY group identity does not belong to this workspace.",
                nameof(groupId));
    }

    internal WorkspaceImage GetImage(ImageAssetPurpose purpose)
    {
        return purpose switch
        {
            ImageAssetPurpose.Poster => Poster,
            ImageAssetPurpose.Fanart => Fanart,
            _ => throw new ArgumentOutOfRangeException(nameof(purpose)),
        };
    }

    internal ImageSessionState CreateImageSession()
    {
        return new ImageSessionState(
            Poster.State,
            Fanart.State,
            UnmanagedImageFileNames.Select(static fileName =>
                new ImageUnmanagedAssetNotice(fileName)));
    }

    internal void SetValidationIssues(IEnumerable<ValidationIssue> issues)
    {
        validationIssues = Array.AsReadOnly(issues.ToArray());
    }

    internal Guid GetItemId(ConcertSaveItemKey itemKey)
    {
        return itemKey.Kind switch
        {
            ConcertSaveItemKind.ShowNfo => Show.Id,
            ConcertSaveItemKind.EpisodeNfo when itemKey.Index < Episodes.Count =>
                Episodes[itemKey.Index].Id,
            ConcertSaveItemKind.Poster => Poster.Id,
            ConcertSaveItemKind.Fanart => Fanart.Id,
            _ => throw new InvalidOperationException(
                "The save item does not belong to this workspace."),
        };
    }

    internal bool TryGetSaveItemKey(Guid itemId, out ConcertSaveItemKey itemKey)
    {
        if (itemId == Show.Id)
        {
            itemKey = new ConcertSaveItemKey(ConcertSaveItemKind.ShowNfo);
            return true;
        }

        for (int index = 0; index < Episodes.Count; index++)
        {
            if (Episodes[index].Id == itemId)
            {
                itemKey = new ConcertSaveItemKey(
                    ConcertSaveItemKind.EpisodeNfo,
                    index);
                return true;
            }
        }

        if (itemId == Poster.Id)
        {
            itemKey = new ConcertSaveItemKey(ConcertSaveItemKind.Poster);
            return true;
        }

        if (itemId == Fanart.Id)
        {
            itemKey = new ConcertSaveItemKey(ConcertSaveItemKind.Fanart);
            return true;
        }

        itemKey = default;
        return false;
    }

    internal void MarkSaved(ConcertSaveItemKey itemKey)
    {
        switch (itemKey.Kind)
        {
            case ConcertSaveItemKind.ShowNfo:
                Show.IsSaved = true;
                break;
            case ConcertSaveItemKind.EpisodeNfo when itemKey.Index < Episodes.Count:
                Episodes[itemKey.Index].IsSaved = true;
                break;
            case ConcertSaveItemKind.Poster:
                Poster.IsSaved = true;
                break;
            case ConcertSaveItemKind.Fanart:
                Fanart.IsSaved = true;
                break;
            default:
                throw new InvalidOperationException(
                    "The save item does not belong to this workspace.");
        }
    }
}
