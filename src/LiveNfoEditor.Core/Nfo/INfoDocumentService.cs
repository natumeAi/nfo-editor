namespace LiveNfoEditor.Core.Nfo;

public interface INfoDocumentService
{
    NfoCandidateValidationStatus ValidateCandidate(
        NfoDocumentKind documentKind,
        ReadOnlyMemory<byte> candidateContent);

    NfoDocumentChangeResult CreateShowCandidate(ShowNfoMetadata metadata);

    NfoDocumentChangeResult CreateEpisodeCandidate(EpisodeNfoMetadata metadata);

    Task<NfoDocumentLoadResult<ShowNfoMetadata>> LoadShowAsync(
        string nfoFilePath,
        CancellationToken cancellationToken);

    Task<NfoDocumentLoadResult<EpisodeNfoMetadata>> LoadEpisodeAsync(
        string nfoFilePath,
        CancellationToken cancellationToken);

    Task<NfoDocumentChangeResult> CreateShowUpdateCandidateAsync(
        string nfoFilePath,
        ShowNfoUpdate update,
        CancellationToken cancellationToken);

    Task<NfoDocumentChangeResult> CreateEpisodeUpdateCandidateAsync(
        string nfoFilePath,
        EpisodeNfoUpdate update,
        CancellationToken cancellationToken);
}
