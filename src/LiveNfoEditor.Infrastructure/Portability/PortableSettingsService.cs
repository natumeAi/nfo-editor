using LiveNfoEditor.Core.Portability;

namespace LiveNfoEditor.Infrastructure.Portability;

public sealed class PortableSettingsService : ISettingsService
{
    private static readonly SemaphoreSlim SharedSettingsGate = new(1, 1);

    private readonly ISettingsFileOperations fileOperations;
    private readonly IAppLogService logService;
    private ApplicationSettings current = ApplicationSettings.Default;

    public PortableSettingsService(
        IApplicationPathProvider pathProvider,
        IAppLogService logService)
        : this(
            new SettingsFileOperations(
                new SystemSettingsStorageBoundary(pathProvider)),
            logService)
    {
    }

    internal PortableSettingsService(
        ISettingsFileOperations fileOperations,
        IAppLogService logService)
    {
        this.fileOperations = fileOperations
            ?? throw new ArgumentNullException(nameof(fileOperations));
        this.logService = logService
            ?? throw new ArgumentNullException(nameof(logService));
    }

    public ApplicationSettings Current => Volatile.Read(ref current);

    public async Task<SettingsLoadResult> LoadAsync(
        CancellationToken cancellationToken)
    {
        if (!await TryEnterGateAsync(cancellationToken).ConfigureAwait(false))
        {
            return SettingsLoadResult.Create(
                SettingsLoadStatus.CanceledUsingDefaults,
                ApplicationSettings.Default);
        }

        try
        {
            SettingsFileReadResult readResult = await fileOperations.ReadAsync(
                cancellationToken).ConfigureAwait(false);
            return readResult.Status switch
            {
                SettingsFileReadStatus.Loaded => await LoadContentAsync(
                    readResult.Content!).ConfigureAwait(false),
                SettingsFileReadStatus.Missing => UseDefaults(
                    SettingsLoadStatus.MissingUsingDefaults),
                SettingsFileReadStatus.Canceled => UseDefaults(
                    SettingsLoadStatus.CanceledUsingDefaults),
                SettingsFileReadStatus.Failed => await RecoverFromLoadFailureAsync(
                    SettingsLoadStatus.ReadFailedUsingDefaults,
                    readResult.FailureCode).ConfigureAwait(false),
                _ => throw new InvalidOperationException(
                    "The settings file boundary returned an invalid status."),
            };
        }
        finally
        {
            SharedSettingsGate.Release();
        }
    }

    public async Task<SettingsSaveResult> SaveAsync(
        ApplicationSettings settings,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (!await TryEnterGateAsync(cancellationToken).ConfigureAwait(false))
        {
            return SettingsSaveResult.Create(SettingsSaveStatus.Canceled);
        }

        try
        {
            Volatile.Write(ref current, settings);
            byte[] content;
            try
            {
                content = SettingsJsonSerializer.Serialize(settings);
            }
            catch (Exception exception)
                when (exception is ArgumentException or
                    NotSupportedException or
                    InvalidOperationException)
            {
                SettingsSaveResult serializationFailure = SettingsSaveResult.Create(
                    SettingsSaveStatus.InMemoryOnly,
                    SettingsFailureStage.Write,
                    SettingsFailureCode.UnexpectedFailure);
                await TryWriteWarningAsync(
                    AppLogEventId.SettingsPersistenceFailed,
                    AppLogOperationCode.SaveSettings,
                    SettingsFailureCode.UnexpectedFailure).ConfigureAwait(false);
                return serializationFailure;
            }

            SettingsFileWriteResult writeResult = await fileOperations.WriteAsync(
                content,
                cancellationToken).ConfigureAwait(false);
            SettingsSaveResult result = SettingsSaveResult.Create(
                writeResult.Status,
                writeResult.FailureStage,
                writeResult.FailureCode,
                writeResult.CleanupStatus);
            if (result.Status == SettingsSaveStatus.InMemoryOnly)
            {
                await TryWriteWarningAsync(
                    AppLogEventId.SettingsPersistenceFailed,
                    AppLogOperationCode.SaveSettings,
                    result.FailureCode).ConfigureAwait(false);
            }

            return result;
        }
        finally
        {
            SharedSettingsGate.Release();
        }
    }

    private async Task<SettingsLoadResult> LoadContentAsync(byte[] content)
    {
        SettingsJsonReadResult jsonResult = SettingsJsonSerializer.Deserialize(content);
        if (jsonResult.Status == SettingsJsonReadStatus.Success)
        {
            ApplicationSettings settings = jsonResult.Settings!;
            Volatile.Write(ref current, settings);
            return SettingsLoadResult.Create(SettingsLoadStatus.Loaded, settings);
        }

        SettingsLoadStatus status = jsonResult.Status
            == SettingsJsonReadStatus.UnsupportedVersion
            ? SettingsLoadStatus.UnsupportedVersionUsingDefaults
            : SettingsLoadStatus.InvalidDataUsingDefaults;
        SettingsFailureCode failureCode = jsonResult.Status
            == SettingsJsonReadStatus.UnsupportedVersion
            ? SettingsFailureCode.UnsupportedVersion
            : SettingsFailureCode.InvalidData;
        return await RecoverFromLoadFailureAsync(status, failureCode)
            .ConfigureAwait(false);
    }

    private SettingsLoadResult UseDefaults(SettingsLoadStatus status)
    {
        Volatile.Write(ref current, ApplicationSettings.Default);
        return SettingsLoadResult.Create(status, ApplicationSettings.Default);
    }

    private async Task<SettingsLoadResult> RecoverFromLoadFailureAsync(
        SettingsLoadStatus status,
        SettingsFailureCode failureCode)
    {
        Volatile.Write(ref current, ApplicationSettings.Default);
        await TryWriteWarningAsync(
            AppLogEventId.SettingsLoadRecovered,
            AppLogOperationCode.LoadSettings,
            failureCode).ConfigureAwait(false);
        return SettingsLoadResult.Create(
            status,
            ApplicationSettings.Default,
            failureCode);
    }

    private async Task TryWriteWarningAsync(
        AppLogEventId eventId,
        AppLogOperationCode operation,
        SettingsFailureCode failureCode)
    {
        try
        {
            AppLogEntry entry = AppLogEntry.Create(
                eventId,
                AppLogLevel.Warning,
                [
                    new AppLogField(
                        AppLogFieldName.Operation,
                        AppLogFieldValue.FromOperation(operation)),
                    new AppLogField(
                        AppLogFieldName.Failure,
                        AppLogFieldValue.FromFailure(MapFailure(failureCode))),
                    new AppLogField(
                        AppLogFieldName.Storage,
                        AppLogFieldValue.FromStorage(
                            AppLogStorageMode.PortableData)),
                ]);
            await logService.WriteAsync(entry, CancellationToken.None)
                .ConfigureAwait(false);
        }
        catch (Exception exception)
            when (exception is ArgumentException or
                InvalidOperationException or
                ObjectDisposedException)
        {
        }
    }

    private static AppLogFailureCode MapFailure(SettingsFailureCode failureCode)
    {
        return failureCode switch
        {
            SettingsFailureCode.AccessDenied => AppLogFailureCode.AccessDenied,
            SettingsFailureCode.DirectoryUnavailable =>
                AppLogFailureCode.DirectoryUnavailable,
            SettingsFailureCode.FileUnavailable => AppLogFailureCode.FileUnavailable,
            SettingsFailureCode.FileLocked => AppLogFailureCode.FileLocked,
            SettingsFailureCode.InvalidPath => AppLogFailureCode.InvalidPath,
            SettingsFailureCode.IoFailure => AppLogFailureCode.IoFailure,
            SettingsFailureCode.InvalidData => AppLogFailureCode.InvalidData,
            SettingsFailureCode.UnsupportedVersion =>
                AppLogFailureCode.UnsupportedVersion,
            _ => AppLogFailureCode.UnexpectedFailure,
        };
    }

    private static async Task<bool> TryEnterGateAsync(
        CancellationToken cancellationToken)
    {
        try
        {
            await SharedSettingsGate.WaitAsync(cancellationToken)
                .ConfigureAwait(false);
            return true;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }
}
