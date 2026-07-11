using LiveNfoEditor.Core.Portability;

namespace LiveNfoEditor.Infrastructure.Portability;

internal sealed class SettingsFileOperations : ISettingsFileOperations
{
    private readonly ISettingsStorageBoundary storage;

    public SettingsFileOperations(ISettingsStorageBoundary storage)
    {
        this.storage = storage ?? throw new ArgumentNullException(nameof(storage));
    }

    public async Task<SettingsFileReadResult> ReadAsync(
        CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return new SettingsFileReadResult(SettingsFileReadStatus.Canceled);
        }

        try
        {
            byte[]? content = await storage.ReadSettingsAsync(cancellationToken)
                .ConfigureAwait(false);
            return content is null
                ? new SettingsFileReadResult(SettingsFileReadStatus.Missing)
                : new SettingsFileReadResult(SettingsFileReadStatus.Loaded, content);
        }
        catch (OperationCanceledException)
        {
            return new SettingsFileReadResult(SettingsFileReadStatus.Canceled);
        }
        catch (Exception exception)
            when (SettingsFileExceptionClassifier.IsExpected(exception))
        {
            return new SettingsFileReadResult(
                SettingsFileReadStatus.Failed,
                FailureCode: SettingsFileExceptionClassifier.Map(exception));
        }
    }

    public async Task<SettingsFileWriteResult> WriteAsync(
        ReadOnlyMemory<byte> content,
        CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return new SettingsFileWriteResult(SettingsSaveStatus.Canceled);
        }

        SettingsFailureStage stage = SettingsFailureStage.DirectoryCreation;
        ISettingsTemporaryFile? temporaryFile = null;
        bool cleanupRequired = false;
        Exception? failure = null;

        try
        {
            await storage.EnsureDataDirectoryAsync(cancellationToken)
                .ConfigureAwait(false);
            if (cancellationToken.IsCancellationRequested)
            {
                return new SettingsFileWriteResult(SettingsSaveStatus.Canceled);
            }

            stage = SettingsFailureStage.TemporaryFileCreation;
            temporaryFile = await storage.CreateTemporaryFileAsync(
                CancellationToken.None).ConfigureAwait(false);
            cleanupRequired = true;

            stage = SettingsFailureStage.Write;
            await temporaryFile.WriteAsync(content, CancellationToken.None)
                .ConfigureAwait(false);
            stage = SettingsFailureStage.Flush;
            await temporaryFile.FlushAsync(CancellationToken.None)
                .ConfigureAwait(false);
            stage = SettingsFailureStage.Close;
            await temporaryFile.CloseAsync().ConfigureAwait(false);

            stage = SettingsFailureStage.TargetInspection;
            bool targetExists = await storage.SettingsFileExistsAsync(
                CancellationToken.None).ConfigureAwait(false);
            if (targetExists)
            {
                stage = SettingsFailureStage.Replace;
                await temporaryFile.ReplaceTargetAsync(CancellationToken.None)
                    .ConfigureAwait(false);
            }
            else
            {
                stage = SettingsFailureStage.Move;
                await temporaryFile.MoveToTargetAsync(CancellationToken.None)
                    .ConfigureAwait(false);
            }

            cleanupRequired = false;
        }
        catch (OperationCanceledException)
        {
            return new SettingsFileWriteResult(SettingsSaveStatus.Canceled);
        }
        catch (Exception exception)
            when (SettingsFileExceptionClassifier.IsExpected(exception))
        {
            failure = exception;
        }

        if (failure is null)
        {
            if (temporaryFile is not null)
            {
                await DisposeIgnoringExpectedFailureAsync(temporaryFile)
                    .ConfigureAwait(false);
            }

            return new SettingsFileWriteResult(SettingsSaveStatus.Persisted);
        }

        SettingsTemporaryFileCleanupStatus cleanupStatus =
            SettingsTemporaryFileCleanupStatus.NotRequired;
        if (temporaryFile is not null)
        {
            await DisposeIgnoringExpectedFailureAsync(temporaryFile)
                .ConfigureAwait(false);
            if (cleanupRequired)
            {
                try
                {
                    await temporaryFile.DeleteIfExistsAsync(CancellationToken.None)
                        .ConfigureAwait(false);
                    cleanupStatus = SettingsTemporaryFileCleanupStatus.Succeeded;
                }
                catch (Exception exception)
                    when (SettingsFileExceptionClassifier.IsExpected(exception))
                {
                    cleanupStatus = SettingsTemporaryFileCleanupStatus.Failed;
                }
            }
        }

        return new SettingsFileWriteResult(
            SettingsSaveStatus.InMemoryOnly,
            stage,
            SettingsFileExceptionClassifier.Map(failure),
            cleanupStatus);
    }

    private static async Task DisposeIgnoringExpectedFailureAsync(
        ISettingsTemporaryFile temporaryFile)
    {
        try
        {
            await temporaryFile.DisposeAsync().ConfigureAwait(false);
        }
        catch (Exception exception)
            when (SettingsFileExceptionClassifier.IsExpected(exception))
        {
        }
    }
}
