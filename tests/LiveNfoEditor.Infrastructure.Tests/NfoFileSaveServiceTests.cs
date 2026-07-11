using System.Text;
using LiveNfoEditor.Core.Nfo;
using LiveNfoEditor.Infrastructure.Nfo;

namespace LiveNfoEditor.Infrastructure.Tests;

[Trait(TestTraits.TestType, TestTraits.Unit)]
public sealed class NfoFileSaveServiceTests
{
    private static readonly NfoFileSnapshot ExistingSnapshot = CreateSnapshot('A');

    [Fact]
    public async Task ExistingTargetIsReplacedAfterTemporaryFileIsClosed()
    {
        var detector = new RecordingConflictDetector(
            Unchanged(NfoTargetState.Existing),
            Unchanged(NfoTargetState.Existing));
        var operations = new RecordingWriteOperations();
        NfoFileSaveService service = CreateService(detector, operations);

        NfoSaveResult result = await service.SaveAsync(
            CreateRequest(ExistingSnapshot, ExistingSnapshot),
            TestContext.Current.CancellationToken);

        Assert.Equal(NfoSaveStatus.Saved, result.Status);
        Assert.Equal(NfoTargetState.Existing, result.OriginalTargetState);
        Assert.Equal(NfoTemporaryFileStage.Closed, result.TemporaryFileStage);
        Assert.Equal(NfoTargetWriteOutcome.Replaced, result.TargetWriteOutcome);
        Assert.Equal(NfoTemporaryFileCleanupStatus.NotRequired, result.CleanupStatus);
        Assert.Equal(2, detector.CallCount);
        Assert.Equal(1, operations.ReplaceCallCount);
        Assert.Equal(0, operations.MoveCallCount);
        Assert.Equal(
            ["create", "write", "flush", "close", "replace"],
            operations.OperationNames);
        AssertTemporaryPath(operations.TemporaryFilePath);
    }

    [Fact]
    public async Task MissingTargetIsMovedWithoutReplacement()
    {
        var detector = new RecordingConflictDetector(
            Unchanged(NfoTargetState.Missing),
            Unchanged(NfoTargetState.Missing));
        var operations = new RecordingWriteOperations();
        NfoFileSaveService service = CreateService(detector, operations);

        NfoSaveResult result = await service.SaveAsync(
            CreateRequest(NfoFileSnapshot.Missing, NfoFileSnapshot.Missing),
            TestContext.Current.CancellationToken);

        Assert.Equal(NfoSaveStatus.Saved, result.Status);
        Assert.Equal(NfoTargetState.Missing, result.OriginalTargetState);
        Assert.Equal(NfoTargetWriteOutcome.Moved, result.TargetWriteOutcome);
        Assert.Equal(0, operations.ReplaceCallCount);
        Assert.Equal(1, operations.MoveCallCount);
        Assert.Equal(
            ["create", "write", "flush", "close", "move"],
            operations.OperationNames);
    }

    [Fact]
    public async Task CandidateSourceSnapshotMismatchStopsBeforeTemporaryWrite()
    {
        var detector = new RecordingConflictDetector(
            Unchanged(NfoTargetState.Existing));
        var operations = new RecordingWriteOperations();
        NfoFileSaveService service = CreateService(detector, operations);

        NfoSaveResult result = await service.SaveAsync(
            CreateRequest(ExistingSnapshot, CreateSnapshot('B')),
            TestContext.Current.CancellationToken);

        Assert.Equal(NfoSaveStatus.Conflict, result.Status);
        Assert.Equal(NfoFileConflictStatus.ContentChanged, result.ConflictStatus);
        Assert.Equal(
            [
                NfoSaveRecoveryAction.Reload,
                NfoSaveRecoveryAction.CancelSave,
                NfoSaveRecoveryAction.ForceOverwrite,
            ],
            result.RecoveryActions);
        Assert.Equal(0, operations.CreateCallCount);
    }

    [Theory]
    [InlineData(NfoFileConflictStatus.TargetCreated, NfoTargetState.Existing)]
    [InlineData(NfoFileConflictStatus.TargetDeleted, NfoTargetState.Missing)]
    [InlineData(NfoFileConflictStatus.LengthChanged, NfoTargetState.Existing)]
    [InlineData(NfoFileConflictStatus.LastWriteTimeChanged, NfoTargetState.Existing)]
    [InlineData(NfoFileConflictStatus.ContentChanged, NfoTargetState.Existing)]
    public async Task ExternalConflictOffersStructuredRecoveryActions(
        NfoFileConflictStatus conflictStatus,
        NfoTargetState targetState)
    {
        var detector = new RecordingConflictDetector(
            CreateConflict(conflictStatus, targetState));
        var operations = new RecordingWriteOperations();

        NfoSaveResult result = await CreateService(detector, operations).SaveAsync(
            CreateRequest(ExistingSnapshot, ExistingSnapshot),
            TestContext.Current.CancellationToken);

        Assert.Equal(NfoSaveStatus.Conflict, result.Status);
        Assert.Equal(conflictStatus, result.ConflictStatus);
        Assert.Equal(targetState, result.OriginalTargetState);
        Assert.Equal(0, operations.CreateCallCount);
    }

    [Fact]
    public async Task ConflictAfterTemporaryCloseCleansFileWithoutCommitting()
    {
        var detector = new RecordingConflictDetector(
            Unchanged(NfoTargetState.Existing),
            new NfoFileConflictResult(
                NfoFileConflictStatus.ContentChanged,
                NfoTargetState.Existing,
                ExistingSnapshot));
        var operations = new RecordingWriteOperations();

        NfoSaveResult result = await CreateService(detector, operations).SaveAsync(
            CreateRequest(ExistingSnapshot, ExistingSnapshot),
            TestContext.Current.CancellationToken);

        Assert.Equal(NfoSaveStatus.Conflict, result.Status);
        Assert.Equal(NfoTemporaryFileStage.Closed, result.TemporaryFileStage);
        Assert.Equal(NfoTemporaryFileCleanupStatus.Succeeded, result.CleanupStatus);
        Assert.Equal(1, operations.DeleteCallCount);
        Assert.Equal(0, operations.ReplaceCallCount);
        Assert.Equal(0, operations.MoveCallCount);
        Assert.Equal(
            ["create", "write", "flush", "close", "delete"],
            operations.OperationNames);
    }

    [Fact]
    public async Task ForceOverwriteBypassesConflictsButStillUsesCurrentTargetState()
    {
        var detector = new RecordingConflictDetector(
            new NfoFileConflictResult(
                NfoFileConflictStatus.ContentChanged,
                NfoTargetState.Existing,
                ExistingSnapshot),
            new NfoFileConflictResult(
                NfoFileConflictStatus.ContentChanged,
                NfoTargetState.Existing,
                ExistingSnapshot));
        var operations = new RecordingWriteOperations();

        NfoSaveResult result = await CreateService(detector, operations).SaveAsync(
            CreateRequest(
                ExistingSnapshot,
                CreateSnapshot('B'),
                NfoSaveConflictResolution.ForceOverwrite),
            TestContext.Current.CancellationToken);

        Assert.Equal(NfoSaveStatus.Saved, result.Status);
        Assert.Equal(NfoTargetWriteOutcome.Replaced, result.TargetWriteOutcome);
        Assert.Equal(1, operations.ReplaceCallCount);
    }

    [Fact]
    public async Task ForceOverwriteStillRejectsInvalidXmlStructure()
    {
        var detector = new RecordingConflictDetector(
            Unchanged(NfoTargetState.Existing));
        var operations = new RecordingWriteOperations();
        NfoDocumentChangeResult candidate = CreateCandidate(
            ExistingSnapshot,
            "<episodedetails><title>Wrong root</title></episodedetails>");
        var request = new NfoSaveRequest(
            @"X:\Concert",
            @"X:\Concert\tvshow.nfo",
            NfoDocumentKind.Show,
            candidate,
            ExistingSnapshot,
            NfoSaveConflictResolution.ForceOverwrite);

        NfoSaveResult result = await CreateService(detector, operations).SaveAsync(
            request,
            TestContext.Current.CancellationToken);

        Assert.Equal(NfoSaveStatus.InvalidCandidate, result.Status);
        Assert.Equal(0, detector.CallCount);
        Assert.Equal(0, operations.CreateCallCount);
    }

    [Theory]
    [InlineData(@"X:\Outside\tvshow.nfo")]
    [InlineData(@"X:\Concert-Other\tvshow.nfo")]
    [InlineData(@"X:\Concert\entry.mkv")]
    [InlineData(@"X:\Concert\entry.strm")]
    public async Task InvalidOrMediaTargetPathIsRejectedBeforeAnyIo(string targetPath)
    {
        var detector = new RecordingConflictDetector(
            Unchanged(NfoTargetState.Existing));
        var operations = new RecordingWriteOperations();
        var request = new NfoSaveRequest(
            @"X:\Concert",
            targetPath,
            NfoDocumentKind.Show,
            CreateCandidate(ExistingSnapshot),
            ExistingSnapshot);

        NfoSaveResult result = await CreateService(detector, operations).SaveAsync(
            request,
            TestContext.Current.CancellationToken);

        Assert.Equal(NfoSaveStatus.InvalidPath, result.Status);
        Assert.Equal(0, detector.CallCount);
        Assert.Equal(0, operations.CreateCallCount);
    }

    [Fact]
    public async Task CancellationBeforeSaveDoesNotValidateReadOrWrite()
    {
        var detector = new RecordingConflictDetector(
            Unchanged(NfoTargetState.Existing));
        var operations = new RecordingWriteOperations();
        using var cancellationSource = new CancellationTokenSource();
        cancellationSource.Cancel();

        NfoSaveResult result = await CreateService(detector, operations).SaveAsync(
            CreateRequest(ExistingSnapshot, ExistingSnapshot),
            cancellationSource.Token);

        Assert.Equal(NfoSaveStatus.Canceled, result.Status);
        Assert.Equal(0, detector.CallCount);
        Assert.Equal(0, operations.CreateCallCount);
    }

    [Fact]
    public async Task SavesForSameTargetAreSerializedWithinProcess()
    {
        var detector = new BlockingConflictDetector();
        var operations = new RecordingWriteOperations();
        NfoFileSaveService service = CreateService(detector, operations);
        NfoSaveRequest request = CreateRequest(ExistingSnapshot, ExistingSnapshot);

        Task<NfoSaveResult> firstSave = service.SaveAsync(
            request,
            TestContext.Current.CancellationToken);
        await detector.FirstCheckEntered.Task.WaitAsync(
            TestContext.Current.CancellationToken);
        Task<NfoSaveResult> secondSave = service.SaveAsync(
            request,
            TestContext.Current.CancellationToken);

        Task completed = await Task.WhenAny(
            detector.ConcurrentCheckEntered.Task,
            Task.Delay(TimeSpan.FromMilliseconds(150), TestContext.Current.CancellationToken));
        Assert.NotSame(detector.ConcurrentCheckEntered.Task, completed);

        detector.ReleaseFirstCheck.TrySetResult(true);
        NfoSaveResult[] results = await Task.WhenAll(firstSave, secondSave);

        Assert.All(results, result => Assert.Equal(NfoSaveStatus.Saved, result.Status));
        Assert.False(detector.ConcurrentCheckEntered.Task.IsCompleted);
    }

    [Fact]
    public async Task NoChangesReturnsWithoutConflictCheckOrWrite()
    {
        var detector = new RecordingConflictDetector(
            Unchanged(NfoTargetState.Existing));
        var operations = new RecordingWriteOperations();
        NfoDocumentChangeResult candidate = NfoDocumentChangeResult.CreateSuccess(
            NfoDocumentChangeStatus.Unchanged,
            Encoding.UTF8.GetBytes("<tvshow><title>Concert</title></tvshow>"),
            CreateFormat(),
            sourceSnapshot: ExistingSnapshot);
        var request = new NfoSaveRequest(
            @"X:\Concert",
            @"X:\Concert\tvshow.nfo",
            NfoDocumentKind.Show,
            candidate,
            ExistingSnapshot);

        NfoSaveResult result = await CreateService(detector, operations).SaveAsync(
            request,
            TestContext.Current.CancellationToken);

        Assert.Equal(NfoSaveStatus.NoChanges, result.Status);
        Assert.True(result.IsSuccess);
        Assert.Equal(0, detector.CallCount);
        Assert.Equal(0, operations.CreateCallCount);
    }

    [Fact]
    public async Task TemporaryCreateFailureDoesNotDeleteUnownedPath()
    {
        var operations = new RecordingWriteOperations
        {
            CreateException = new IOException("create failed"),
        };

        NfoSaveResult result = await SaveWithOperationsAsync(operations);

        Assert.Equal(NfoSaveStatus.TemporaryFileCreateFailed, result.Status);
        Assert.Equal(NfoTemporaryFileStage.None, result.TemporaryFileStage);
        Assert.Equal(NfoTemporaryFileCleanupStatus.NotRequired, result.CleanupStatus);
        Assert.Equal(0, operations.DeleteCallCount);
        Assert.Equal(["create"], operations.OperationNames);
    }

    [Theory]
    [InlineData("write")]
    [InlineData("flush")]
    [InlineData("close")]
    public async Task TemporaryStageFailureClosesAndCleansTemporaryFile(
        string failureOperation)
    {
        RecordingWriteOperations operations = failureOperation switch
        {
            "write" => new RecordingWriteOperations
            {
                WriteException = new IOException("write failed"),
            },
            "flush" => new RecordingWriteOperations
            {
                FlushException = new IOException("flush failed"),
            },
            "close" => new RecordingWriteOperations
            {
                CloseException = new IOException("close failed"),
            },
            _ => throw new ArgumentOutOfRangeException(nameof(failureOperation)),
        };

        NfoSaveResult result = await SaveWithOperationsAsync(operations);

        NfoSaveStatus expectedStatus = failureOperation switch
        {
            "write" => NfoSaveStatus.TemporaryFileWriteFailed,
            "flush" => NfoSaveStatus.TemporaryFileFlushFailed,
            "close" => NfoSaveStatus.TemporaryFileCloseFailed,
            _ => throw new ArgumentOutOfRangeException(nameof(failureOperation)),
        };
        NfoTemporaryFileStage expectedStage = failureOperation switch
        {
            "write" => NfoTemporaryFileStage.Created,
            "flush" => NfoTemporaryFileStage.ContentWritten,
            "close" => NfoTemporaryFileStage.Flushed,
            _ => throw new ArgumentOutOfRangeException(nameof(failureOperation)),
        };
        string[] expectedOperations = failureOperation == "write"
            ? ["create", "write", "close", "delete"]
            : ["create", "write", "flush", "close", "delete"];

        Assert.Equal(expectedStatus, result.Status);
        Assert.Equal(expectedStage, result.TemporaryFileStage);
        Assert.Equal(NfoTemporaryFileCleanupStatus.Succeeded, result.CleanupStatus);
        Assert.Equal(expectedOperations, operations.OperationNames);
    }

    [Fact]
    public async Task CleanupFailureIsReportedWithoutHidingPrimaryFailure()
    {
        var operations = new RecordingWriteOperations
        {
            WriteException = new IOException("write failed"),
            DeleteException = new IOException("delete failed"),
        };

        NfoSaveResult result = await SaveWithOperationsAsync(operations);

        Assert.Equal(NfoSaveStatus.TemporaryFileWriteFailed, result.Status);
        Assert.Equal(NfoTemporaryFileCleanupStatus.Failed, result.CleanupStatus);
    }

    [Theory]
    [InlineData(true, NfoSaveStatus.ReplaceFailed)]
    [InlineData(false, NfoSaveStatus.MoveFailed)]
    public async Task CommitFailureReportsUnknownTargetOutcomeAndCleanup(
        bool targetExists,
        NfoSaveStatus expectedStatus)
    {
        NfoTargetState targetState = targetExists
            ? NfoTargetState.Existing
            : NfoTargetState.Missing;
        var detector = new RecordingConflictDetector(
            Unchanged(targetState),
            Unchanged(targetState));
        var operations = new RecordingWriteOperations
        {
            ReplaceException = targetExists ? new IOException("replace failed") : null,
            MoveException = targetExists ? null : new IOException("move failed"),
        };

        NfoSaveResult result = await CreateService(detector, operations).SaveAsync(
            CreateRequest(
                targetExists ? ExistingSnapshot : NfoFileSnapshot.Missing,
                targetExists ? ExistingSnapshot : NfoFileSnapshot.Missing),
            TestContext.Current.CancellationToken);

        Assert.Equal(expectedStatus, result.Status);
        Assert.Equal(NfoTargetWriteOutcome.Unknown, result.TargetWriteOutcome);
        Assert.Equal(NfoTemporaryFileCleanupStatus.Succeeded, result.CleanupStatus);
        Assert.Contains(NfoSaveRecoveryAction.Retry, result.RecoveryActions);
        Assert.Equal(1, operations.DeleteCallCount);
    }

    private static async Task<NfoSaveResult> SaveWithOperationsAsync(
        RecordingWriteOperations operations)
    {
        var detector = new RecordingConflictDetector(
            Unchanged(NfoTargetState.Existing),
            Unchanged(NfoTargetState.Existing));
        return await CreateService(detector, operations).SaveAsync(
            CreateRequest(ExistingSnapshot, ExistingSnapshot),
            TestContext.Current.CancellationToken);
    }

    private static NfoFileSaveService CreateService(
        INfoFileConflictDetector conflictDetector,
        INfoFileWriteOperations writeOperations)
    {
        var documentService = new NfoDocumentService(new NeverReadNfoFileSystem());
        return new NfoFileSaveService(
            new NfoSaveRequestValidator(documentService),
            conflictDetector,
            writeOperations);
    }

    private static NfoSaveRequest CreateRequest(
        NfoFileSnapshot expectedSnapshot,
        NfoFileSnapshot candidateSnapshot,
        NfoSaveConflictResolution conflictResolution =
            NfoSaveConflictResolution.CheckForConflict)
    {
        return new NfoSaveRequest(
            @"X:\Concert",
            @"X:\Concert\tvshow.nfo",
            NfoDocumentKind.Show,
            CreateCandidate(candidateSnapshot),
            expectedSnapshot,
            conflictResolution);
    }

    private static NfoDocumentChangeResult CreateCandidate(
        NfoFileSnapshot sourceSnapshot,
        string xml = "<tvshow><title>Concert</title></tvshow>")
    {
        return NfoDocumentChangeResult.CreateSuccess(
            NfoDocumentChangeStatus.Updated,
            Encoding.UTF8.GetBytes(xml),
            CreateFormat(),
            sourceSnapshot: sourceSnapshot);
    }

    private static NfoDocumentFormat CreateFormat()
    {
        return new NfoDocumentFormat(
            NfoTextEncoding.Utf8,
            HasByteOrderMark: false,
            NfoNewLineStyle.None);
    }

    private static NfoFileSnapshot CreateSnapshot(char hashCharacter)
    {
        return NfoFileSnapshot.CreateExisting(
            length: 45,
            DateTimeOffset.UnixEpoch,
            new string(hashCharacter, 64));
    }

    private static NfoFileConflictResult Unchanged(NfoTargetState state)
    {
        return new NfoFileConflictResult(
            NfoFileConflictStatus.Unchanged,
            state,
            state == NfoTargetState.Existing
                ? ExistingSnapshot
                : NfoFileSnapshot.Missing);
    }

    private static NfoFileConflictResult CreateConflict(
        NfoFileConflictStatus status,
        NfoTargetState state)
    {
        NfoFileSnapshot? snapshot = status switch
        {
            NfoFileConflictStatus.TargetCreated => null,
            NfoFileConflictStatus.TargetDeleted => NfoFileSnapshot.Missing,
            _ => ExistingSnapshot,
        };
        return new NfoFileConflictResult(status, state, snapshot);
    }

    private static void AssertTemporaryPath(string? temporaryFilePath)
    {
        Assert.NotNull(temporaryFilePath);
        Assert.Equal(@"X:\Concert", Path.GetDirectoryName(temporaryFilePath));
        string fileName = Path.GetFileName(temporaryFilePath);
        Assert.StartsWith(".live-nfo-editor-", fileName, StringComparison.Ordinal);
        Assert.EndsWith(".tmp", fileName, StringComparison.Ordinal);
        Assert.DoesNotContain(".bak", fileName, StringComparison.OrdinalIgnoreCase);
    }

    private sealed class NeverReadNfoFileSystem : INfoFileSystem
    {
        public Task<NfoFileContent?> ReadFileAsync(
            string filePath,
            CancellationToken cancellationToken)
        {
            throw new InvalidOperationException("Candidate validation must remain in memory.");
        }
    }

    private sealed class RecordingConflictDetector : INfoFileConflictDetector
    {
        private readonly Queue<NfoFileConflictResult> results;

        public RecordingConflictDetector(params NfoFileConflictResult[] results)
        {
            this.results = new Queue<NfoFileConflictResult>(results);
        }

        public int CallCount { get; private set; }

        public Task<NfoFileConflictResult> CheckAsync(
            string nfoFilePath,
            NfoFileSnapshot expectedSnapshot,
            CancellationToken cancellationToken)
        {
            CallCount++;
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(results.Dequeue());
        }
    }

    private sealed class BlockingConflictDetector : INfoFileConflictDetector
    {
        private int activeChecks;
        private int callCount;

        public TaskCompletionSource<bool> FirstCheckEntered { get; } = new(
            TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource<bool> ConcurrentCheckEntered { get; } = new(
            TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource<bool> ReleaseFirstCheck { get; } = new(
            TaskCreationOptions.RunContinuationsAsynchronously);

        public async Task<NfoFileConflictResult> CheckAsync(
            string nfoFilePath,
            NfoFileSnapshot expectedSnapshot,
            CancellationToken cancellationToken)
        {
            int activeCount = Interlocked.Increment(ref activeChecks);
            if (activeCount > 1)
            {
                ConcurrentCheckEntered.TrySetResult(true);
            }

            try
            {
                if (Interlocked.Increment(ref callCount) == 1)
                {
                    FirstCheckEntered.TrySetResult(true);
                    await ReleaseFirstCheck.Task.WaitAsync(cancellationToken);
                }

                return Unchanged(NfoTargetState.Existing);
            }
            finally
            {
                Interlocked.Decrement(ref activeChecks);
            }
        }
    }

    private sealed class RecordingWriteOperations : INfoFileWriteOperations
    {
        public Exception? CreateException { get; init; }

        public Exception? WriteException { get; init; }

        public Exception? FlushException { get; init; }

        public Exception? CloseException { get; init; }

        public Exception? ReplaceException { get; init; }

        public Exception? MoveException { get; init; }

        public Exception? DeleteException { get; init; }

        public List<string> OperationNames { get; } = [];

        public int CreateCallCount { get; private set; }

        public int ReplaceCallCount { get; private set; }

        public int MoveCallCount { get; private set; }

        public int DeleteCallCount { get; private set; }

        public string? TemporaryFilePath { get; private set; }

        public Task<INfoTemporaryFile> CreateTemporaryFileAsync(
            string temporaryFilePath,
            CancellationToken cancellationToken)
        {
            CreateCallCount++;
            TemporaryFilePath = temporaryFilePath;
            OperationNames.Add("create");
            if (CreateException is not null)
            {
                throw CreateException;
            }

            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult<INfoTemporaryFile>(new RecordingTemporaryFile(this));
        }

        public Task ReplaceFileAsync(
            string temporaryFilePath,
            string targetFilePath,
            CancellationToken cancellationToken)
        {
            ReplaceCallCount++;
            OperationNames.Add("replace");
            if (ReplaceException is not null)
            {
                throw ReplaceException;
            }

            return Task.CompletedTask;
        }

        public Task MoveFileAsync(
            string temporaryFilePath,
            string targetFilePath,
            CancellationToken cancellationToken)
        {
            MoveCallCount++;
            OperationNames.Add("move");
            if (MoveException is not null)
            {
                throw MoveException;
            }

            return Task.CompletedTask;
        }

        public Task DeleteFileIfExistsAsync(
            string filePath,
            CancellationToken cancellationToken)
        {
            DeleteCallCount++;
            OperationNames.Add("delete");
            if (DeleteException is not null)
            {
                throw DeleteException;
            }

            return Task.CompletedTask;
        }

        private sealed class RecordingTemporaryFile : INfoTemporaryFile
        {
            private readonly RecordingWriteOperations owner;

            public RecordingTemporaryFile(RecordingWriteOperations owner)
            {
                this.owner = owner;
            }

            public Task WriteAsync(
                ReadOnlyMemory<byte> content,
                CancellationToken cancellationToken)
            {
                owner.OperationNames.Add("write");
                if (owner.WriteException is not null)
                {
                    throw owner.WriteException;
                }

                cancellationToken.ThrowIfCancellationRequested();
                return Task.CompletedTask;
            }

            public Task FlushAsync(CancellationToken cancellationToken)
            {
                owner.OperationNames.Add("flush");
                if (owner.FlushException is not null)
                {
                    throw owner.FlushException;
                }

                cancellationToken.ThrowIfCancellationRequested();
                return Task.CompletedTask;
            }

            public ValueTask DisposeAsync()
            {
                owner.OperationNames.Add("close");
                return owner.CloseException is null
                    ? ValueTask.CompletedTask
                    : ValueTask.FromException(owner.CloseException);
            }
        }
    }
}
