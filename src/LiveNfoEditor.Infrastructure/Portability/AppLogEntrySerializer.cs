using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;
using LiveNfoEditor.Core.Portability;

namespace LiveNfoEditor.Infrastructure.Portability;

internal static class AppLogEntrySerializer
{
    private static readonly byte[] NewLine = [(byte)'\n'];
    private static readonly JsonWriterOptions WriterOptions = new()
    {
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All),
    };

    public static byte[] Serialize(
        AppLogEntry entry,
        DateTimeOffset timestampUtc)
    {
        ArgumentNullException.ThrowIfNull(entry);

        using var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer, WriterOptions))
        {
            writer.WriteStartObject();
            writer.WriteString("timestampUtc", timestampUtc.ToUniversalTime());
            writer.WriteString("level", ToSnakeCase(entry.Level));
            writer.WriteString("event", ToSnakeCase(entry.EventId));
            foreach (AppLogField field in entry.Fields)
            {
                WriteField(writer, field);
            }

            writer.WriteEndObject();
            writer.Flush();
        }

        buffer.Write(NewLine);
        return buffer.ToArray();
    }

    private static void WriteField(Utf8JsonWriter writer, AppLogField field)
    {
        string propertyName = ToSnakeCase(field.Name);
        AppLogFieldValue value = field.Value;
        switch (value.Kind)
        {
            case AppLogFieldValueKind.OperationCode:
                writer.WriteString(propertyName, ToSnakeCase(value.OperationCode!.Value));
                break;
            case AppLogFieldValueKind.FailureCode:
                writer.WriteString(propertyName, ToSnakeCase(value.FailureCode!.Value));
                break;
            case AppLogFieldValueKind.StorageMode:
                writer.WriteString(propertyName, ToSnakeCase(value.StorageMode!.Value));
                break;
            case AppLogFieldValueKind.RedactedPath:
                WriteRedactedPath(writer, propertyName, value.RedactedPath!);
                break;
            default:
                throw new InvalidOperationException(
                    "The validated log entry contains an unsupported field value.");
        }
    }

    private static void WriteRedactedPath(
        Utf8JsonWriter writer,
        string propertyName,
        RedactedLogPath path)
    {
        writer.WriteStartObject(propertyName);
        writer.WriteString("scope", ToSnakeCase(path.Scope));
        if (path.FileName is not null)
        {
            writer.WriteString("fileName", path.FileName);
        }

        writer.WriteEndObject();
    }

    private static string ToSnakeCase<TEnum>(TEnum value)
        where TEnum : struct, Enum
    {
        string name = value.ToString();
        var result = new System.Text.StringBuilder(name.Length + 4);
        for (int index = 0; index < name.Length; index++)
        {
            char character = name[index];
            if (char.IsUpper(character) && index > 0)
            {
                result.Append('_');
            }

            result.Append(char.ToLowerInvariant(character));
        }

        return result.ToString();
    }
}
