using LiveNfoEditor.Core.Nfo;

namespace LiveNfoEditor.Infrastructure.Nfo;

public sealed class NfoSaveRequestValidator : INfoSaveRequestValidator
{
    private readonly INfoDocumentService documentService;

    public NfoSaveRequestValidator(INfoDocumentService documentService)
    {
        ArgumentNullException.ThrowIfNull(documentService);
        this.documentService = documentService;
    }

    public NfoSavePreflightResult Validate(NfoSaveRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!NfoSavePathValidator.TryNormalize(
            request.ConcertRootPath,
            request.TargetFilePath,
            out _,
            out _))
        {
            return new NfoSavePreflightResult(NfoSavePreflightStatus.InvalidPath);
        }

        if (!request.Candidate.IsSuccess)
        {
            return new NfoSavePreflightResult(
                NfoSavePreflightStatus.InvalidCandidate);
        }

        if (!request.Candidate.HasChanges)
        {
            return new NfoSavePreflightResult(NfoSavePreflightStatus.NoChanges);
        }

        if (request.Candidate.SourceSnapshot is null)
        {
            return new NfoSavePreflightResult(
                NfoSavePreflightStatus.InvalidCandidate);
        }

        NfoCandidateValidationStatus validationStatus =
            documentService.ValidateCandidate(
                request.DocumentKind,
                request.Candidate.CandidateContent);
        return validationStatus == NfoCandidateValidationStatus.Valid
            ? new NfoSavePreflightResult(NfoSavePreflightStatus.Valid)
            : new NfoSavePreflightResult(
                NfoSavePreflightStatus.InvalidCandidate,
                validationStatus);
    }
}
