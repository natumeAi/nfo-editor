using System.Collections.ObjectModel;
using LiveNfoEditor.Core.Nfo;

namespace LiveNfoEditor.Core.Saving;

public sealed class NfoSaveProblemMapper : INfoSaveProblemMapper
{
    public IReadOnlyList<NfoSaveProblem> MapPreflight(
        NfoSaveItemKey itemKey,
        NfoSaveRequest request,
        NfoSavePreflightResult preflight)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(preflight);

        if (preflight.Status is
            NfoSavePreflightStatus.Valid or
            NfoSavePreflightStatus.NoChanges)
        {
            return ReadOnlyCollection<NfoSaveProblem>.Empty;
        }

        NfoSaveProblemCode code = preflight.Status switch
        {
            NfoSavePreflightStatus.InvalidPath => NfoSaveProblemCode.InvalidPath,
            NfoSavePreflightStatus.InvalidCandidate => GetCandidateProblemCode(
                request,
                preflight),
            _ => throw new ArgumentOutOfRangeException(nameof(preflight)),
        };

        return Array.AsReadOnly(
            new[]
            {
                CreateItemProblem(itemKey, code, GetRecoveryActions(code)),
            });
    }

    public IReadOnlyList<NfoSaveProblem> MapSaveResult(
        NfoSaveItemKey itemKey,
        NfoSaveResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (result.IsSuccess)
        {
            return ReadOnlyCollection<NfoSaveProblem>.Empty;
        }

        List<NfoSaveProblem> problems = [];
        NfoSaveProblemCode primaryCode = result.Status switch
        {
            NfoSaveStatus.Conflict => GetConflictProblemCode(result.ConflictStatus),
            NfoSaveStatus.InvalidCandidate => NfoSaveProblemCode.InvalidMetadata,
            NfoSaveStatus.InvalidPath => NfoSaveProblemCode.InvalidPath,
            NfoSaveStatus.AccessFailed => NfoSaveProblemCode.AccessFailed,
            NfoSaveStatus.TemporaryFileCreateFailed =>
                NfoSaveProblemCode.TemporaryFileCreateFailed,
            NfoSaveStatus.TemporaryFileWriteFailed =>
                NfoSaveProblemCode.TemporaryFileWriteFailed,
            NfoSaveStatus.TemporaryFileFlushFailed =>
                NfoSaveProblemCode.TemporaryFileFlushFailed,
            NfoSaveStatus.TemporaryFileCloseFailed =>
                NfoSaveProblemCode.TemporaryFileCloseFailed,
            NfoSaveStatus.ReplaceFailed => NfoSaveProblemCode.ReplaceFailed,
            NfoSaveStatus.MoveFailed => NfoSaveProblemCode.MoveFailed,
            NfoSaveStatus.Canceled => NfoSaveProblemCode.Canceled,
            _ => throw new ArgumentOutOfRangeException(nameof(result)),
        };
        problems.Add(CreateItemProblem(
            itemKey,
            primaryCode,
            result.RecoveryActions));

        if (result.CleanupStatus == NfoTemporaryFileCleanupStatus.Failed)
        {
            problems.Add(CreateItemProblem(
                itemKey,
                NfoSaveProblemCode.TemporaryFileCleanupFailed,
                [NfoSaveRecoveryAction.Retry]));
        }

        return problems.AsReadOnly();
    }

    public NfoSaveProblem CreateNotAttempted(
        NfoSaveItemKey itemKey,
        bool retryAvailable)
    {
        return CreateItemProblem(
            itemKey,
            NfoSaveProblemCode.NotAttempted,
            retryAvailable ? [NfoSaveRecoveryAction.Retry] : []);
    }

    private static NfoSaveProblemCode GetCandidateProblemCode(
        NfoSaveRequest request,
        NfoSavePreflightResult preflight)
    {
        if (request.Candidate.IsSuccess
            && request.Candidate.HasChanges
            && request.Candidate.SourceSnapshot is null)
        {
            return NfoSaveProblemCode.CandidateSourceUnavailable;
        }

        if (!request.Candidate.IsSuccess)
        {
            return request.Candidate.Status switch
            {
                NfoDocumentChangeStatus.Missing => NfoSaveProblemCode.CandidateMissing,
                NfoDocumentChangeStatus.MalformedXml => NfoSaveProblemCode.MalformedXml,
                NfoDocumentChangeStatus.UnexpectedRootElement =>
                    NfoSaveProblemCode.UnexpectedRootElement,
                NfoDocumentChangeStatus.NamespaceNotSupported =>
                    NfoSaveProblemCode.NamespaceNotSupported,
                NfoDocumentChangeStatus.UnsupportedEncoding =>
                    NfoSaveProblemCode.UnsupportedEncoding,
                NfoDocumentChangeStatus.InvalidMetadata =>
                    NfoSaveProblemCode.InvalidMetadata,
                NfoDocumentChangeStatus.AccessFailed => NfoSaveProblemCode.AccessFailed,
                NfoDocumentChangeStatus.Canceled => NfoSaveProblemCode.Canceled,
                _ => NfoSaveProblemCode.InvalidMetadata,
            };
        }

        return preflight.CandidateValidationStatus switch
        {
            NfoCandidateValidationStatus.MalformedXml =>
                NfoSaveProblemCode.MalformedXml,
            NfoCandidateValidationStatus.UnexpectedRootElement =>
                NfoSaveProblemCode.UnexpectedRootElement,
            NfoCandidateValidationStatus.NamespaceNotSupported =>
                NfoSaveProblemCode.NamespaceNotSupported,
            NfoCandidateValidationStatus.UnsupportedEncoding =>
                NfoSaveProblemCode.UnsupportedEncoding,
            _ => NfoSaveProblemCode.InvalidMetadata,
        };
    }

    private static NfoSaveProblemCode GetConflictProblemCode(
        NfoFileConflictStatus? conflictStatus)
    {
        return conflictStatus switch
        {
            NfoFileConflictStatus.TargetCreated =>
                NfoSaveProblemCode.ExternalTargetCreated,
            NfoFileConflictStatus.TargetDeleted =>
                NfoSaveProblemCode.ExternalTargetDeleted,
            NfoFileConflictStatus.LengthChanged =>
                NfoSaveProblemCode.ExternalLengthChanged,
            NfoFileConflictStatus.LastWriteTimeChanged =>
                NfoSaveProblemCode.ExternalLastWriteTimeChanged,
            NfoFileConflictStatus.ContentChanged =>
                NfoSaveProblemCode.ExternalContentChanged,
            _ => throw new ArgumentOutOfRangeException(nameof(conflictStatus)),
        };
    }

    private static ReadOnlyCollection<NfoSaveRecoveryAction> GetRecoveryActions(
        NfoSaveProblemCode code)
    {
        return code switch
        {
            NfoSaveProblemCode.MalformedXml or
            NfoSaveProblemCode.UnexpectedRootElement or
            NfoSaveProblemCode.NamespaceNotSupported or
            NfoSaveProblemCode.UnsupportedEncoding =>
                Array.AsReadOnly(
                    new[]
                    {
                        NfoSaveRecoveryAction.Reload,
                        NfoSaveRecoveryAction.Rebuild,
                    }),
            NfoSaveProblemCode.InvalidMetadata =>
                Array.AsReadOnly(new[] { NfoSaveRecoveryAction.ReviewMetadata }),
            NfoSaveProblemCode.InvalidPath =>
                Array.AsReadOnly(new[] { NfoSaveRecoveryAction.SelectFolder }),
            NfoSaveProblemCode.CandidateSourceUnavailable or
            NfoSaveProblemCode.CandidateMissing =>
                Array.AsReadOnly(new[] { NfoSaveRecoveryAction.Reload }),
            NfoSaveProblemCode.Canceled =>
                ReadOnlyCollection<NfoSaveRecoveryAction>.Empty,
            _ => Array.AsReadOnly(new[] { NfoSaveRecoveryAction.Retry }),
        };
    }

    private static NfoSaveProblem CreateItemProblem(
        NfoSaveItemKey itemKey,
        NfoSaveProblemCode code,
        IEnumerable<NfoSaveRecoveryAction> recoveryActions)
    {
        return new NfoSaveProblem(
            code,
            NfoSaveProblemScope.Item,
            itemKey,
            recoveryActions);
    }
}
