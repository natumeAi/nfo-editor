using System.Collections.ObjectModel;

namespace LiveNfoEditor.Core.Portability;

public sealed class AppLogEntry
{
    private AppLogEntry(
        AppLogEventId eventId,
        AppLogLevel level,
        AppLogField[] fields)
    {
        EventId = eventId;
        Level = level;
        Fields = Array.AsReadOnly(fields);
    }

    public AppLogEventId EventId { get; }

    public AppLogLevel Level { get; }

    public ReadOnlyCollection<AppLogField> Fields { get; }

    public static AppLogEntry Create(
        AppLogEventId eventId,
        AppLogLevel level,
        IEnumerable<AppLogField>? fields = null)
    {
        if (!Enum.IsDefined(eventId) || eventId == AppLogEventId.None)
        {
            throw new ArgumentOutOfRangeException(nameof(eventId));
        }

        if (!Enum.IsDefined(level) || level == AppLogLevel.None)
        {
            throw new ArgumentOutOfRangeException(nameof(level));
        }

        if (level != GetRequiredLevel(eventId))
        {
            throw new ArgumentException(
                "The log level is not allowed for this event.",
                nameof(level));
        }

        var fieldSnapshot = new List<AppLogField>();
        var fieldNames = new HashSet<AppLogFieldName>();
        if (fields is not null)
        {
            foreach (AppLogField? field in fields)
            {
                if (field is null)
                {
                    throw new ArgumentException(
                        "Log fields cannot contain null entries.",
                        nameof(fields));
                }

                if (!fieldNames.Add(field.Name))
                {
                    throw new ArgumentException(
                        "A log entry cannot contain duplicate fields.",
                        nameof(fields));
                }

                if (!IsAllowedField(eventId, field.Name))
                {
                    throw new ArgumentException(
                        "The field is not allowed for this event.",
                        nameof(fields));
                }

                if (field.Value.Kind != GetRequiredValueKind(field.Name))
                {
                    throw new ArgumentException(
                        "The field value kind does not match the field.",
                        nameof(fields));
                }

                fieldSnapshot.Add(field);
            }
        }

        foreach (AppLogFieldName fieldName in Enum.GetValues<AppLogFieldName>())
        {
            if (IsRequiredField(eventId, fieldName)
                && !fieldNames.Contains(fieldName))
            {
                throw new ArgumentException(
                    "A required log field is missing.",
                    nameof(fields));
            }
        }

        return new AppLogEntry(eventId, level, fieldSnapshot.ToArray());
    }

    private static AppLogLevel GetRequiredLevel(AppLogEventId eventId)
    {
        return eventId switch
        {
            AppLogEventId.ApplicationStarted or
            AppLogEventId.ApplicationStopped => AppLogLevel.Information,
            AppLogEventId.PortableStorageUnavailable or
            AppLogEventId.LogDirectoryOpenFailed or
            AppLogEventId.SettingsLoadRecovered or
            AppLogEventId.SettingsPersistenceFailed => AppLogLevel.Warning,
            AppLogEventId.LogRotationFailed or
            AppLogEventId.OperationFailed => AppLogLevel.Error,
            _ => throw new ArgumentOutOfRangeException(nameof(eventId)),
        };
    }

    private static bool IsAllowedField(
        AppLogEventId eventId,
        AppLogFieldName fieldName)
    {
        return eventId switch
        {
            AppLogEventId.ApplicationStarted or
            AppLogEventId.ApplicationStopped => false,
            AppLogEventId.PortableStorageUnavailable => fieldName is
                AppLogFieldName.Operation or
                AppLogFieldName.Failure or
                AppLogFieldName.Storage,
            AppLogEventId.LogRotationFailed => fieldName is
                AppLogFieldName.Failure or
                AppLogFieldName.Storage,
            AppLogEventId.LogDirectoryOpenFailed => fieldName is
                AppLogFieldName.Failure or
                AppLogFieldName.Path,
            AppLogEventId.SettingsLoadRecovered or
            AppLogEventId.SettingsPersistenceFailed => fieldName is
                AppLogFieldName.Operation or
                AppLogFieldName.Failure or
                AppLogFieldName.Storage,
            AppLogEventId.OperationFailed => fieldName is
                AppLogFieldName.Operation or
                AppLogFieldName.Failure or
                AppLogFieldName.Storage or
                AppLogFieldName.Path,
            _ => false,
        };
    }

    private static bool IsRequiredField(
        AppLogEventId eventId,
        AppLogFieldName fieldName)
    {
        return eventId switch
        {
            AppLogEventId.PortableStorageUnavailable => fieldName is
                AppLogFieldName.Operation or
                AppLogFieldName.Failure or
                AppLogFieldName.Storage,
            AppLogEventId.LogRotationFailed => fieldName is
                AppLogFieldName.Failure or
                AppLogFieldName.Storage,
            AppLogEventId.LogDirectoryOpenFailed =>
                fieldName == AppLogFieldName.Failure,
            AppLogEventId.SettingsLoadRecovered or
            AppLogEventId.SettingsPersistenceFailed => fieldName is
                AppLogFieldName.Operation or
                AppLogFieldName.Failure or
                AppLogFieldName.Storage,
            AppLogEventId.OperationFailed => fieldName is
                AppLogFieldName.Operation or
                AppLogFieldName.Failure,
            _ => false,
        };
    }

    private static AppLogFieldValueKind GetRequiredValueKind(
        AppLogFieldName fieldName)
    {
        return fieldName switch
        {
            AppLogFieldName.Operation => AppLogFieldValueKind.OperationCode,
            AppLogFieldName.Failure => AppLogFieldValueKind.FailureCode,
            AppLogFieldName.Storage => AppLogFieldValueKind.StorageMode,
            AppLogFieldName.Path => AppLogFieldValueKind.RedactedPath,
            _ => throw new ArgumentOutOfRangeException(nameof(fieldName)),
        };
    }
}
