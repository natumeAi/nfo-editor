using System.Collections.ObjectModel;

namespace LiveNfoEditor.Core.Nfo;

public static class NfoDocumentLoadResult
{
    public static NfoDocumentLoadResult<TMetadata> CreateValid<TMetadata>(
        TMetadata metadata,
        NfoDocumentFormat format,
        NfoFileSnapshot snapshot,
        IEnumerable<NfoLoadWarning>? warnings = null)
        where TMetadata : class
    {
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(format);
        ArgumentNullException.ThrowIfNull(snapshot);
        if (!snapshot.Exists)
        {
            throw new ArgumentException(
                "A valid NFO document requires an existing file snapshot.",
                nameof(snapshot));
        }

        NfoLoadWarning[] warningSnapshot = [.. warnings ?? []];
        return new NfoDocumentLoadResult<TMetadata>(
            NfoDocumentLoadStatus.Valid,
            metadata,
            format,
            snapshot,
            Array.AsReadOnly(warningSnapshot));
    }

    public static NfoDocumentLoadResult<TMetadata> CreateFailure<TMetadata>(
        NfoDocumentLoadStatus status,
        NfoFileSnapshot? snapshot = null)
        where TMetadata : class
    {
        if (status == NfoDocumentLoadStatus.Valid)
        {
            throw new ArgumentException(
                "A failure result cannot use the valid status.",
                nameof(status));
        }

        if (status == NfoDocumentLoadStatus.Missing
            && snapshot != NfoFileSnapshot.Missing)
        {
            throw new ArgumentException(
                "A missing NFO result requires a missing file snapshot.",
                nameof(snapshot));
        }

        bool requiresExistingSnapshot = status is
            NfoDocumentLoadStatus.MalformedXml or
            NfoDocumentLoadStatus.UnexpectedRootElement or
            NfoDocumentLoadStatus.NamespaceNotSupported or
            NfoDocumentLoadStatus.UnsupportedEncoding;
        if (requiresExistingSnapshot && snapshot?.Exists != true)
        {
            throw new ArgumentException(
                "A parsed NFO failure requires an existing file snapshot.",
                nameof(snapshot));
        }

        if ((status is NfoDocumentLoadStatus.AccessFailed or
                NfoDocumentLoadStatus.Canceled)
            && snapshot is not null)
        {
            throw new ArgumentException(
                "An unread NFO result cannot include a file snapshot.",
                nameof(snapshot));
        }

        return new NfoDocumentLoadResult<TMetadata>(
            status,
            metadata: null,
            format: null,
            snapshot,
            ReadOnlyCollection<NfoLoadWarning>.Empty);
    }
}
