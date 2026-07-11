using LiveNfoEditor.Core.Portability;

namespace LiveNfoEditor.Infrastructure.Portability;

public sealed class RollingAppLogService : IAppLogService, IDisposable
{
    internal const long MaximumLogFileBytes = 5L * 1024 * 1024;
    internal const int MaximumLogFileCount = 7;

    private static readonly SemaphoreSlim SharedWriteGate = new(1, 1);

    private readonly IAppLogFileOperations fileOperations;
    private readonly TimeProvider timeProvider;
    private int isClosed;

    public RollingAppLogService()
        : this(CreateSystemFileOperations(), TimeProvider.System)
    {
    }

    internal RollingAppLogService(
        IAppLogFileOperations fileOperations,
        TimeProvider timeProvider)
    {
        this.fileOperations = fileOperations
            ?? throw new ArgumentNullException(nameof(fileOperations));
        this.timeProvider = timeProvider
            ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public async Task<AppLogWriteResult> WriteAsync(
        AppLogEntry entry,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (cancellationToken.IsCancellationRequested)
        {
            return AppLogWriteResult.Create(AppLogWriteStatus.Canceled);
        }

        try
        {
            await SharedWriteGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return AppLogWriteResult.Create(AppLogWriteStatus.Canceled);
        }

        try
        {
            if (Volatile.Read(ref isClosed) != 0)
            {
                return AppLogWriteResult.Create(AppLogWriteStatus.Closed);
            }

            if (cancellationToken.IsCancellationRequested)
            {
                return AppLogWriteResult.Create(AppLogWriteStatus.Canceled);
            }

            byte[] record;
            try
            {
                record = AppLogEntrySerializer.Serialize(
                    entry,
                    timeProvider.GetUtcNow());
            }
            catch (Exception exception)
                when (AppLogExceptionClassifier.IsExpected(exception))
            {
                return await CreateFailureResultAsync(
                    AppLogFailureStage.Write,
                    AppLogFailureCode.UnexpectedFailure).ConfigureAwait(false);
            }

            return await WritePortableRecordAsync(
                record,
                cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            SharedWriteGate.Release();
        }
    }

    public async Task CloseAsync(CancellationToken cancellationToken)
    {
        await SharedWriteGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            Interlocked.Exchange(ref isClosed, 1);
        }
        finally
        {
            SharedWriteGate.Release();
        }
    }

    public void Dispose()
    {
        Interlocked.Exchange(ref isClosed, 1);
        SharedWriteGate.Wait();
        SharedWriteGate.Release();
    }

    private async Task<AppLogWriteResult> WritePortableRecordAsync(
        byte[] record,
        CancellationToken cancellationToken)
    {
        if (record.LongLength > MaximumLogFileBytes)
        {
            return await CreateFailureResultAsync(
                AppLogFailureStage.Write,
                AppLogFailureCode.UnexpectedFailure).ConfigureAwait(false);
        }

        try
        {
            await fileOperations.EnsureDirectoryAsync(
                AppLogStorageMode.PortableData,
                cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return AppLogWriteResult.Create(AppLogWriteStatus.Canceled);
        }
        catch (Exception exception)
            when (AppLogExceptionClassifier.IsExpected(exception))
        {
            return await CreateFailureResultAsync(
                AppLogFailureStage.DirectoryCreation,
                AppLogExceptionClassifier.Map(exception)).ConfigureAwait(false);
        }

        long currentLength;
        try
        {
            currentLength = await fileOperations.GetLengthAsync(
                AppLogStorageMode.PortableData,
                archiveIndex: 0,
                cancellationToken).ConfigureAwait(false) ?? 0;
        }
        catch (OperationCanceledException)
        {
            return AppLogWriteResult.Create(AppLogWriteStatus.Canceled);
        }
        catch (Exception exception)
            when (AppLogExceptionClassifier.IsExpected(exception))
        {
            return await CreateFailureResultAsync(
                AppLogFailureStage.LengthInspection,
                AppLogExceptionClassifier.Map(exception)).ConfigureAwait(false);
        }

        if (cancellationToken.IsCancellationRequested)
        {
            return AppLogWriteResult.Create(AppLogWriteStatus.Canceled);
        }

        bool shouldRotate = currentLength > MaximumLogFileBytes - record.LongLength;
        if (shouldRotate)
        {
            FileAttempt rotation = await RotateAsync().ConfigureAwait(false);
            if (!rotation.Succeeded)
            {
                return await CreateFailureResultAsync(
                    rotation.FailureStage,
                    rotation.FailureCode).ConfigureAwait(false);
            }
        }

        FileAttempt write = await WriteFileAsync(
            AppLogStorageMode.PortableData,
            AppLogFileOpenMode.AppendOrCreate,
            record).ConfigureAwait(false);
        if (!write.Succeeded)
        {
            return await CreateFailureResultAsync(
                write.FailureStage,
                write.FailureCode,
                rotated: shouldRotate).ConfigureAwait(false);
        }

        return AppLogWriteResult.Create(
            AppLogWriteStatus.Written,
            rotated: shouldRotate);
    }

    private async Task<FileAttempt> RotateAsync()
    {
        try
        {
            await fileOperations.DeleteFileIfExistsAsync(
                AppLogStorageMode.PortableData,
                MaximumLogFileCount - 1,
                CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception exception)
            when (AppLogExceptionClassifier.IsExpected(exception))
        {
            return FileAttempt.Failure(
                AppLogFailureStage.Cleanup,
                AppLogExceptionClassifier.Map(exception));
        }

        for (int sourceIndex = MaximumLogFileCount - 2; sourceIndex >= 0; sourceIndex--)
        {
            try
            {
                await fileOperations.MoveFileAsync(
                    AppLogStorageMode.PortableData,
                    sourceIndex,
                    sourceIndex + 1,
                    CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception exception)
                when (AppLogExceptionClassifier.IsExpected(exception))
            {
                return FileAttempt.Failure(
                    AppLogFailureStage.Rotation,
                    AppLogExceptionClassifier.Map(exception));
            }
        }

        return FileAttempt.Success();
    }

    private async Task<AppLogWriteResult> CreateFailureResultAsync(
        AppLogFailureStage failureStage,
        AppLogFailureCode failureCode,
        bool rotated = false)
    {
        AppLogEntry diagnostic = CreateTemporaryDiagnostic(
            failureStage,
            failureCode);
        byte[] content;
        try
        {
            content = AppLogEntrySerializer.Serialize(
                diagnostic,
                timeProvider.GetUtcNow());
        }
        catch (Exception exception)
            when (AppLogExceptionClassifier.IsExpected(exception))
        {
            return AppLogWriteResult.Create(
                AppLogWriteStatus.Unavailable,
                failureStage: failureStage,
                failureCode: failureCode,
                temporaryDiagnosticStatus:
                    AppLogTemporaryDiagnosticStatus.Failed);
        }

        try
        {
            await fileOperations.EnsureDirectoryAsync(
                AppLogStorageMode.TemporaryDiagnostic,
                CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception exception)
            when (AppLogExceptionClassifier.IsExpected(exception))
        {
            return AppLogWriteResult.Create(
                AppLogWriteStatus.Unavailable,
                failureStage: failureStage,
                failureCode: failureCode,
                temporaryDiagnosticStatus:
                    AppLogTemporaryDiagnosticStatus.Failed);
        }

        FileAttempt fallback = await WriteFileAsync(
            AppLogStorageMode.TemporaryDiagnostic,
            AppLogFileOpenMode.CreateOrOverwrite,
            content).ConfigureAwait(false);
        return AppLogWriteResult.Create(
            fallback.Succeeded
                ? AppLogWriteStatus.Degraded
                : AppLogWriteStatus.Unavailable,
            rotated: rotated,
            failureStage: failureStage,
            failureCode: failureCode,
            temporaryDiagnosticStatus: fallback.Succeeded
                ? AppLogTemporaryDiagnosticStatus.Written
                : AppLogTemporaryDiagnosticStatus.Failed);
    }

    private async Task<FileAttempt> WriteFileAsync(
        AppLogStorageMode storageMode,
        AppLogFileOpenMode openMode,
        ReadOnlyMemory<byte> content)
    {
        IAppLogFile? file = null;
        AppLogFailureStage stage = AppLogFailureStage.FileOpen;
        try
        {
            file = await fileOperations.OpenFileAsync(
                storageMode,
                archiveIndex: 0,
                openMode,
                CancellationToken.None).ConfigureAwait(false)
                ?? throw new InvalidOperationException(
                    "The log file boundary returned no file handle.");
            stage = AppLogFailureStage.Write;
            await file.WriteAsync(content, CancellationToken.None).ConfigureAwait(false);
            stage = AppLogFailureStage.Flush;
            await file.FlushAsync(CancellationToken.None).ConfigureAwait(false);
            stage = AppLogFailureStage.Close;
            await file.DisposeAsync().ConfigureAwait(false);
            file = null;
            return FileAttempt.Success();
        }
        catch (Exception exception)
            when (AppLogExceptionClassifier.IsExpected(exception))
        {
            return FileAttempt.Failure(
                stage,
                AppLogExceptionClassifier.Map(exception));
        }
        finally
        {
            if (file is not null)
            {
                try
                {
                    await file.DisposeAsync().ConfigureAwait(false);
                }
                catch (Exception exception)
                    when (AppLogExceptionClassifier.IsExpected(exception))
                {
                }
            }
        }
    }

    private static AppLogEntry CreateTemporaryDiagnostic(
        AppLogFailureStage failureStage,
        AppLogFailureCode failureCode)
    {
        AppLogField[] fields =
        [
            new(
                AppLogFieldName.Operation,
                AppLogFieldValue.FromOperation(MapOperation(failureStage))),
            new(
                AppLogFieldName.Failure,
                AppLogFieldValue.FromFailure(failureCode)),
            new(
                AppLogFieldName.Storage,
                AppLogFieldValue.FromStorage(AppLogStorageMode.PortableData)),
        ];
        return AppLogEntry.Create(
            AppLogEventId.PortableStorageUnavailable,
            AppLogLevel.Warning,
            fields);
    }

    private static AppLogOperationCode MapOperation(AppLogFailureStage stage)
    {
        return stage switch
        {
            AppLogFailureStage.DirectoryCreation =>
                AppLogOperationCode.CreateDirectory,
            AppLogFailureStage.LengthInspection =>
                AppLogOperationCode.InspectFile,
            AppLogFailureStage.FileOpen => AppLogOperationCode.OpenFile,
            AppLogFailureStage.Write => AppLogOperationCode.WriteEntry,
            AppLogFailureStage.Flush => AppLogOperationCode.FlushFile,
            AppLogFailureStage.Close => AppLogOperationCode.CloseFile,
            AppLogFailureStage.Rotation => AppLogOperationCode.RotateFiles,
            AppLogFailureStage.Cleanup => AppLogOperationCode.CleanupFiles,
            _ => AppLogOperationCode.WriteEntry,
        };
    }

    private static SystemAppLogFileOperations CreateSystemFileOperations()
    {
        var environmentPaths = new SystemAppEnvironmentPaths();
        var pathProvider = new ApplicationPathProvider(environmentPaths);
        return new SystemAppLogFileOperations(pathProvider, environmentPaths);
    }

    private readonly record struct FileAttempt(
        bool Succeeded,
        AppLogFailureStage FailureStage,
        AppLogFailureCode FailureCode)
    {
        public static FileAttempt Success()
        {
            return new FileAttempt(
                true,
                AppLogFailureStage.None,
                AppLogFailureCode.None);
        }

        public static FileAttempt Failure(
            AppLogFailureStage stage,
            AppLogFailureCode code)
        {
            return new FileAttempt(false, stage, code);
        }
    }
}
