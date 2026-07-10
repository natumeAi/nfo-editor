using LiveNfoEditor.Core.Nfo;
using LiveNfoEditor.Core.Saving;

namespace LiveNfoEditor.Core.Tests;

public sealed class NfoSaveProblemMapperTests
{
    private static readonly NfoSaveItemKey ItemKey = new(
        NfoDocumentKind.Show,
        index: 0);

    [Theory]
    [InlineData(
        NfoCandidateValidationStatus.MalformedXml,
        NfoSaveProblemCode.MalformedXml)]
    [InlineData(
        NfoCandidateValidationStatus.UnexpectedRootElement,
        NfoSaveProblemCode.UnexpectedRootElement)]
    [InlineData(
        NfoCandidateValidationStatus.NamespaceNotSupported,
        NfoSaveProblemCode.NamespaceNotSupported)]
    [InlineData(
        NfoCandidateValidationStatus.UnsupportedEncoding,
        NfoSaveProblemCode.UnsupportedEncoding)]
    [InlineData(
        NfoCandidateValidationStatus.InvalidMetadata,
        NfoSaveProblemCode.InvalidMetadata)]
    public void PreflightMapsXmlAndMetadataWithoutPathOrContent(
        NfoCandidateValidationStatus validationStatus,
        NfoSaveProblemCode expectedCode)
    {
        NfoSaveRequest request = CreateRequest();
        var preflight = new NfoSavePreflightResult(
            NfoSavePreflightStatus.InvalidCandidate,
            validationStatus);

        NfoSaveProblem problem = Assert.Single(
            new NfoSaveProblemMapper().MapPreflight(ItemKey, request, preflight));

        Assert.Equal(expectedCode, problem.Code);
        Assert.Equal(NfoSaveProblemScope.Item, problem.Scope);
        Assert.Equal(ItemKey, problem.ItemKey);
        Assert.DoesNotContain(
            problem.GetType().GetProperties(),
            property => property.PropertyType == typeof(string)
                || property.PropertyType == typeof(Exception)
                || property.PropertyType == typeof(byte[]));
    }

    [Fact]
    public void ConflictMappingPreservesStructuredRecoveryActions()
    {
        NfoSaveResult result = NfoSaveResult.Create(
            NfoSaveStatus.Conflict,
            NfoTargetState.Existing,
            conflictStatus: NfoFileConflictStatus.ContentChanged);

        NfoSaveProblem problem = Assert.Single(
            new NfoSaveProblemMapper().MapSaveResult(ItemKey, result));

        Assert.Equal(NfoSaveProblemCode.ExternalContentChanged, problem.Code);
        Assert.Equal(
            [
                NfoSaveRecoveryAction.Reload,
                NfoSaveRecoveryAction.CancelSave,
                NfoSaveRecoveryAction.ForceOverwrite,
            ],
            problem.RecoveryActions);
    }

    [Fact]
    public void CleanupFailureAddsProblemWithoutReplacingPrimaryFailure()
    {
        NfoSaveResult result = NfoSaveResult.Create(
            NfoSaveStatus.ReplaceFailed,
            NfoTargetState.Existing,
            NfoTemporaryFileStage.Closed,
            NfoTargetWriteOutcome.Unknown,
            NfoTemporaryFileCleanupStatus.Failed);

        IReadOnlyList<NfoSaveProblem> problems =
            new NfoSaveProblemMapper().MapSaveResult(ItemKey, result);

        Assert.Collection(
            problems,
            problem => Assert.Equal(NfoSaveProblemCode.ReplaceFailed, problem.Code),
            problem => Assert.Equal(
                NfoSaveProblemCode.TemporaryFileCleanupFailed,
                problem.Code));
    }

    [Fact]
    public void InvalidPathMapsToFolderSelectionWithoutEchoingPath()
    {
        NfoSaveProblem problem = Assert.Single(
            new NfoSaveProblemMapper().MapPreflight(
                ItemKey,
                CreateRequest(),
                new NfoSavePreflightResult(NfoSavePreflightStatus.InvalidPath)));

        Assert.Equal(NfoSaveProblemCode.InvalidPath, problem.Code);
        Assert.Equal([NfoSaveRecoveryAction.SelectFolder], problem.RecoveryActions);
    }

    [Fact]
    public void MissingCandidateSourceRequiresReloadBeforeBuildingANewPlan()
    {
        NfoFileSnapshot snapshot = NfoFileSnapshot.CreateExisting(
            length: 3,
            DateTimeOffset.UnixEpoch,
            new string('A', 64));
        NfoDocumentChangeResult candidate = NfoDocumentChangeResult.CreateSuccess(
            NfoDocumentChangeStatus.Updated,
            new byte[] { 1, 2, 3 },
            new NfoDocumentFormat(
                NfoTextEncoding.Utf8,
                HasByteOrderMark: false,
                NfoNewLineStyle.None));
        var request = new NfoSaveRequest(
            @"X:\Concert",
            @"X:\Concert\tvshow.nfo",
            NfoDocumentKind.Show,
            candidate,
            snapshot);

        NfoSaveProblem problem = Assert.Single(
            new NfoSaveProblemMapper().MapPreflight(
                ItemKey,
                request,
                new NfoSavePreflightResult(
                    NfoSavePreflightStatus.InvalidCandidate)));

        Assert.Equal(NfoSaveProblemCode.CandidateSourceUnavailable, problem.Code);
        Assert.Equal([NfoSaveRecoveryAction.Reload], problem.RecoveryActions);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void NotAttemptedOffersRetryOnlyWhenThePlanCanBeRetried(
        bool retryAvailable)
    {
        NfoSaveProblem problem = new NfoSaveProblemMapper().CreateNotAttempted(
            ItemKey,
            retryAvailable);

        Assert.Equal(NfoSaveProblemCode.NotAttempted, problem.Code);
        if (retryAvailable)
        {
            Assert.Equal([NfoSaveRecoveryAction.Retry], problem.RecoveryActions);
        }
        else
        {
            Assert.Empty(problem.RecoveryActions);
        }
    }

    private static NfoSaveRequest CreateRequest()
    {
        NfoFileSnapshot snapshot = NfoFileSnapshot.CreateExisting(
            length: 3,
            DateTimeOffset.UnixEpoch,
            new string('A', 64));
        NfoDocumentChangeResult candidate = NfoDocumentChangeResult.CreateSuccess(
            NfoDocumentChangeStatus.Updated,
            new byte[] { 1, 2, 3 },
            new NfoDocumentFormat(
                NfoTextEncoding.Utf8,
                HasByteOrderMark: false,
                NfoNewLineStyle.None),
            sourceSnapshot: snapshot);
        return new NfoSaveRequest(
            @"\\private-server\secret-share",
            @"\\private-server\secret-share\tvshow.nfo",
            NfoDocumentKind.Show,
            candidate,
            snapshot);
    }
}
