using System.Collections.Concurrent;
using System.Text.Json;
using LiveNfoEditor.Core.Portability;
using LiveNfoEditor.Infrastructure.Portability;

namespace LiveNfoEditor.Infrastructure.Tests;

[Collection(AppLogServiceTestGroup.Name)]
[Trait(TestTraits.TestType, TestTraits.Unit)]
public sealed class AppLogServiceTests
{
    private static readonly DateTimeOffset FixedUtcNow =
        new(2026, 7, 10, 12, 34, 56, TimeSpan.Zero);

    [Fact]
    public async Task SuccessfulWriteProducesOneStructuredUtf8Record()
    {
        var operations = new RecordingFileOperations();
        var service = CreateService(operations);

        AppLogWriteResult result = await service.WriteAsync(
            CreateOperationFailureEntry("poster.jpg"),
            TestContext.Current.CancellationToken);

        Assert.Equal(AppLogWriteStatus.Written, result.Status);
        Assert.False(result.Rotated);
        byte[] content = Assert.Single(operations.PortableRecords);
        Assert.Equal((byte)'\n', content[^1]);
        using JsonDocument document = JsonDocument.Parse(content.AsMemory(0, content.Length - 1));
        JsonElement root = document.RootElement;
        Assert.Equal("2026-07-10T12:34:56+00:00", root.GetProperty("timestampUtc").GetString());
        Assert.Equal("error", root.GetProperty("level").GetString());
        Assert.Equal("operation_failed", root.GetProperty("event").GetString());
        Assert.Equal("write_entry", root.GetProperty("operation").GetString());
        Assert.Equal("io_failure", root.GetProperty("failure").GetString());
        Assert.Equal("local_absolute", root.GetProperty("path").GetProperty("scope").GetString());
        Assert.Equal("poster.jpg", root.GetProperty("path").GetProperty("fileName").GetString());
        Assert.Equal(1, operations.PortableFlushCount);
        Assert.Equal(1, operations.PortableDisposeCount);
        Assert.Empty(operations.TemporaryRecords);
    }

    [Fact]
    public async Task RecordThatExactlyReachesFiveMibDoesNotRotate()
    {
        AppLogEntry entry = CreateOperationFailureEntry("poster.jpg");
        byte[] record = AppLogEntrySerializer.Serialize(entry, FixedUtcNow);
        var operations = new RecordingFileOperations
        {
            PortableLength = RollingAppLogService.MaximumLogFileBytes - record.LongLength,
        };

        AppLogWriteResult result = await CreateService(operations).WriteAsync(
            entry,
            TestContext.Current.CancellationToken);

        Assert.Equal(AppLogWriteStatus.Written, result.Status);
        Assert.False(result.Rotated);
        Assert.Equal(0, operations.DeleteCount);
        Assert.Empty(operations.MovePairs);
    }

    [Fact]
    public async Task RecordThatWouldExceedFiveMibRotatesBeforeWriting()
    {
        AppLogEntry entry = CreateOperationFailureEntry("poster.jpg");
        byte[] record = AppLogEntrySerializer.Serialize(entry, FixedUtcNow);
        var operations = new RecordingFileOperations
        {
            PortableLength = RollingAppLogService.MaximumLogFileBytes
                - record.LongLength + 1,
        };

        AppLogWriteResult result = await CreateService(operations).WriteAsync(
            entry,
            TestContext.Current.CancellationToken);

        Assert.Equal(AppLogWriteStatus.Written, result.Status);
        Assert.True(result.Rotated);
        Assert.Equal(1, operations.DeleteCount);
        Assert.Equal(
            [(5, 6), (4, 5), (3, 4), (2, 3), (1, 2), (0, 1)],
            operations.MovePairs);
        Assert.Equal("delete:6", operations.Calls[2]);
        Assert.Equal("move:5:6", operations.Calls[3]);
        Assert.Equal("open:PortableData:0:AppendOrCreate", operations.Calls[^1]);
    }

    [Fact]
    public async Task MultibyteUtf8RecordUsesEncodedByteLengthForRotation()
    {
        AppLogEntry entry = CreateOperationFailureEntry("演唱会海报.nfo");
        byte[] record = AppLogEntrySerializer.Serialize(entry, FixedUtcNow);
        string json = System.Text.Encoding.UTF8.GetString(record);
        Assert.True(record.Length > json.Length);
        var operations = new RecordingFileOperations
        {
            PortableLength = RollingAppLogService.MaximumLogFileBytes
                - record.LongLength + 1,
        };

        AppLogWriteResult result = await CreateService(operations).WriteAsync(
            entry,
            TestContext.Current.CancellationToken);

        Assert.True(result.Rotated);
        Assert.Equal(AppLogWriteStatus.Written, result.Status);
    }

    [Fact]
    public async Task LengthInspectionFailureIsStructuredBeforeFileOpen()
    {
        var operations = new RecordingFileOperations
        {
            GetLengthException = new IOException("artificial length secret"),
        };

        AppLogWriteResult result = await CreateService(operations).WriteAsync(
            CreateOperationFailureEntry("entry.nfo"),
            TestContext.Current.CancellationToken);

        Assert.Equal(AppLogWriteStatus.Degraded, result.Status);
        Assert.Equal(AppLogFailureStage.LengthInspection, result.FailureStage);
        Assert.DoesNotContain(
            operations.Calls,
            static call => call == "open:PortableData:0:AppendOrCreate");
        Assert.Single(operations.TemporaryRecords);
    }

    [Fact]
    public async Task PathTooLongFailureUsesStableInvalidPathCode()
    {
        var operations = new RecordingFileOperations
        {
            GetLengthException = new PathTooLongException(
                "artificial private overlong path"),
        };

        AppLogWriteResult result = await CreateService(operations).WriteAsync(
            CreateOperationFailureEntry("entry.nfo"),
            TestContext.Current.CancellationToken);

        Assert.Equal(AppLogWriteStatus.Degraded, result.Status);
        Assert.Equal(AppLogFailureCode.InvalidPath, result.FailureCode);
    }

    [Fact]
    public async Task PortableDirectoryFailureWritesOnlyMinimalTemporaryDiagnostic()
    {
        const string originalFileName = "private-concert.nfo";
        var operations = new RecordingFileOperations
        {
            EnsurePortableException = new UnauthorizedAccessException(
                @"artificial \\private-server\secret-share credential=token"),
        };

        AppLogWriteResult result = await CreateService(operations).WriteAsync(
            CreateOperationFailureEntry(originalFileName),
            TestContext.Current.CancellationToken);

        Assert.Equal(AppLogWriteStatus.Degraded, result.Status);
        Assert.Equal(AppLogFailureStage.DirectoryCreation, result.FailureStage);
        Assert.Equal(AppLogFailureCode.AccessDenied, result.FailureCode);
        Assert.Equal(
            AppLogTemporaryDiagnosticStatus.Written,
            result.TemporaryDiagnosticStatus);
        Assert.Empty(operations.PortableRecords);
        string diagnostic = System.Text.Encoding.UTF8.GetString(
            Assert.Single(operations.TemporaryRecords));
        Assert.Contains("portable_storage_unavailable", diagnostic, StringComparison.Ordinal);
        Assert.DoesNotContain(originalFileName, diagnostic, StringComparison.Ordinal);
        Assert.DoesNotContain("private-server", diagnostic, StringComparison.Ordinal);
        Assert.DoesNotContain("secret-share", diagnostic, StringComparison.Ordinal);
        Assert.DoesNotContain("credential", diagnostic, StringComparison.Ordinal);
        Assert.DoesNotContain("token", diagnostic, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TemporaryDiagnosticFailureDoesNotTryAnotherLocation()
    {
        var operations = new RecordingFileOperations
        {
            EnsurePortableException = new IOException("portable secret"),
            EnsureTemporaryException = new IOException("temporary secret"),
        };

        AppLogWriteResult result = await CreateService(operations).WriteAsync(
            CreateOperationFailureEntry("entry.nfo"),
            TestContext.Current.CancellationToken);

        Assert.Equal(AppLogWriteStatus.Unavailable, result.Status);
        Assert.Equal(
            AppLogTemporaryDiagnosticStatus.Failed,
            result.TemporaryDiagnosticStatus);
        Assert.Equal(1, operations.EnsurePortableCount);
        Assert.Equal(1, operations.EnsureTemporaryCount);
        Assert.Empty(operations.PortableRecords);
        Assert.Empty(operations.TemporaryRecords);
    }

    [Theory]
    [InlineData(AppLogFailureStage.FileOpen)]
    [InlineData(AppLogFailureStage.Write)]
    [InlineData(AppLogFailureStage.Flush)]
    [InlineData(AppLogFailureStage.Close)]
    public async Task TemporaryDiagnosticStageFailureIsUnavailableWithoutRecursion(
        AppLogFailureStage stage)
    {
        var operations = new RecordingFileOperations
        {
            EnsurePortableException = new IOException("portable secret"),
        };
        operations.ConfigureTemporaryFailure(stage);

        AppLogWriteResult result = await CreateService(operations).WriteAsync(
            CreateOperationFailureEntry("entry.nfo"),
            TestContext.Current.CancellationToken);

        Assert.Equal(AppLogWriteStatus.Unavailable, result.Status);
        Assert.Equal(
            AppLogTemporaryDiagnosticStatus.Failed,
            result.TemporaryDiagnosticStatus);
        Assert.Equal(1, operations.EnsureTemporaryCount);
        Assert.True(operations.TemporaryRecords.Count <= 1);
    }

    [Fact]
    public async Task UnavailableResultPreservesCompletedRotationSideEffect()
    {
        var operations = CreateOperationsThatNeedRotation();
        operations.ConfigurePortableFailure(AppLogFailureStage.FileOpen);
        operations.ConfigureTemporaryFailure(AppLogFailureStage.FileOpen);

        AppLogWriteResult result = await CreateService(operations).WriteAsync(
            CreateOperationFailureEntry("entry.nfo"),
            TestContext.Current.CancellationToken);

        Assert.Equal(AppLogWriteStatus.Unavailable, result.Status);
        Assert.True(result.Rotated);
        Assert.Equal(
            [(5, 6), (4, 5), (3, 4), (2, 3), (1, 2), (0, 1)],
            operations.MovePairs);
        Assert.Equal(
            AppLogTemporaryDiagnosticStatus.Failed,
            result.TemporaryDiagnosticStatus);
    }

    [Fact]
    public async Task OldestArchiveCleanupFailureStopsRotationAndDegrades()
    {
        var operations = CreateOperationsThatNeedRotation();
        operations.DeleteException = new IOException("artificial cleanup secret");

        AppLogWriteResult result = await CreateService(operations).WriteAsync(
            CreateOperationFailureEntry("entry.nfo"),
            TestContext.Current.CancellationToken);

        Assert.Equal(AppLogWriteStatus.Degraded, result.Status);
        Assert.Equal(AppLogFailureStage.Cleanup, result.FailureStage);
        Assert.Empty(operations.MovePairs);
        Assert.Empty(operations.PortableRecords);
        Assert.Single(operations.TemporaryRecords);
    }

    [Fact]
    public async Task ArchiveMoveFailureStopsRotationAndDegrades()
    {
        var operations = CreateOperationsThatNeedRotation();
        operations.MoveFailureSourceIndex = 3;
        operations.MoveException = new IOException("artificial move secret");

        AppLogWriteResult result = await CreateService(operations).WriteAsync(
            CreateOperationFailureEntry("entry.nfo"),
            TestContext.Current.CancellationToken);

        Assert.Equal(AppLogWriteStatus.Degraded, result.Status);
        Assert.Equal(AppLogFailureStage.Rotation, result.FailureStage);
        Assert.Empty(operations.PortableRecords);
        Assert.Single(operations.TemporaryRecords);
    }

    [Theory]
    [InlineData(AppLogFailureStage.FileOpen)]
    [InlineData(AppLogFailureStage.Write)]
    [InlineData(AppLogFailureStage.Flush)]
    [InlineData(AppLogFailureStage.Close)]
    public async Task PortableFileStageFailureIsStructuredAndDegraded(
        AppLogFailureStage stage)
    {
        var operations = new RecordingFileOperations();
        operations.ConfigurePortableFailure(stage);

        AppLogWriteResult result = await CreateService(operations).WriteAsync(
            CreateOperationFailureEntry("entry.nfo"),
            TestContext.Current.CancellationToken);

        Assert.Equal(AppLogWriteStatus.Degraded, result.Status);
        Assert.Equal(stage, result.FailureStage);
        Assert.Equal(AppLogFailureCode.IoFailure, result.FailureCode);
        Assert.Single(operations.TemporaryRecords);
        if (stage != AppLogFailureStage.FileOpen)
        {
            Assert.True(operations.PortableDisposeCount > 0);
        }
    }

    [Fact]
    public async Task PreCanceledWriteDoesNotTouchAnyFileBoundary()
    {
        var operations = new RecordingFileOperations();
        using var cancellationSource = new CancellationTokenSource();
        cancellationSource.Cancel();

        AppLogWriteResult result = await CreateService(operations).WriteAsync(
            CreateOperationFailureEntry("entry.nfo"),
            cancellationSource.Token);

        Assert.Equal(AppLogWriteStatus.Canceled, result.Status);
        Assert.Empty(operations.Calls);
    }

    [Fact]
    public async Task CancellationWhilePreparingDirectoryStopsBeforeLogFileAccess()
    {
        var ensureEntered = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var neverRelease = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var operations = new RecordingFileOperations
        {
            EnsurePortableEntered = ensureEntered,
            EnsurePortableBlock = neverRelease.Task,
        };
        var service = CreateService(operations);
        using var cancellationSource = new CancellationTokenSource();
        Task<AppLogWriteResult> write = service.WriteAsync(
            CreateOperationFailureEntry("entry.nfo"),
            cancellationSource.Token);
        await ensureEntered.Task.WaitAsync(TestContext.Current.CancellationToken);

        await cancellationSource.CancelAsync();
        AppLogWriteResult result = await write;

        Assert.Equal(AppLogWriteStatus.Canceled, result.Status);
        Assert.Empty(operations.PortableRecords);
        Assert.Empty(operations.TemporaryRecords);
        Assert.DoesNotContain(
            operations.Calls,
            static call => call.StartsWith("open:", StringComparison.Ordinal));
    }

    [Fact]
    public void PublicServiceConstructionHasNoFileSystemSideEffects()
    {
        using var logService = new RollingAppLogService();
        _ = new AppLogDirectoryService();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CloseAndDisposeMakeLaterWritesStructuredNoOperations(
        bool disposeSynchronously)
    {
        var operations = new RecordingFileOperations();
        var service = CreateService(operations);

        if (disposeSynchronously)
        {
            service.Dispose();
        }
        else
        {
            await service.CloseAsync(TestContext.Current.CancellationToken);
        }

        AppLogWriteResult result = await service.WriteAsync(
            CreateOperationFailureEntry("entry.nfo"),
            TestContext.Current.CancellationToken);

        Assert.Equal(AppLogWriteStatus.Closed, result.Status);
        Assert.Empty(operations.Calls);
    }

    [Fact]
    public async Task ConcurrentWritesRemainCompleteAndUnique()
    {
        var operations = new RecordingFileOperations();
        var service = CreateService(operations);
        const int writeCount = 100;

        Task<AppLogWriteResult>[] tasks = Enumerable.Range(0, writeCount)
            .Select(index => service.WriteAsync(
                CreateOperationFailureEntry($"entry-{index}.nfo"),
                TestContext.Current.CancellationToken))
            .ToArray();
        AppLogWriteResult[] results = await Task.WhenAll(tasks);

        Assert.All(
            results,
            static result => Assert.Equal(AppLogWriteStatus.Written, result.Status));
        Assert.Equal(writeCount, operations.PortableRecords.Count);
        string[] fileNames = operations.PortableRecords
            .Select(
                static content =>
                {
                    using JsonDocument document = JsonDocument.Parse(
                        content.AsMemory(0, content.Length - 1));
                    return document.RootElement
                        .GetProperty("path")
                        .GetProperty("fileName")
                        .GetString()!;
                })
            .Order(StringComparer.Ordinal)
            .ToArray();
        Assert.Equal(
            Enumerable.Range(0, writeCount)
                .Select(static index => $"entry-{index}.nfo")
                .Order(StringComparer.Ordinal),
            fileNames);
    }

    [Fact]
    public async Task DisposeWaitsForAnActiveWriteAndClosesNewWrites()
    {
        var ensureEntered = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseEnsure = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var operations = new RecordingFileOperations
        {
            EnsurePortableEntered = ensureEntered,
            EnsurePortableBlock = releaseEnsure.Task,
        };
        var service = CreateService(operations);
        Task<AppLogWriteResult> activeWrite = service.WriteAsync(
            CreateOperationFailureEntry("active.nfo"),
            TestContext.Current.CancellationToken);
        await ensureEntered.Task.WaitAsync(TestContext.Current.CancellationToken);

        Task disposeTask = Task.Run(
            service.Dispose,
            TestContext.Current.CancellationToken);
        await Task.Yield();
        Assert.False(disposeTask.IsCompleted);
        releaseEnsure.SetResult();

        Assert.Equal(
            AppLogWriteStatus.Written,
            (await activeWrite).Status);
        await disposeTask;
        AppLogWriteResult laterWrite = await service.WriteAsync(
            CreateOperationFailureEntry("later.nfo"),
            TestContext.Current.CancellationToken);
        Assert.Equal(AppLogWriteStatus.Closed, laterWrite.Status);
        Assert.Single(operations.PortableRecords);
    }

    private static RecordingFileOperations CreateOperationsThatNeedRotation()
    {
        return new RecordingFileOperations
        {
            PortableLength = RollingAppLogService.MaximumLogFileBytes,
        };
    }

    private static RollingAppLogService CreateService(
        IAppLogFileOperations operations)
    {
        return new RollingAppLogService(
            operations,
            new FixedTimeProvider(FixedUtcNow));
    }

    private static AppLogEntry CreateOperationFailureEntry(string fileName)
    {
        return AppLogEntry.Create(
            AppLogEventId.OperationFailed,
            AppLogLevel.Error,
            [
                new AppLogField(
                    AppLogFieldName.Operation,
                    AppLogFieldValue.FromOperation(
                        AppLogOperationCode.WriteEntry)),
                new AppLogField(
                    AppLogFieldName.Failure,
                    AppLogFieldValue.FromFailure(
                        AppLogFailureCode.IoFailure)),
                new AppLogField(
                    AppLogFieldName.Path,
                    AppLogFieldValue.FromRedactedPath(
                        RedactedLogPath.Create(
                            RedactedLogPathScope.LocalAbsolute,
                            fileName))),
            ]);
    }

    private sealed class FixedTimeProvider : TimeProvider
    {
        private readonly DateTimeOffset utcNow;

        public FixedTimeProvider(DateTimeOffset utcNow)
        {
            this.utcNow = utcNow;
        }

        public override DateTimeOffset GetUtcNow()
        {
            return utcNow;
        }
    }

    private sealed class RecordingFileOperations : IAppLogFileOperations
    {
        private readonly object sync = new();

        public ConcurrentQueue<byte[]> PortableRecords { get; } = new();

        public ConcurrentQueue<byte[]> TemporaryRecords { get; } = new();

        public List<string> Calls { get; } = [];

        public List<(int Source, int Destination)> MovePairs { get; } = [];

        public long? PortableLength { get; init; }

        public Exception? EnsurePortableException { get; init; }

        public Exception? EnsureTemporaryException { get; init; }

        public Exception? GetLengthException { get; init; }

        public Exception? DeleteException { get; set; }

        public Exception? MoveException { get; set; }

        public int? MoveFailureSourceIndex { get; set; }

        public Exception? OpenPortableException { get; private set; }

        public Exception? OpenTemporaryException { get; private set; }

        public Exception? PortableWriteException { get; private set; }

        public Exception? TemporaryWriteException { get; private set; }

        public Exception? PortableFlushException { get; private set; }

        public Exception? TemporaryFlushException { get; private set; }

        public int PortableDisposeExceptionCount { get; private set; }

        public int TemporaryDisposeExceptionCount { get; private set; }

        public int EnsurePortableCount { get; private set; }

        public int EnsureTemporaryCount { get; private set; }

        public int DeleteCount { get; private set; }

        public int PortableFlushCount { get; private set; }

        public int PortableDisposeCount { get; private set; }

        public TaskCompletionSource? EnsurePortableEntered { get; init; }

        public Task? EnsurePortableBlock { get; init; }

        public async Task EnsureDirectoryAsync(
            AppLogStorageMode storageMode,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            AddCall($"ensure:{storageMode}");
            if (storageMode == AppLogStorageMode.PortableData)
            {
                EnsurePortableCount++;
                if (EnsurePortableException is not null)
                {
                    throw EnsurePortableException;
                }

                EnsurePortableEntered?.TrySetResult();
                if (EnsurePortableBlock is not null)
                {
                    await EnsurePortableBlock.WaitAsync(
                        cancellationToken).ConfigureAwait(false);
                }
            }
            else
            {
                EnsureTemporaryCount++;
                if (EnsureTemporaryException is not null)
                {
                    throw EnsureTemporaryException;
                }
            }

        }

        public Task<long?> GetLengthAsync(
            AppLogStorageMode storageMode,
            int archiveIndex,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            AddCall($"length:{storageMode}:{archiveIndex}");
            if (GetLengthException is not null)
            {
                throw GetLengthException;
            }

            return Task.FromResult(PortableLength);
        }

        public Task<IAppLogFile> OpenFileAsync(
            AppLogStorageMode storageMode,
            int archiveIndex,
            AppLogFileOpenMode openMode,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            AddCall($"open:{storageMode}:{archiveIndex}:{openMode}");
            if (storageMode == AppLogStorageMode.PortableData
                && OpenPortableException is not null)
            {
                throw OpenPortableException;
            }

            if (storageMode == AppLogStorageMode.TemporaryDiagnostic
                && OpenTemporaryException is not null)
            {
                throw OpenTemporaryException;
            }

            IAppLogFile file = new RecordingLogFile(this, storageMode);
            return Task.FromResult(file);
        }

        public Task MoveFileAsync(
            AppLogStorageMode storageMode,
            int sourceArchiveIndex,
            int destinationArchiveIndex,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            AddCall($"move:{sourceArchiveIndex}:{destinationArchiveIndex}");
            lock (sync)
            {
                MovePairs.Add((sourceArchiveIndex, destinationArchiveIndex));
            }

            if (MoveFailureSourceIndex == sourceArchiveIndex
                && MoveException is not null)
            {
                throw MoveException;
            }

            return Task.CompletedTask;
        }

        public Task DeleteFileIfExistsAsync(
            AppLogStorageMode storageMode,
            int archiveIndex,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            AddCall($"delete:{archiveIndex}");
            DeleteCount++;
            if (DeleteException is not null)
            {
                throw DeleteException;
            }

            return Task.CompletedTask;
        }

        public void ConfigurePortableFailure(AppLogFailureStage stage)
        {
            var exception = new IOException("artificial private path and token");
            switch (stage)
            {
                case AppLogFailureStage.FileOpen:
                    OpenPortableException = exception;
                    break;
                case AppLogFailureStage.Write:
                    PortableWriteException = exception;
                    break;
                case AppLogFailureStage.Flush:
                    PortableFlushException = exception;
                    break;
                case AppLogFailureStage.Close:
                    PortableDisposeExceptionCount = 1;
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(stage));
            }
        }

        public void ConfigureTemporaryFailure(AppLogFailureStage stage)
        {
            var exception = new IOException("artificial temporary private path");
            switch (stage)
            {
                case AppLogFailureStage.FileOpen:
                    OpenTemporaryException = exception;
                    break;
                case AppLogFailureStage.Write:
                    TemporaryWriteException = exception;
                    break;
                case AppLogFailureStage.Flush:
                    TemporaryFlushException = exception;
                    break;
                case AppLogFailureStage.Close:
                    TemporaryDisposeExceptionCount = 1;
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(stage));
            }
        }

        private void AddCall(string call)
        {
            lock (sync)
            {
                Calls.Add(call);
            }
        }

        private sealed class RecordingLogFile : IAppLogFile
        {
            private readonly List<byte> content = [];
            private readonly RecordingFileOperations owner;
            private readonly AppLogStorageMode storageMode;
            private int disposeExceptionCount;
            private bool recorded;

            public RecordingLogFile(
                RecordingFileOperations owner,
                AppLogStorageMode storageMode)
            {
                this.owner = owner;
                this.storageMode = storageMode;
                disposeExceptionCount = storageMode == AppLogStorageMode.PortableData
                    ? owner.PortableDisposeExceptionCount
                    : owner.TemporaryDisposeExceptionCount;
            }

            public Task WriteAsync(
                ReadOnlyMemory<byte> value,
                CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (storageMode == AppLogStorageMode.PortableData
                    && owner.PortableWriteException is not null)
                {
                    throw owner.PortableWriteException;
                }

                if (storageMode == AppLogStorageMode.TemporaryDiagnostic
                    && owner.TemporaryWriteException is not null)
                {
                    throw owner.TemporaryWriteException;
                }

                content.AddRange(value.ToArray());
                return Task.CompletedTask;
            }

            public Task FlushAsync(CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (storageMode == AppLogStorageMode.PortableData)
                {
                    owner.PortableFlushCount++;
                    if (owner.PortableFlushException is not null)
                    {
                        throw owner.PortableFlushException;
                    }
                }
                else if (owner.TemporaryFlushException is not null)
                {
                    throw owner.TemporaryFlushException;
                }

                return Task.CompletedTask;
            }

            public ValueTask DisposeAsync()
            {
                if (storageMode == AppLogStorageMode.PortableData)
                {
                    owner.PortableDisposeCount++;
                }

                if (disposeExceptionCount > 0)
                {
                    disposeExceptionCount--;
                    throw new IOException("artificial close private path");
                }

                if (!recorded)
                {
                    recorded = true;
                    if (storageMode == AppLogStorageMode.PortableData)
                    {
                        owner.PortableRecords.Enqueue(content.ToArray());
                    }
                    else
                    {
                        owner.TemporaryRecords.Enqueue(content.ToArray());
                    }
                }

                return ValueTask.CompletedTask;
            }
        }
    }
}
