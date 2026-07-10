namespace LiveNfoEditor.Core.Nfo;

public interface INfoDocumentService
{
    Task<NfoDocumentLoadResult<ShowNfoMetadata>> LoadShowAsync(
        string nfoFilePath,
        CancellationToken cancellationToken);

    Task<NfoDocumentLoadResult<EpisodeNfoMetadata>> LoadEpisodeAsync(
        string nfoFilePath,
        CancellationToken cancellationToken);
}
