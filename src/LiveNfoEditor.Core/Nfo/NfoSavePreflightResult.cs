namespace LiveNfoEditor.Core.Nfo;

public sealed record NfoSavePreflightResult
{
    public NfoSavePreflightResult(
        NfoSavePreflightStatus status,
        NfoCandidateValidationStatus? candidateValidationStatus = null)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status));
        }

        if (status != NfoSavePreflightStatus.InvalidCandidate
            && candidateValidationStatus is not null)
        {
            throw new ArgumentException(
                "Only an invalid candidate preflight can expose validation details.",
                nameof(candidateValidationStatus));
        }

        Status = status;
        CandidateValidationStatus = candidateValidationStatus;
    }

    public NfoSavePreflightStatus Status { get; }

    public NfoCandidateValidationStatus? CandidateValidationStatus { get; }

    public bool IsValid => Status == NfoSavePreflightStatus.Valid;
}
