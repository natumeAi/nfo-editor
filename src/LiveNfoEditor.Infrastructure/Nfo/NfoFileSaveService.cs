using System.Collections.Concurrent;
using LiveNfoEditor.Core.Nfo;

namespace LiveNfoEditor.Infrastructure.Nfo;

public sealed class NfoFileSaveService : INfoFileSaveService
{
    private const string TemporaryFilePrefix = ".live-nfo-editor-";

    private static readonly ConcurrentDictionary<string, SemaphoreSlim> TargetLocks =
        new(StringComparer.OrdinalIgnoreCase);

    private readonly INfoSaveRequestValidator requestValidator;
    private readonly INfoFileConflictDetector conflictDetector;
    private readonly INfoFileWriteOperations fileWriteOperations;

    public NfoFileSaveService(
        INfoSaveRequestValidator requestValidator,
        INfoFileConflictDetector conflictDetector,
        INfoFileWriteOperations fileWriteOperations)
    {
        ArgumentNullException.ThrowIfNull(requestValidator);
        ArgumentNullException.ThrowIfNull(conflictDetector);
        ArgumentNullException.ThrowIfNull(fileWriteOperations);

        this.requestValidator = requestValidator;
        this.conflictDetector = conflictDetector;
        this.fileWriteOperations = fileWriteOperations;
    }

    public async Task<NfoSaveResult> SaveAsync(
        NfoSaveRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (cancellationToken.IsCancellationRequested)
        {
            return NfoSaveResult.Create(NfoSaveStatus.Canceled);
        }

        NfoSavePreflightResult preflight = requestValidator.Validate(request);
        if (preflight.Status == NfoSavePreflightStatus.InvalidPath)
        {
            return NfoSaveResult.Create(NfoSaveStatus.InvalidPath);
        }

        if (preflight.Status == NfoSavePreflightStatus.InvalidCandidate)
        {
            return NfoSaveResult.Create(NfoSaveStatus.InvalidCandidate);
        }

        if (preflight.Status == NfoSavePreflightStatus.NoChanges)
        {
            return NfoSaveResult.Create(NfoSaveStatus.NoChanges);
        }

        if (!NfoSavePathValidator.TryNormalize(
            request.ConcertRootPath,
            request.TargetFilePath,
            out string targetFilePath,
            out string targetDirectory))
        {
            return NfoSaveResult.Create(NfoSaveStatus.InvalidPath);
        }

        SemaphoreSlim targetLock = TargetLocks.GetOrAdd(
            targetFilePath,
            static _ => new SemaphoreSlim(1, 1));
        try
        {
            await targetLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return NfoSaveResult.Create(NfoSaveStatus.Canceled);
        }

        try
        {
            NfoFileConflictResult initialCheck = await conflictDetector.CheckAsync(
                targetFilePath,
                request.ExpectedSnapshot,
                cancellationToken).ConfigureAwait(false);
            NfoSaveResult? checkFailure = CreateCheckFailure(initialCheck);
            if (checkFailure is not null)
            {
                return checkFailure;
            }

            NfoFileConflictStatus? candidateConflict = GetSnapshotConflict(
                request.ExpectedSnapshot,
                request.Candidate.SourceSnapshot!);
            if (request.ConflictResolution == NfoSaveConflictResolution.CheckForConflict)
            {
                NfoFileConflictStatus? conflict = initialCheck.HasConflict
                    ? initialCheck.Status
                    : candidateConflict;
                if (conflict is not null)
                {
                    return CreateConflictResult(
                        conflict.Value,
                        initialCheck.TargetState);
                }
            }

            string temporaryFilePath = Path.Combine(
                targetDirectory,
                TemporaryFilePrefix + Guid.NewGuid().ToString("N") + ".tmp");
            NfoTemporaryFileStage temporaryStage = NfoTemporaryFileStage.None;
            INfoTemporaryFile? temporaryFile = null;

            try
            {
                temporaryFile = await fileWriteOperations.CreateTemporaryFileAsync(
                    temporaryFilePath,
                    cancellationToken).ConfigureAwait(false);
                temporaryStage = NfoTemporaryFileStage.Created;
            }
            catch (OperationCanceledException)
            {
                return NfoSaveResult.Create(
                    NfoSaveStatus.Canceled,
                    initialCheck.TargetState,
                    temporaryStage);
            }
            catch (Exception exception) when (
                NfoFileExceptionClassifier.IsExpected(exception))
            {
                return NfoSaveResult.Create(
                    NfoSaveStatus.TemporaryFileCreateFailed,
                    initialCheck.TargetState,
                    temporaryStage);
            }

            try
            {
                await temporaryFile.WriteAsync(
                    request.Candidate.CandidateContent,
                    cancellationToken).ConfigureAwait(false);
                temporaryStage = NfoTemporaryFileStage.ContentWritten;
            }
            catch (OperationCanceledException)
            {
                await TryDisposeAsync(temporaryFile).ConfigureAwait(false);
                return await CreateFailureWithCleanupAsync(
                    NfoSaveStatus.Canceled,
                    initialCheck.TargetState,
                    temporaryStage,
                    temporaryFilePath).ConfigureAwait(false);
            }
            catch (Exception exception) when (
                NfoFileExceptionClassifier.IsExpected(exception))
            {
                await TryDisposeAsync(temporaryFile).ConfigureAwait(false);
                return await CreateFailureWithCleanupAsync(
                    NfoSaveStatus.TemporaryFileWriteFailed,
                    initialCheck.TargetState,
                    temporaryStage,
                    temporaryFilePath).ConfigureAwait(false);
            }

            try
            {
                await temporaryFile.FlushAsync(cancellationToken).ConfigureAwait(false);
                temporaryStage = NfoTemporaryFileStage.Flushed;
            }
            catch (OperationCanceledException)
            {
                await TryDisposeAsync(temporaryFile).ConfigureAwait(false);
                return await CreateFailureWithCleanupAsync(
                    NfoSaveStatus.Canceled,
                    initialCheck.TargetState,
                    temporaryStage,
                    temporaryFilePath).ConfigureAwait(false);
            }
            catch (Exception exception) when (
                NfoFileExceptionClassifier.IsExpected(exception))
            {
                await TryDisposeAsync(temporaryFile).ConfigureAwait(false);
                return await CreateFailureWithCleanupAsync(
                    NfoSaveStatus.TemporaryFileFlushFailed,
                    initialCheck.TargetState,
                    temporaryStage,
                    temporaryFilePath).ConfigureAwait(false);
            }

            try
            {
                await temporaryFile.DisposeAsync().ConfigureAwait(false);
                temporaryStage = NfoTemporaryFileStage.Closed;
            }
            catch (Exception exception) when (
                NfoFileExceptionClassifier.IsExpected(exception))
            {
                return await CreateFailureWithCleanupAsync(
                    NfoSaveStatus.TemporaryFileCloseFailed,
                    initialCheck.TargetState,
                    temporaryStage,
                    temporaryFilePath).ConfigureAwait(false);
            }

            NfoFileConflictResult commitCheck = await conflictDetector.CheckAsync(
                targetFilePath,
                request.ExpectedSnapshot,
                cancellationToken).ConfigureAwait(false);
            NfoSaveResult? commitCheckFailure = CreateCheckFailure(
                commitCheck,
                initialCheck.TargetState,
                temporaryStage);
            if (commitCheckFailure is not null)
            {
                NfoTemporaryFileCleanupStatus cleanupStatus = await CleanupAsync(
                    temporaryFilePath).ConfigureAwait(false);
                return NfoSaveResult.Create(
                    commitCheckFailure.Status,
                    initialCheck.TargetState,
                    temporaryStage,
                    cleanupStatus: cleanupStatus);
            }

            if (request.ConflictResolution == NfoSaveConflictResolution.CheckForConflict
                && commitCheck.HasConflict)
            {
                NfoTemporaryFileCleanupStatus cleanupStatus = await CleanupAsync(
                    temporaryFilePath).ConfigureAwait(false);
                return NfoSaveResult.Create(
                    NfoSaveStatus.Conflict,
                    initialCheck.TargetState,
                    temporaryStage,
                    cleanupStatus: cleanupStatus,
                    conflictStatus: commitCheck.Status);
            }

            if (cancellationToken.IsCancellationRequested)
            {
                return await CreateFailureWithCleanupAsync(
                    NfoSaveStatus.Canceled,
                    initialCheck.TargetState,
                    temporaryStage,
                    temporaryFilePath).ConfigureAwait(false);
            }

            bool replaceTarget = commitCheck.TargetState == NfoTargetState.Existing;
            try
            {
                if (replaceTarget)
                {
                    await fileWriteOperations.ReplaceFileAsync(
                        temporaryFilePath,
                        targetFilePath,
                        CancellationToken.None).ConfigureAwait(false);
                }
                else
                {
                    await fileWriteOperations.MoveFileAsync(
                        temporaryFilePath,
                        targetFilePath,
                        CancellationToken.None).ConfigureAwait(false);
                }
            }
            catch (Exception exception) when (
                NfoFileExceptionClassifier.IsExpected(exception))
            {
                NfoTemporaryFileCleanupStatus cleanupStatus = await CleanupAsync(
                    temporaryFilePath).ConfigureAwait(false);
                return NfoSaveResult.Create(
                    replaceTarget ? NfoSaveStatus.ReplaceFailed : NfoSaveStatus.MoveFailed,
                    initialCheck.TargetState,
                    temporaryStage,
                    NfoTargetWriteOutcome.Unknown,
                    cleanupStatus);
            }

            return NfoSaveResult.Create(
                NfoSaveStatus.Saved,
                initialCheck.TargetState,
                temporaryStage,
                replaceTarget
                    ? NfoTargetWriteOutcome.Replaced
                    : NfoTargetWriteOutcome.Moved);
        }
        finally
        {
            targetLock.Release();
        }
    }

    private static NfoSaveResult? CreateCheckFailure(
        NfoFileConflictResult check,
        NfoTargetState originalTargetState = NfoTargetState.Unknown,
        NfoTemporaryFileStage temporaryStage = NfoTemporaryFileStage.None)
    {
        return check.Status switch
        {
            NfoFileConflictStatus.AccessFailed => NfoSaveResult.Create(
                NfoSaveStatus.AccessFailed,
                originalTargetState,
                temporaryStage),
            NfoFileConflictStatus.Canceled => NfoSaveResult.Create(
                NfoSaveStatus.Canceled,
                originalTargetState,
                temporaryStage),
            _ => null,
        };
    }

    private static NfoSaveResult CreateConflictResult(
        NfoFileConflictStatus conflictStatus,
        NfoTargetState targetState)
    {
        return NfoSaveResult.Create(
            NfoSaveStatus.Conflict,
            targetState,
            conflictStatus: conflictStatus);
    }

    private async Task<NfoSaveResult> CreateFailureWithCleanupAsync(
        NfoSaveStatus status,
        NfoTargetState originalTargetState,
        NfoTemporaryFileStage temporaryStage,
        string temporaryFilePath)
    {
        NfoTemporaryFileCleanupStatus cleanupStatus = await CleanupAsync(
            temporaryFilePath).ConfigureAwait(false);
        return NfoSaveResult.Create(
            status,
            originalTargetState,
            temporaryStage,
            cleanupStatus: cleanupStatus);
    }

    private async Task<NfoTemporaryFileCleanupStatus> CleanupAsync(
        string temporaryFilePath)
    {
        try
        {
            await fileWriteOperations.DeleteFileIfExistsAsync(
                temporaryFilePath,
                CancellationToken.None).ConfigureAwait(false);
            return NfoTemporaryFileCleanupStatus.Succeeded;
        }
        catch (Exception exception) when (
            NfoFileExceptionClassifier.IsExpected(exception))
        {
            return NfoTemporaryFileCleanupStatus.Failed;
        }
    }

    private static async Task TryDisposeAsync(INfoTemporaryFile temporaryFile)
    {
        try
        {
            await temporaryFile.DisposeAsync().ConfigureAwait(false);
        }
        catch (Exception exception) when (
            NfoFileExceptionClassifier.IsExpected(exception))
        {
        }
    }

    private static NfoFileConflictStatus? GetSnapshotConflict(
        NfoFileSnapshot expectedSnapshot,
        NfoFileSnapshot candidateSnapshot)
    {
        if (!expectedSnapshot.Exists && !candidateSnapshot.Exists)
        {
            return null;
        }

        if (!expectedSnapshot.Exists)
        {
            return NfoFileConflictStatus.TargetCreated;
        }

        if (!candidateSnapshot.Exists)
        {
            return NfoFileConflictStatus.TargetDeleted;
        }

        if (string.Equals(
            expectedSnapshot.Sha256Hash,
            candidateSnapshot.Sha256Hash,
            StringComparison.Ordinal))
        {
            return null;
        }

        if (expectedSnapshot.Length != candidateSnapshot.Length)
        {
            return NfoFileConflictStatus.LengthChanged;
        }

        return expectedSnapshot.LastWriteTimeUtc != candidateSnapshot.LastWriteTimeUtc
            ? NfoFileConflictStatus.LastWriteTimeChanged
            : NfoFileConflictStatus.ContentChanged;
    }

}
