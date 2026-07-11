using LiveNfoEditor.Core.Images;
using LiveNfoEditor.Core.Numbering;

namespace LiveNfoEditor.Core.Workspace;

public interface IConcertWorkspaceService
{
    Task<ConcertWorkspaceLoadResult> LoadAsync(
        string concertDirectory,
        CancellationToken cancellationToken);

    void SetShowTitle(ConcertWorkspace workspace, string title);

    void SetShowYear(ConcertWorkspace workspace, int? year);

    void SetShowPlot(ConcertWorkspace workspace, string? plot);

    void SetEpisodeTitle(
        ConcertWorkspace workspace,
        Guid episodeId,
        string title);

    void SetEpisodePlot(
        ConcertWorkspace workspace,
        Guid episodeId,
        string? plot);

    void SetDayAiredDate(
        ConcertWorkspace workspace,
        Guid dayGroupId,
        DateOnly? airedDate);

    void ResetDayAiredDate(ConcertWorkspace workspace, Guid dayGroupId);

    void SetUngroupedEpisodeAiredDate(
        ConcertWorkspace workspace,
        Guid episodeId,
        DateOnly? airedDate);

    EpisodeRenumberingPreview CreateRenumberingPreview(
        ConcertWorkspace workspace);

    bool TryApplyRenumbering(
        ConcertWorkspace workspace,
        EpisodeRenumberingPreview preview);

    Task<ImageInspectionResult> SelectImageReplacementAsync(
        ConcertWorkspace workspace,
        ImageAssetPurpose purpose,
        string sourceFilePath,
        CancellationToken cancellationToken);

    void RequestImageDeletion(
        ConcertWorkspace workspace,
        ImageAssetPurpose purpose);

    void KeepImage(
        ConcertWorkspace workspace,
        ImageAssetPurpose purpose);

    Task<ImagePreviewResult> CreateImagePreviewAsync(
        ConcertWorkspace workspace,
        ImageAssetPurpose purpose,
        int maximumPixelWidth,
        int maximumPixelHeight,
        CancellationToken cancellationToken);

    bool RequestNfoRebuild(
        ConcertWorkspace workspace,
        Guid documentId);

    Task<ConcertWorkspaceSaveResult> SaveAsync(
        ConcertWorkspace workspace,
        CancellationToken cancellationToken);

    Task<ConcertWorkspaceSaveResult> RetryAsync(
        ConcertWorkspace workspace,
        IEnumerable<Guid> itemIds,
        IEnumerable<Guid>? forceOverwriteItemIds,
        CancellationToken cancellationToken);

    Task<ConcertWorkspaceLoadResult> ReloadAfterPartialImageSaveAsync(
        ConcertWorkspace workspace,
        CancellationToken cancellationToken);
}
