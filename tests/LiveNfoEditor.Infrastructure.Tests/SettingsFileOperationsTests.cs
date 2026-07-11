using LiveNfoEditor.Core.Portability;
using LiveNfoEditor.Infrastructure.Portability;

namespace LiveNfoEditor.Infrastructure.Tests;

public sealed class SettingsFileOperationsTests
{
    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Unit)]
    public async Task ReadReturnsLoadedContent()
    {
        byte[] content = [1, 2, 3];
        var storage = new FakeSettingsStorage { ReadContent = content };
        var operations = new SettingsFileOperations(storage);

        SettingsFileReadResult result = await operations.ReadAsync(
            CancellationToken.None);

        Assert.Equal(SettingsFileReadStatus.Loaded, result.Status);
        Assert.Same(content, result.Content);
        Assert.Equal(SettingsFailureCode.None, result.FailureCode);
    }

    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Unit)]
    public async Task ReadReturnsMissingWithoutFailure()
    {
        var operations = new SettingsFileOperations(new FakeSettingsStorage());

        SettingsFileReadResult result = await operations.ReadAsync(
            CancellationToken.None);

        Assert.Equal(SettingsFileReadStatus.Missing, result.Status);
        Assert.Null(result.Content);
        Assert.Equal(SettingsFailureCode.None, result.FailureCode);
    }

    [Theory]
    [Trait(TestTraits.TestType, TestTraits.Unit)]
    [InlineData(typeof(UnauthorizedAccessException), SettingsFailureCode.AccessDenied)]
    [InlineData(typeof(DirectoryNotFoundException), SettingsFailureCode.DirectoryUnavailable)]
    [InlineData(typeof(FileNotFoundException), SettingsFailureCode.FileUnavailable)]
    [InlineData(typeof(IOException), SettingsFailureCode.IoFailure)]
    [InlineData(typeof(ArgumentException), SettingsFailureCode.InvalidPath)]
    public async Task ReadMapsExpectedFailure(
        Type exceptionType,
        SettingsFailureCode expectedCode)
    {
        var storage = new FakeSettingsStorage
        {
            ReadException = (Exception)Activator.CreateInstance(exceptionType)!,
        };
        var operations = new SettingsFileOperations(storage);

        SettingsFileReadResult result = await operations.ReadAsync(
            CancellationToken.None);

        Assert.Equal(SettingsFileReadStatus.Failed, result.Status);
        Assert.Equal(expectedCode, result.FailureCode);
        Assert.Null(result.Content);
    }

    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Unit)]
    public async Task ReadHonorsCancellationBeforeStorageAccess()
    {
        var storage = new FakeSettingsStorage();
        var operations = new SettingsFileOperations(storage);
        using var source = new CancellationTokenSource();
        source.Cancel();

        SettingsFileReadResult result = await operations.ReadAsync(source.Token);

        Assert.Equal(SettingsFileReadStatus.Canceled, result.Status);
        Assert.Equal(0, storage.ReadCalls);
    }

    [Theory]
    [Trait(TestTraits.TestType, TestTraits.Unit)]
    [InlineData(false, SettingsFailureStage.Move)]
    [InlineData(true, SettingsFailureStage.Replace)]
    public async Task WriteSafelyCommitsClosedTemporaryFile(
        bool targetExists,
        SettingsFailureStage expectedCommitStage)
    {
        var storage = new FakeSettingsStorage { TargetExists = targetExists };
        var operations = new SettingsFileOperations(storage);
        byte[] content = [4, 5, 6];

        SettingsFileWriteResult result = await operations.WriteAsync(
            content,
            CancellationToken.None);

        Assert.Equal(SettingsSaveStatus.Persisted, result.Status);
        Assert.Equal(SettingsFailureStage.None, result.FailureStage);
        Assert.Equal(content, storage.TemporaryFile.WrittenContent);
        Assert.True(storage.TemporaryFile.Flushed);
        Assert.True(storage.TemporaryFile.ClosedBeforeCommit);
        Assert.Equal(expectedCommitStage, storage.TemporaryFile.CommitStage);
        Assert.False(storage.TemporaryFile.DeleteCalled);
    }

    [Theory]
    [Trait(TestTraits.TestType, TestTraits.Unit)]
    [InlineData(SettingsFailureStage.DirectoryCreation)]
    [InlineData(SettingsFailureStage.TemporaryFileCreation)]
    [InlineData(SettingsFailureStage.Write)]
    [InlineData(SettingsFailureStage.Flush)]
    [InlineData(SettingsFailureStage.Close)]
    [InlineData(SettingsFailureStage.TargetInspection)]
    [InlineData(SettingsFailureStage.Replace)]
    [InlineData(SettingsFailureStage.Move)]
    public async Task WriteMapsEverySafeWriteStageFailure(
        SettingsFailureStage failureStage)
    {
        var storage = new FakeSettingsStorage
        {
            FailureStage = failureStage,
            TargetExists = failureStage != SettingsFailureStage.Move,
        };
        var operations = new SettingsFileOperations(storage);

        SettingsFileWriteResult result = await operations.WriteAsync(
            new byte[] { 7, 8, 9 },
            CancellationToken.None);

        Assert.Equal(SettingsSaveStatus.InMemoryOnly, result.Status);
        Assert.Equal(failureStage, result.FailureStage);
        Assert.Equal(SettingsFailureCode.IoFailure, result.FailureCode);
        Assert.Equal(
            failureStage is SettingsFailureStage.DirectoryCreation or
                SettingsFailureStage.TemporaryFileCreation
                ? SettingsTemporaryFileCleanupStatus.NotRequired
                : SettingsTemporaryFileCleanupStatus.Succeeded,
            result.CleanupStatus);
        Assert.Equal(
            failureStage is not SettingsFailureStage.DirectoryCreation and
                not SettingsFailureStage.TemporaryFileCreation,
            storage.TemporaryFile.DeleteCalled);
    }

    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Unit)]
    public async Task WriteReportsCleanupFailureWithoutReplacingPrimaryFailure()
    {
        var storage = new FakeSettingsStorage
        {
            FailureStage = SettingsFailureStage.Write,
            CleanupFails = true,
        };
        var operations = new SettingsFileOperations(storage);

        SettingsFileWriteResult result = await operations.WriteAsync(
            new byte[] { 1 },
            CancellationToken.None);

        Assert.Equal(SettingsSaveStatus.InMemoryOnly, result.Status);
        Assert.Equal(SettingsFailureStage.Write, result.FailureStage);
        Assert.Equal(SettingsFailureCode.IoFailure, result.FailureCode);
        Assert.Equal(
            SettingsTemporaryFileCleanupStatus.Failed,
            result.CleanupStatus);
    }

    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Unit)]
    public async Task WriteHonorsCancellationBeforeCreatingDataDirectory()
    {
        var storage = new FakeSettingsStorage();
        var operations = new SettingsFileOperations(storage);
        using var source = new CancellationTokenSource();
        source.Cancel();

        SettingsFileWriteResult result = await operations.WriteAsync(
            new byte[] { 1 },
            source.Token);

        Assert.Equal(SettingsSaveStatus.Canceled, result.Status);
        Assert.Equal(0, storage.EnsureDirectoryCalls);
        Assert.Equal(0, storage.CreateTemporaryFileCalls);
    }

    private sealed class FakeSettingsStorage : ISettingsStorageBoundary
    {
        public byte[]? ReadContent { get; init; }

        public Exception? ReadException { get; init; }

        public SettingsFailureStage FailureStage { get; init; }

        public bool CleanupFails { get; init; }

        public bool TargetExists { get; init; }

        public int ReadCalls { get; private set; }

        public int EnsureDirectoryCalls { get; private set; }

        public int CreateTemporaryFileCalls { get; private set; }

        public FakeSettingsTemporaryFile TemporaryFile { get; }

        public FakeSettingsStorage()
        {
            TemporaryFile = new FakeSettingsTemporaryFile(this);
        }

        public Task<byte[]?> ReadSettingsAsync(CancellationToken cancellationToken)
        {
            ReadCalls++;
            if (ReadException is not null)
            {
                throw ReadException;
            }

            return Task.FromResult(ReadContent);
        }

        public Task EnsureDataDirectoryAsync(CancellationToken cancellationToken)
        {
            EnsureDirectoryCalls++;
            ThrowIf(SettingsFailureStage.DirectoryCreation);
            return Task.CompletedTask;
        }

        public Task<bool> SettingsFileExistsAsync(
            CancellationToken cancellationToken)
        {
            ThrowIf(SettingsFailureStage.TargetInspection);
            return Task.FromResult(TargetExists);
        }

        public Task<ISettingsTemporaryFile> CreateTemporaryFileAsync(
            CancellationToken cancellationToken)
        {
            CreateTemporaryFileCalls++;
            ThrowIf(SettingsFailureStage.TemporaryFileCreation);
            return Task.FromResult<ISettingsTemporaryFile>(TemporaryFile);
        }

        public void ThrowIf(SettingsFailureStage stage)
        {
            if (FailureStage == stage)
            {
                throw new IOException("Artificial settings storage failure.");
            }
        }
    }

    private sealed class FakeSettingsTemporaryFile : ISettingsTemporaryFile
    {
        private readonly FakeSettingsStorage owner;
        private bool closed;

        public FakeSettingsTemporaryFile(FakeSettingsStorage owner)
        {
            this.owner = owner;
        }

        public byte[]? WrittenContent { get; private set; }

        public bool Flushed { get; private set; }

        public bool ClosedBeforeCommit { get; private set; }

        public SettingsFailureStage CommitStage { get; private set; }

        public bool DeleteCalled { get; private set; }

        public Task WriteAsync(
            ReadOnlyMemory<byte> content,
            CancellationToken cancellationToken)
        {
            owner.ThrowIf(SettingsFailureStage.Write);
            WrittenContent = content.ToArray();
            return Task.CompletedTask;
        }

        public Task FlushAsync(CancellationToken cancellationToken)
        {
            owner.ThrowIf(SettingsFailureStage.Flush);
            Flushed = true;
            return Task.CompletedTask;
        }

        public ValueTask CloseAsync()
        {
            closed = true;
            owner.ThrowIf(SettingsFailureStage.Close);
            return ValueTask.CompletedTask;
        }

        public Task ReplaceTargetAsync(CancellationToken cancellationToken)
        {
            ClosedBeforeCommit = closed;
            owner.ThrowIf(SettingsFailureStage.Replace);
            CommitStage = SettingsFailureStage.Replace;
            return Task.CompletedTask;
        }

        public Task MoveToTargetAsync(CancellationToken cancellationToken)
        {
            ClosedBeforeCommit = closed;
            owner.ThrowIf(SettingsFailureStage.Move);
            CommitStage = SettingsFailureStage.Move;
            return Task.CompletedTask;
        }

        public Task DeleteIfExistsAsync(CancellationToken cancellationToken)
        {
            DeleteCalled = true;
            if (owner.CleanupFails)
            {
                throw new IOException("Artificial cleanup failure.");
            }

            return Task.CompletedTask;
        }

        public ValueTask DisposeAsync()
        {
            closed = true;
            return ValueTask.CompletedTask;
        }
    }
}
