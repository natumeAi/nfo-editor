using LiveNfoEditor.Core.Nfo;

namespace LiveNfoEditor.Core.Tests;

public sealed class NfoSaveContractTests
{
    [Fact]
    public void ExistingSnapshotNormalizesTimestampAndHash()
    {
        var localTimestamp = new DateTimeOffset(
            2025,
            2,
            3,
            4,
            5,
            6,
            TimeSpan.FromHours(8));

        NfoFileSnapshot snapshot = NfoFileSnapshot.CreateExisting(
            123,
            localTimestamp,
            new string('a', 64));

        Assert.True(snapshot.Exists);
        Assert.Equal(123, snapshot.Length);
        Assert.Equal(localTimestamp.ToUniversalTime(), snapshot.LastWriteTimeUtc);
        Assert.Equal(new string('A', 64), snapshot.Sha256Hash);
    }

    [Fact]
    public void MissingSnapshotContainsNoFileDetails()
    {
        NfoFileSnapshot snapshot = NfoFileSnapshot.Missing;

        Assert.False(snapshot.Exists);
        Assert.Null(snapshot.Length);
        Assert.Null(snapshot.LastWriteTimeUtc);
        Assert.Null(snapshot.Sha256Hash);
    }

    [Theory]
    [InlineData(-1, null)]
    [InlineData(1, "ABC")]
    public void ExistingSnapshotRejectsInvalidDetails(long length, string? hash)
    {
        Assert.ThrowsAny<ArgumentException>(
            () => NfoFileSnapshot.CreateExisting(
                length,
                DateTimeOffset.UnixEpoch,
                hash!));
    }

    [Fact]
    public void FileContentDefensivelyCopiesBytes()
    {
        byte[] bytes = [1, 2, 3];
        var content = new NfoFileContent(bytes, DateTimeOffset.UnixEpoch);

        bytes[0] = 9;

        Assert.Equal([1, 2, 3], content.Content.ToArray());
        Assert.Equal(3, content.Length);
    }

    [Fact]
    public void ConflictSaveResultExposesOnlyConflictRecoveryActions()
    {
        NfoSaveResult result = NfoSaveResult.Create(
            NfoSaveStatus.Conflict,
            NfoTargetState.Existing,
            conflictStatus: NfoFileConflictStatus.ContentChanged);

        Assert.False(result.IsSuccess);
        Assert.Equal(
            [
                NfoSaveRecoveryAction.Reload,
                NfoSaveRecoveryAction.CancelSave,
                NfoSaveRecoveryAction.ForceOverwrite,
            ],
            result.RecoveryActions);
    }

    [Fact]
    public void FailureSaveResultDoesNotExposePathOrExceptionDetails()
    {
        NfoSaveResult result = NfoSaveResult.Create(
            NfoSaveStatus.ReplaceFailed,
            NfoTargetState.Existing,
            NfoTemporaryFileStage.Closed,
            NfoTargetWriteOutcome.Unknown,
            NfoTemporaryFileCleanupStatus.Failed);

        Assert.Equal(NfoSaveStatus.ReplaceFailed, result.Status);
        Assert.Equal(NfoTargetWriteOutcome.Unknown, result.TargetWriteOutcome);
        Assert.Equal(NfoTemporaryFileCleanupStatus.Failed, result.CleanupStatus);
        Assert.Equal([NfoSaveRecoveryAction.Retry], result.RecoveryActions);
    }

    [Fact]
    public void SaveResultRejectsContradictoryCommittedState()
    {
        Assert.Throws<ArgumentException>(
            () => NfoSaveResult.Create(NfoSaveStatus.Saved));
        Assert.Throws<ArgumentException>(
            () => NfoSaveResult.Create(
                NfoSaveStatus.ReplaceFailed,
                NfoTargetState.Existing,
                NfoTemporaryFileStage.Closed));
        Assert.Throws<ArgumentException>(
            () => NfoSaveResult.Create(
                NfoSaveStatus.Canceled,
                targetWriteOutcome: NfoTargetWriteOutcome.Moved));
    }

    [Fact]
    public void ConflictResultRejectsContradictoryTargetState()
    {
        Assert.Throws<ArgumentException>(
            () => new NfoFileConflictResult(
                NfoFileConflictStatus.Unchanged,
                NfoTargetState.Unknown));
        Assert.Throws<ArgumentException>(
            () => new NfoFileConflictResult(
                NfoFileConflictStatus.TargetDeleted,
                NfoTargetState.Existing));
        Assert.Throws<ArgumentException>(
            () => new NfoFileConflictResult(
                NfoFileConflictStatus.ContentChanged,
                NfoTargetState.Existing));
    }
}
