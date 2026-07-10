using LiveNfoEditor.Core.Nfo;

namespace LiveNfoEditor.Infrastructure.Nfo;

public sealed class NfoRebuildService : INfoRebuildService
{
    private readonly INfoDocumentService documentService;
    private readonly INfoFileSaveService fileSaveService;

    public NfoRebuildService(
        INfoDocumentService documentService,
        INfoFileSaveService fileSaveService)
    {
        ArgumentNullException.ThrowIfNull(documentService);
        ArgumentNullException.ThrowIfNull(fileSaveService);

        this.documentService = documentService;
        this.fileSaveService = fileSaveService;
    }

    public Task<NfoSaveResult> RebuildShowAsync(
        string concertRootPath,
        string targetFilePath,
        ShowNfoMetadata metadata,
        NfoFileSnapshot expectedSnapshot,
        NfoSaveConflictResolution conflictResolution,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        return RebuildAsync(
            concertRootPath,
            targetFilePath,
            NfoDocumentKind.Show,
            () => documentService.CreateShowCandidate(metadata),
            expectedSnapshot,
            conflictResolution,
            cancellationToken);
    }

    public Task<NfoSaveResult> RebuildEpisodeAsync(
        string concertRootPath,
        string targetFilePath,
        EpisodeNfoMetadata metadata,
        NfoFileSnapshot expectedSnapshot,
        NfoSaveConflictResolution conflictResolution,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        return RebuildAsync(
            concertRootPath,
            targetFilePath,
            NfoDocumentKind.Episode,
            () => documentService.CreateEpisodeCandidate(metadata),
            expectedSnapshot,
            conflictResolution,
            cancellationToken);
    }

    private async Task<NfoSaveResult> RebuildAsync(
        string concertRootPath,
        string targetFilePath,
        NfoDocumentKind documentKind,
        Func<NfoDocumentChangeResult> createCandidate,
        NfoFileSnapshot expectedSnapshot,
        NfoSaveConflictResolution conflictResolution,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(concertRootPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(targetFilePath);
        ArgumentNullException.ThrowIfNull(expectedSnapshot);

        if (cancellationToken.IsCancellationRequested)
        {
            return NfoSaveResult.Create(NfoSaveStatus.Canceled);
        }

        NfoDocumentChangeResult candidate;
        try
        {
            candidate = createCandidate();
        }
        catch (ArgumentException)
        {
            return NfoSaveResult.Create(NfoSaveStatus.InvalidCandidate);
        }

        NfoDocumentChangeResult rebasedCandidate =
            NfoDocumentChangeResult.CreateSuccess(
                candidate.Status,
                candidate.CandidateContent,
                candidate.CandidateFormat!,
                candidate.Warnings,
                expectedSnapshot);
        var request = new NfoSaveRequest(
            concertRootPath,
            targetFilePath,
            documentKind,
            rebasedCandidate,
            expectedSnapshot,
            conflictResolution);
        return await fileSaveService.SaveAsync(
            request,
            cancellationToken).ConfigureAwait(false);
    }
}
