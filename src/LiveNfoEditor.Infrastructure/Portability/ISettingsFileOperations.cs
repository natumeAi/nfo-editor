using LiveNfoEditor.Core.Portability;

namespace LiveNfoEditor.Infrastructure.Portability;

internal interface ISettingsFileOperations
{
    Task<SettingsFileReadResult> ReadAsync(CancellationToken cancellationToken);

    Task<SettingsFileWriteResult> WriteAsync(
        ReadOnlyMemory<byte> content,
        CancellationToken cancellationToken);
}

internal enum SettingsFileReadStatus
{
    Loaded,
    Missing,
    Failed,
    Canceled,
}

internal sealed record SettingsFileReadResult(
    SettingsFileReadStatus Status,
    byte[]? Content = null,
    SettingsFailureCode FailureCode = SettingsFailureCode.None);

internal sealed record SettingsFileWriteResult(
    SettingsSaveStatus Status,
    SettingsFailureStage FailureStage = SettingsFailureStage.None,
    SettingsFailureCode FailureCode = SettingsFailureCode.None,
    SettingsTemporaryFileCleanupStatus CleanupStatus =
        SettingsTemporaryFileCleanupStatus.NotRequired);
