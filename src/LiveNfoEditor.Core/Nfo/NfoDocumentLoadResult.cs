namespace LiveNfoEditor.Core.Nfo;

public sealed class NfoDocumentLoadResult<TMetadata>
    where TMetadata : class
{
    internal NfoDocumentLoadResult(
        NfoDocumentLoadStatus status,
        TMetadata? metadata,
        NfoDocumentFormat? format,
        NfoFileSnapshot? snapshot,
        IReadOnlyList<NfoLoadWarning> warnings)
    {
        Status = status;
        Metadata = metadata;
        Format = format;
        Snapshot = snapshot;
        Warnings = warnings;
    }

    public NfoDocumentLoadStatus Status { get; }

    public bool IsValid => Status == NfoDocumentLoadStatus.Valid;

    public TMetadata? Metadata { get; }

    public NfoDocumentFormat? Format { get; }

    public NfoFileSnapshot? Snapshot { get; }

    public IReadOnlyList<NfoLoadWarning> Warnings { get; }
}
