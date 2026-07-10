using System.Collections.ObjectModel;

namespace LiveNfoEditor.Core.Nfo;

public sealed class NfoDocumentChangeResult
{
    private readonly byte[] candidateContent;

    private NfoDocumentChangeResult(
        NfoDocumentChangeStatus status,
        byte[] candidateContent,
        NfoDocumentFormat? candidateFormat,
        IReadOnlyList<NfoLoadWarning> warnings)
    {
        Status = status;
        this.candidateContent = candidateContent;
        CandidateFormat = candidateFormat;
        Warnings = warnings;
    }

    public NfoDocumentChangeStatus Status { get; }

    public bool IsSuccess => Status is
        NfoDocumentChangeStatus.Created or
        NfoDocumentChangeStatus.Updated or
        NfoDocumentChangeStatus.Unchanged;

    public bool HasChanges => Status is
        NfoDocumentChangeStatus.Created or
        NfoDocumentChangeStatus.Updated;

    public ReadOnlyMemory<byte> CandidateContent => candidateContent;

    public NfoDocumentFormat? CandidateFormat { get; }

    public IReadOnlyList<NfoLoadWarning> Warnings { get; }

    public static NfoDocumentChangeResult CreateSuccess(
        NfoDocumentChangeStatus status,
        ReadOnlyMemory<byte> candidateContent,
        NfoDocumentFormat candidateFormat,
        IEnumerable<NfoLoadWarning>? warnings = null)
    {
        if (status is not NfoDocumentChangeStatus.Created
            and not NfoDocumentChangeStatus.Updated
            and not NfoDocumentChangeStatus.Unchanged)
        {
            throw new ArgumentException(
                "A successful change result must use a success status.",
                nameof(status));
        }

        if (candidateContent.IsEmpty)
        {
            throw new ArgumentException(
                "Candidate content cannot be empty.",
                nameof(candidateContent));
        }

        ArgumentNullException.ThrowIfNull(candidateFormat);
        NfoLoadWarning[] warningSnapshot = [.. warnings ?? []];

        return new NfoDocumentChangeResult(
            status,
            candidateContent.ToArray(),
            candidateFormat,
            Array.AsReadOnly(warningSnapshot));
    }

    public static NfoDocumentChangeResult CreateFailure(
        NfoDocumentChangeStatus status)
    {
        if (status is NfoDocumentChangeStatus.Created
            or NfoDocumentChangeStatus.Updated
            or NfoDocumentChangeStatus.Unchanged)
        {
            throw new ArgumentException(
                "A failed change result cannot use a success status.",
                nameof(status));
        }

        return new NfoDocumentChangeResult(
            status,
            [],
            candidateFormat: null,
            ReadOnlyCollection<NfoLoadWarning>.Empty);
    }
}
