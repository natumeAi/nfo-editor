namespace LiveNfoEditor.Core.Nfo;

public sealed class NfoDocumentLoadResult<TMetadata>
    where TMetadata : class
{
    internal NfoDocumentLoadResult(
        NfoDocumentLoadStatus status,
        TMetadata? metadata,
        NfoDocumentFormat? format,
        IReadOnlyList<NfoLoadWarning> warnings)
    {
        Status = status;
        Metadata = metadata;
        Format = format;
        Warnings = warnings;
    }

    public NfoDocumentLoadStatus Status { get; }

    public bool IsValid => Status == NfoDocumentLoadStatus.Valid;

    public TMetadata? Metadata { get; }

    public NfoDocumentFormat? Format { get; }

    public IReadOnlyList<NfoLoadWarning> Warnings { get; }
}
