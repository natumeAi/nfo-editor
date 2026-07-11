using System.Text;
using System.Text.Json;
using LiveNfoEditor.Core.Portability;
using LiveNfoEditor.Infrastructure.Portability;

namespace LiveNfoEditor.Infrastructure.Tests;

public sealed class SettingsJsonSerializerTests
{
    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Unit)]
    public void SerializeAndDeserializeRoundTripAllSupportedSettings()
    {
        ApplicationSettings settings = CreateSettings();

        byte[] content = SettingsJsonSerializer.Serialize(settings);
        SettingsJsonReadResult result = SettingsJsonSerializer.Deserialize(content);

        Assert.Equal(SettingsJsonReadStatus.Success, result.Status);
        AssertSettings(result.Settings);
    }

    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Unit)]
    public void SerializedDocumentUsesVersionedCamelCaseSchemaWithoutTheme()
    {
        byte[] content = SettingsJsonSerializer.Serialize(CreateSettings());

        using JsonDocument document = JsonDocument.Parse(content);
        JsonElement root = document.RootElement;
        Assert.Equal(1, root.GetProperty("version").GetInt32());
        Assert.True(root.TryGetProperty("recentConcertDirectory", out _));
        Assert.Equal(
            "maximized",
            root.GetProperty("window").GetProperty("state").GetString());
        Assert.DoesNotContain(
            "theme",
            Encoding.UTF8.GetString(content),
            StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Unit)]
    public void DeserializeIgnoresUnknownFields()
    {
        const string Json =
            """
            {
              "version": 1,
              "futureRoot": { "enabled": true },
              "window": {
                "left": 10,
                "top": 20,
                "width": 800,
                "height": 600,
                "state": "normal",
                "futureWindow": 42
              }
            }
            """;

        SettingsJsonReadResult result = SettingsJsonSerializer.Deserialize(
            Encoding.UTF8.GetBytes(Json));

        Assert.Equal(SettingsJsonReadStatus.Success, result.Status);
        Assert.Null(result.Settings!.RecentConcertDirectory);
        Assert.Equal(new WindowBounds(10, 20, 800, 600), result.Settings.WindowPlacement!.Bounds);
    }

    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Unit)]
    public void DeserializeUsesDefaultsForMissingOptionalFields()
    {
        SettingsJsonReadResult result = SettingsJsonSerializer.Deserialize(
            "{\"version\":1}"u8);

        Assert.Equal(SettingsJsonReadStatus.Success, result.Status);
        Assert.Same(ApplicationSettings.Default, ApplicationSettings.Default);
        Assert.Null(result.Settings!.RecentConcertDirectory);
        Assert.Null(result.Settings.WindowPlacement);
    }

    [Theory]
    [Trait(TestTraits.TestType, TestTraits.Unit)]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(99)]
    public void DeserializeReportsUnsupportedVersion(int version)
    {
        byte[] content = Encoding.UTF8.GetBytes($"{{\"version\":{version}}}");

        SettingsJsonReadResult result = SettingsJsonSerializer.Deserialize(content);

        Assert.Equal(SettingsJsonReadStatus.UnsupportedVersion, result.Status);
        Assert.Null(result.Settings);
    }

    [Theory]
    [Trait(TestTraits.TestType, TestTraits.Unit)]
    [MemberData(nameof(InvalidDocuments))]
    public void DeserializeRejectsInvalidDocuments(string json)
    {
        SettingsJsonReadResult result = SettingsJsonSerializer.Deserialize(
            Encoding.UTF8.GetBytes(json));

        Assert.Equal(SettingsJsonReadStatus.Invalid, result.Status);
        Assert.Null(result.Settings);
    }

    public static TheoryData<string> InvalidDocuments()
    {
        return new TheoryData<string>
        {
            string.Empty,
            "null",
            "[]",
            "{}",
            "{\"version\":\"1\"}",
            "{\"version\":1} trailing",
            "{\"version\":1,}",
            "{/*comment*/\"version\":1}",
            "{\"version\":1,\"recentConcertDirectory\":\"relative\"}",
            "{\"version\":1,\"window\":{}}",
            "{\"version\":1,\"window\":{" +
                "\"left\":0,\"top\":0,\"width\":0,\"height\":600," +
                "\"state\":\"normal\"}}",
            "{\"version\":1,\"window\":{" +
                "\"left\":1e999,\"top\":0,\"width\":800,\"height\":600," +
                "\"state\":\"normal\"}}",
            "{\"version\":1,\"window\":{" +
                "\"left\":\"NaN\",\"top\":0,\"width\":800,\"height\":600," +
                "\"state\":\"normal\"}}",
            "{\"version\":1,\"window\":{" +
                "\"left\":0,\"top\":0,\"width\":800,\"height\":600," +
                "\"state\":\"minimised\"}}",
            "{\"version\":1,\"window\":{" +
                "\"left\":0,\"top\":0,\"width\":800,\"height\":600," +
                "\"state\":1}}",
        };
    }

    private static ApplicationSettings CreateSettings()
    {
        string recentDirectory = Path.Combine(
            Path.GetPathRoot(Environment.SystemDirectory)!,
            "Artificial Concert");
        return ApplicationSettings.Create(
            recentDirectory,
            new WindowPlacement(
                new WindowBounds(-1200, 80, 1100, 760),
                WindowPlacementState.Maximized));
    }

    private static void AssertSettings(ApplicationSettings? settings)
    {
        Assert.NotNull(settings);
        Assert.Equal(ApplicationSettings.CurrentSchemaVersion, settings.SchemaVersion);
        Assert.Equal(CreateSettings().RecentConcertDirectory, settings.RecentConcertDirectory);
        Assert.Equal(
            new WindowBounds(-1200, 80, 1100, 760),
            settings.WindowPlacement!.Bounds);
        Assert.Equal(WindowPlacementState.Maximized, settings.WindowPlacement.State);
    }
}
