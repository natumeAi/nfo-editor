using System.Text.Json;
using System.Text.Json.Serialization;
using LiveNfoEditor.Core.Portability;

namespace LiveNfoEditor.Infrastructure.Portability;

internal static class SettingsJsonSerializer
{
    private static readonly JsonSerializerOptions SerializerOptions = CreateOptions();

    public static byte[] Serialize(ApplicationSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var document = new SettingsDocument
        {
            Version = settings.SchemaVersion,
            RecentConcertDirectory = settings.RecentConcertDirectory,
            Window = settings.WindowPlacement is null
                ? null
                : new WindowDocument
                {
                    Left = settings.WindowPlacement.Bounds.Left,
                    Top = settings.WindowPlacement.Bounds.Top,
                    Width = settings.WindowPlacement.Bounds.Width,
                    Height = settings.WindowPlacement.Bounds.Height,
                    State = settings.WindowPlacement.State,
                },
        };
        return JsonSerializer.SerializeToUtf8Bytes(document, SerializerOptions);
    }

    public static SettingsJsonReadResult Deserialize(ReadOnlySpan<byte> content)
    {
        try
        {
            SettingsDocument? document = JsonSerializer.Deserialize<SettingsDocument>(
                content,
                SerializerOptions);
            if (document?.Version is null)
            {
                return SettingsJsonReadResult.Invalid();
            }

            if (document.Version != ApplicationSettings.CurrentSchemaVersion)
            {
                return SettingsJsonReadResult.UnsupportedVersion();
            }

            WindowPlacement? placement = CreateWindowPlacement(document.Window);
            ApplicationSettings settings = ApplicationSettings.Create(
                document.RecentConcertDirectory,
                placement);
            return SettingsJsonReadResult.Success(settings);
        }
        catch (Exception exception)
            when (exception is JsonException or
                ArgumentException or
                NotSupportedException or
                OverflowException)
        {
            return SettingsJsonReadResult.Invalid();
        }
    }

    private static WindowPlacement? CreateWindowPlacement(WindowDocument? window)
    {
        if (window is null)
        {
            return null;
        }

        if (window.Left is null
            || window.Top is null
            || window.Width is null
            || window.Height is null
            || window.State is null)
        {
            throw new JsonException("The window placement is incomplete.");
        }

        return new WindowPlacement(
            new WindowBounds(
                window.Left.Value,
                window.Top.Value,
                window.Width.Value,
                window.Height.Value),
            window.State.Value);
    }

    private static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions
        {
            AllowTrailingCommas = false,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            PropertyNameCaseInsensitive = false,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            ReadCommentHandling = JsonCommentHandling.Disallow,
            WriteIndented = true,
        };
        options.Converters.Add(new JsonStringEnumConverter(
            JsonNamingPolicy.CamelCase,
            allowIntegerValues: false));
        return options;
    }

    private sealed class SettingsDocument
    {
        public int? Version { get; set; }

        public string? RecentConcertDirectory { get; set; }

        public WindowDocument? Window { get; set; }
    }

    private sealed class WindowDocument
    {
        public double? Left { get; set; }

        public double? Top { get; set; }

        public double? Width { get; set; }

        public double? Height { get; set; }

        public WindowPlacementState? State { get; set; }
    }
}

internal enum SettingsJsonReadStatus
{
    Success,
    Invalid,
    UnsupportedVersion,
}

internal sealed record SettingsJsonReadResult(
    SettingsJsonReadStatus Status,
    ApplicationSettings? Settings)
{
    public static SettingsJsonReadResult Success(ApplicationSettings settings)
    {
        return new SettingsJsonReadResult(
            SettingsJsonReadStatus.Success,
            settings);
    }

    public static SettingsJsonReadResult Invalid()
    {
        return new SettingsJsonReadResult(SettingsJsonReadStatus.Invalid, null);
    }

    public static SettingsJsonReadResult UnsupportedVersion()
    {
        return new SettingsJsonReadResult(
            SettingsJsonReadStatus.UnsupportedVersion,
            null);
    }
}
