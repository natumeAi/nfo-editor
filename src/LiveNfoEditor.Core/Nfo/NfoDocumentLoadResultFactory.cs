using System.Collections.ObjectModel;

namespace LiveNfoEditor.Core.Nfo;

public static class NfoDocumentLoadResult
{
    public static NfoDocumentLoadResult<TMetadata> CreateValid<TMetadata>(
        TMetadata metadata,
        NfoDocumentFormat format,
        IEnumerable<NfoLoadWarning>? warnings = null)
        where TMetadata : class
    {
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(format);

        NfoLoadWarning[] warningSnapshot = [.. warnings ?? []];
        return new NfoDocumentLoadResult<TMetadata>(
            NfoDocumentLoadStatus.Valid,
            metadata,
            format,
            Array.AsReadOnly(warningSnapshot));
    }

    public static NfoDocumentLoadResult<TMetadata> CreateFailure<TMetadata>(
        NfoDocumentLoadStatus status)
        where TMetadata : class
    {
        if (status == NfoDocumentLoadStatus.Valid)
        {
            throw new ArgumentException(
                "A failure result cannot use the valid status.",
                nameof(status));
        }

        return new NfoDocumentLoadResult<TMetadata>(
            status,
            metadata: null,
            format: null,
            ReadOnlyCollection<NfoLoadWarning>.Empty);
    }
}
