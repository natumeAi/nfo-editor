using System.Text;
using System.Xml.Linq;
using LiveNfoEditor.Core.Nfo;
using LiveNfoEditor.Infrastructure.Nfo;

namespace LiveNfoEditor.Infrastructure.Tests;

[Trait(TestTraits.TestType, TestTraits.Unit)]
public sealed class NfoDocumentChangeTests
{
    [Fact]
    public void CreateShowCandidateUsesUtf8WithoutBomAndEscapesStructuredValues()
    {
        var fileSystem = new RecordingNfoFileSystem();
        var metadata = new ShowNfoMetadata(
            "五月天 & Friends <Live>",
            2025,
            "第一行\r\n第二行 & 终场 <Encore>");

        NfoDocumentChangeResult result =
            CreateService(fileSystem).CreateShowCandidate(metadata);

        AssertSuccess(result, NfoDocumentChangeStatus.Created, hasChanges: true);
        NfoDocumentFormat format = Assert.IsType<NfoDocumentFormat>(result.CandidateFormat);
        Assert.Equal(NfoTextEncoding.Utf8, format.Encoding);
        Assert.False(format.HasByteOrderMark);
        Assert.Equal(NfoNewLineStyle.Lf, format.NewLineStyle);
        byte[] content = result.CandidateContent.ToArray();
        Assert.False(content.AsSpan().StartsWith(Encoding.UTF8.GetPreamble()));
        Assert.Equal((byte)'\n', content[^1]);
        XDocument document = ParseCandidate(result);
        Assert.Equal("utf-8", document.Declaration?.Encoding);
        Assert.Equal("五月天 & Friends <Live>", document.Root?.Element("title")?.Value);
        Assert.Equal("2025", document.Root?.Element("year")?.Value);
        Assert.Equal(
            "第一行\n第二行 & 终场 <Encore>",
            document.Root?.Element("plot")?.Value);
        string text = DecodeCandidate(result);
        Assert.Contains("&amp;", text, StringComparison.Ordinal);
        Assert.Contains("&lt;Live&gt;", text, StringComparison.Ordinal);
        Assert.Equal(0, fileSystem.ReadCallCount);
    }

    [Fact]
    public void CreateShowCandidateOmitsEmptyOptionalElements()
    {
        var metadata = new ShowNfoMetadata("Concert", null, string.Empty);

        NfoDocumentChangeResult result =
            CreateService().CreateShowCandidate(metadata);

        XElement root = Assert.IsType<XElement>(ParseCandidate(result).Root);
        Assert.Equal(["title"], root.Elements().Select(static element => element.Name.LocalName));
        Assert.DoesNotContain("<year", DecodeCandidate(result), StringComparison.Ordinal);
        Assert.DoesNotContain("<plot", DecodeCandidate(result), StringComparison.Ordinal);
    }

    [Fact]
    public void CreateEpisodeCandidateWritesAllManagedFields()
    {
        var metadata = new EpisodeNfoMetadata(
            "第一日 & Encore",
            new DateOnly(2025, 5, 1),
            1,
            2,
            "第一行\r\n第二行");

        NfoDocumentChangeResult result =
            CreateService().CreateEpisodeCandidate(metadata);

        AssertSuccess(result, NfoDocumentChangeStatus.Created, hasChanges: true);
        XElement root = Assert.IsType<XElement>(ParseCandidate(result).Root);
        Assert.Equal("episodedetails", root.Name.LocalName);
        Assert.Equal(
            ["title", "aired", "season", "episode", "plot"],
            root.Elements().Select(static element => element.Name.LocalName));
        Assert.Equal("第一日 & Encore", root.Element("title")?.Value);
        Assert.Equal("2025-05-01", root.Element("aired")?.Value);
        Assert.Equal("1", root.Element("season")?.Value);
        Assert.Equal("2", root.Element("episode")?.Value);
        Assert.Equal("第一行\n第二行", root.Element("plot")?.Value);
        Assert.EndsWith("\n", DecodeCandidate(result), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t ")]
    public void CreateCandidatesRejectBlankRequiredTitles(string? title)
    {
        NfoDocumentService service = CreateService();

        Assert.Throws<ArgumentException>(
            () => service.CreateShowCandidate(new ShowNfoMetadata(title, 2025, null)));
        Assert.Throws<ArgumentException>(
            () => service.CreateEpisodeCandidate(
                new EpisodeNfoMetadata(title, null, 1, 1)));
    }

    [Fact]
    public async Task CreateShowUpdateCandidateAsyncUpdatesManagedFieldsInPlace()
    {
        const string xml =
            "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n" +
            "<?fixture keep?>\n" +
            "<tvshow source=\"fixture\">\n" +
            "  <!-- before title -->\n" +
            "  <title old=\"attribute\">Old title</title>\n" +
            "  <custom enabled=\"true\">keep me</custom>\n" +
            "  <year>2024</year>\n" +
            "  <?inside preserved?>\n" +
            "  <plot>Old plot</plot>\n" +
            "  <tail>last</tail>\n" +
            "</tvshow>\n";
        byte[] originalBytes = Encoding.UTF8.GetBytes(xml);
        var fileSystem = new RecordingNfoFileSystem { Bytes = originalBytes };
        ShowNfoUpdate update = CreateShowUpdate(
            title: NfoFieldEdit.Set("New & <title>"),
            year: NfoFieldEdit.Set(2025),
            plot: NfoFieldEdit.Set("Line one\nLine two & encore"));

        NfoDocumentChangeResult result =
            await CreateService(fileSystem).CreateShowUpdateCandidateAsync(
                @"X:\Concert\tvshow.nfo",
                update,
                TestContext.Current.CancellationToken);

        AssertSuccess(result, NfoDocumentChangeStatus.Updated, hasChanges: true);
        XDocument candidate = ParseCandidate(result, LoadOptions.PreserveWhitespace);
        XElement root = Assert.IsType<XElement>(candidate.Root);
        Assert.Equal("fixture", root.Attribute("source")?.Value);
        Assert.Contains(
            root.Nodes().OfType<XComment>(),
            static comment => comment.Value.Contains("before title", StringComparison.Ordinal));
        Assert.Contains(
            candidate.DescendantNodes().OfType<XProcessingInstruction>(),
            static instruction => instruction.Target == "inside");
        Assert.Contains(
            candidate.Nodes().OfType<XProcessingInstruction>(),
            static instruction => instruction.Target == "fixture");
        Assert.Equal("attribute", root.Element("title")?.Attribute("old")?.Value);
        Assert.Equal("New & <title>", root.Element("title")?.Value);
        Assert.Equal("2025", root.Element("year")?.Value);
        Assert.Equal("Line one\nLine two & encore", root.Element("plot")?.Value);
        Assert.Equal("true", root.Element("custom")?.Attribute("enabled")?.Value);
        Assert.Equal("keep me", root.Element("custom")?.Value);
        Assert.Equal(
            ["title", "custom", "year", "plot", "tail"],
            root.Elements().Select(static element => element.Name.LocalName));
        Assert.Equal(originalBytes, fileSystem.Bytes);
        Assert.Equal(1, fileSystem.ReadCallCount);
    }

    [Fact]
    public async Task UpdatePreservesCarriageReturnInUnknownElementContent()
    {
        const string xml =
            "<tvshow><title>Old</title><custom>A&#xD;B</custom></tvshow>";
        var fileSystem = new RecordingNfoFileSystem
        {
            Bytes = Encoding.UTF8.GetBytes(xml),
        };

        NfoDocumentChangeResult result =
            await CreateService(fileSystem).CreateShowUpdateCandidateAsync(
                @"X:\Concert\tvshow.nfo",
                CreateShowUpdate(title: NfoFieldEdit.Set("New")),
                TestContext.Current.CancellationToken);

        AssertSuccess(result, NfoDocumentChangeStatus.Updated, hasChanges: true);
        Assert.Equal("A\rB", ParseCandidate(result).Root?.Element("custom")?.Value);
    }

    [Fact]
    public async Task ManagedCarriageReturnAndLineFeedRemainDistinctEditValues()
    {
        const string xml =
            "<tvshow><title>Concert</title><plot>A&#xD;B</plot></tvshow>";
        var fileSystem = new RecordingNfoFileSystem
        {
            Bytes = Encoding.UTF8.GetBytes(xml),
        };

        NfoDocumentChangeResult result =
            await CreateService(fileSystem).CreateShowUpdateCandidateAsync(
                @"X:\Concert\tvshow.nfo",
                CreateShowUpdate(plot: NfoFieldEdit.Set("A\nB")),
                TestContext.Current.CancellationToken);

        AssertSuccess(result, NfoDocumentChangeStatus.Updated, hasChanges: true);
        Assert.Equal("A\nB", ParseCandidate(result).Root?.Element("plot")?.Value);
    }

    [Fact]
    public async Task CreateEpisodeUpdateCandidateAsyncUpdatesAllManagedFields()
    {
        const string xml =
            "<episodedetails><title>Old</title><aired>2024-01-02</aired>" +
            "<season>1</season><episode>2</episode><credits>keep</credits>" +
            "</episodedetails>";
        var fileSystem = new RecordingNfoFileSystem
        {
            Bytes = Encoding.UTF8.GetBytes(xml),
        };
        EpisodeNfoUpdate update = CreateEpisodeUpdate(
            title: NfoFieldEdit.Set("New episode"),
            airedDate: NfoFieldEdit.Set(new DateOnly(2025, 5, 1)),
            seasonNumber: NfoFieldEdit.Set(3),
            episodeNumber: NfoFieldEdit.Set(7),
            plot: NfoFieldEdit.Set("New plot"));

        NfoDocumentChangeResult result =
            await CreateService(fileSystem).CreateEpisodeUpdateCandidateAsync(
                @"X:\Concert\episode.nfo",
                update,
                TestContext.Current.CancellationToken);

        AssertSuccess(result, NfoDocumentChangeStatus.Updated, hasChanges: true);
        XElement root = Assert.IsType<XElement>(ParseCandidate(result).Root);
        Assert.Equal("New episode", root.Element("title")?.Value);
        Assert.Equal("2025-05-01", root.Element("aired")?.Value);
        Assert.Equal("3", root.Element("season")?.Value);
        Assert.Equal("7", root.Element("episode")?.Value);
        Assert.Equal("New plot", root.Element("plot")?.Value);
        Assert.Equal("keep", root.Element("credits")?.Value);
    }

    [Fact]
    public async Task OrdinaryDuplicateUpdateChangesFirstAndPreservesRemainingElements()
    {
        const string xml =
            "<tvshow><title>First</title><title>Second</title>" +
            "<year>2024</year><year source=\"duplicate\">1999</year>" +
            "<plot>First plot</plot><plot>Second plot</plot></tvshow>";
        var fileSystem = new RecordingNfoFileSystem
        {
            Bytes = Encoding.UTF8.GetBytes(xml),
        };
        ShowNfoUpdate update = CreateShowUpdate(
            title: NfoFieldEdit.Set("Updated"),
            year: NfoFieldEdit.Set(2025),
            plot: NfoFieldEdit.Set("Updated plot"));

        NfoDocumentChangeResult result =
            await CreateService(fileSystem).CreateShowUpdateCandidateAsync(
                @"X:\Concert\tvshow.nfo",
                update,
                TestContext.Current.CancellationToken);

        XElement root = Assert.IsType<XElement>(ParseCandidate(result).Root);
        Assert.Equal(["Updated", "Second"], root.Elements("title").Select(static item => item.Value));
        Assert.Equal(["2025", "1999"], root.Elements("year").Select(static item => item.Value));
        Assert.Equal(
            "duplicate",
            root.Elements("year").ElementAt(1).Attribute("source")?.Value);
        Assert.Equal(
            ["Updated plot", "Second plot"],
            root.Elements("plot").Select(static item => item.Value));
        Assert.Collection(
            result.Warnings,
            warning => AssertDuplicateWarning(warning, "title", 2),
            warning => AssertDuplicateWarning(warning, "year", 2),
            warning => AssertDuplicateWarning(warning, "plot", 2));
    }

    [Fact]
    public async Task ClearingShowOptionalsRemovesAllDuplicateManagedElements()
    {
        const string xml =
            "<tvshow><title>Concert</title>" +
            "<year>2024</year><year>2025</year>" +
            "<plot>First</plot><plot>Second</plot><custom>keep</custom></tvshow>";
        var fileSystem = new RecordingNfoFileSystem
        {
            Bytes = Encoding.UTF8.GetBytes(xml),
        };
        ShowNfoUpdate update = CreateShowUpdate(
            year: NfoFieldEdit.Clear<int>(),
            plot: NfoFieldEdit.Clear<string>());

        NfoDocumentChangeResult result =
            await CreateService(fileSystem).CreateShowUpdateCandidateAsync(
                @"X:\Concert\tvshow.nfo",
                update,
                TestContext.Current.CancellationToken);

        XElement root = Assert.IsType<XElement>(ParseCandidate(result).Root);
        Assert.Empty(root.Elements("year"));
        Assert.Empty(root.Elements("plot"));
        Assert.Equal("keep", root.Element("custom")?.Value);
        Assert.Collection(
            result.Warnings,
            warning => AssertDuplicateWarning(warning, "year", 2),
            warning => AssertDuplicateWarning(warning, "plot", 2));
    }

    [Fact]
    public async Task ClearingAiredDateRemovesAllDuplicateElements()
    {
        const string xml =
            "<episodedetails><title>Episode</title>" +
            "<aired>2025-05-01</aired><aired>2025-05-02</aired>" +
            "<season>1</season><episode>2</episode></episodedetails>";
        var fileSystem = new RecordingNfoFileSystem
        {
            Bytes = Encoding.UTF8.GetBytes(xml),
        };
        EpisodeNfoUpdate update = CreateEpisodeUpdate(
            airedDate: NfoFieldEdit.Clear<DateOnly>());

        NfoDocumentChangeResult result =
            await CreateService(fileSystem).CreateEpisodeUpdateCandidateAsync(
                @"X:\Concert\episode.nfo",
                update,
                TestContext.Current.CancellationToken);

        XElement root = Assert.IsType<XElement>(ParseCandidate(result).Root);
        Assert.Empty(root.Elements("aired"));
        AssertDuplicateWarning(Assert.Single(result.Warnings), "aired", 2);
    }

    [Fact]
    public async Task EpisodePlotUpdatePreservesUnknownContentAndClearingRemovesDuplicates()
    {
        const string xml =
            "<episodedetails source=\"fixture\"><title>Episode</title>" +
            "<season>1</season><episode>2</episode><custom>keep</custom>" +
            "<plot first=\"true\">First</plot><plot>Second</plot></episodedetails>";
        var fileSystem = new RecordingNfoFileSystem { Bytes = Encoding.UTF8.GetBytes(xml) };

        NfoDocumentChangeResult updated =
            await CreateService(fileSystem).CreateEpisodeUpdateCandidateAsync(
                @"X:\Concert\episode.nfo",
                CreateEpisodeUpdate(plot: NfoFieldEdit.Set("Updated")),
                TestContext.Current.CancellationToken);

        XElement updatedRoot = Assert.IsType<XElement>(ParseCandidate(updated).Root);
        Assert.Equal(["Updated", "Second"], updatedRoot.Elements("plot").Select(static item => item.Value));
        Assert.Equal("true", updatedRoot.Elements("plot").First().Attribute("first")?.Value);
        Assert.Equal("keep", updatedRoot.Element("custom")?.Value);
        AssertDuplicateWarning(Assert.Single(updated.Warnings), "plot", 2);

        NfoDocumentChangeResult cleared =
            await CreateService(fileSystem).CreateEpisodeUpdateCandidateAsync(
                @"X:\Concert\episode.nfo",
                CreateEpisodeUpdate(plot: NfoFieldEdit.Clear<string>()),
                TestContext.Current.CancellationToken);

        XElement clearedRoot = Assert.IsType<XElement>(ParseCandidate(cleared).Root);
        Assert.Empty(clearedRoot.Elements("plot"));
        Assert.Equal("keep", clearedRoot.Element("custom")?.Value);
        AssertDuplicateWarning(Assert.Single(cleared.Warnings), "plot", 2);
    }

    [Fact]
    public async Task UnchangedEditsPreserveInvalidAndDuplicateManagedContent()
    {
        const string xml =
            "<tvshow><title>Old</title>" +
            "<year>invalid</year><year>2025</year>" +
            "<plot>Original</plot></tvshow>";
        var fileSystem = new RecordingNfoFileSystem
        {
            Bytes = Encoding.UTF8.GetBytes(xml),
        };
        ShowNfoUpdate update = CreateShowUpdate(
            title: NfoFieldEdit.Set("New"));

        NfoDocumentChangeResult result =
            await CreateService(fileSystem).CreateShowUpdateCandidateAsync(
                @"X:\Concert\tvshow.nfo",
                update,
                TestContext.Current.CancellationToken);

        XElement root = Assert.IsType<XElement>(ParseCandidate(result).Root);
        Assert.Equal(["invalid", "2025"], root.Elements("year").Select(static item => item.Value));
        Assert.Equal("Original", root.Element("plot")?.Value);
        Assert.Collection(
            result.Warnings,
            warning => AssertDuplicateWarning(warning, "year", 2),
            warning => Assert.Equal(NfoLoadWarningCode.InvalidManagedValue, warning.Code));
    }

    [Fact]
    public async Task NoEffectiveEditReturnsUnchangedWithExactOriginalBytes()
    {
        const string xml =
            "<?xml version=\"1.0\" encoding=\"utf-8\"?>\r\n" +
            "<tvshow><title>Concert</title><year>2025</year></tvshow>\r\n";
        byte[] originalBytes = Encode(
            xml,
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: true),
            includeBom: true);
        var fileSystem = new RecordingNfoFileSystem { Bytes = originalBytes };
        ShowNfoUpdate update = CreateShowUpdate(
            title: NfoFieldEdit.Set("Concert"),
            year: NfoFieldEdit.Set(2025));

        NfoDocumentChangeResult result =
            await CreateService(fileSystem).CreateShowUpdateCandidateAsync(
                @"X:\Concert\tvshow.nfo",
                update,
                TestContext.Current.CancellationToken);

        AssertSuccess(result, NfoDocumentChangeStatus.Unchanged, hasChanges: false);
        Assert.Equal(originalBytes, result.CandidateContent.ToArray());
        Assert.Equal(
            new NfoDocumentFormat(
                NfoTextEncoding.Utf8,
                HasByteOrderMark: true,
                NfoNewLineStyle.CrLf),
            result.CandidateFormat);
    }

    [Theory]
    [InlineData("\r\n", NfoNewLineStyle.CrLf)]
    [InlineData("\r", NfoNewLineStyle.Cr)]
    public async Task SemanticallyUnchangedMultilinePlotKeepsExactSourceBytes(
        string newLine,
        NfoNewLineStyle expectedStyle)
    {
        string xml =
            $"<tvshow>{newLine}  <title>Concert</title>{newLine}" +
            $"  <plot>First{newLine}Second</plot>{newLine}</tvshow>{newLine}";
        byte[] originalBytes = Encoding.UTF8.GetBytes(xml);
        var fileSystem = new RecordingNfoFileSystem { Bytes = originalBytes };
        ShowNfoUpdate update = CreateShowUpdate(
            plot: NfoFieldEdit.Set("First\nSecond"));

        NfoDocumentChangeResult result =
            await CreateService(fileSystem).CreateShowUpdateCandidateAsync(
                @"X:\Concert\tvshow.nfo",
                update,
                TestContext.Current.CancellationToken);

        AssertSuccess(result, NfoDocumentChangeStatus.Unchanged, hasChanges: false);
        Assert.Equal(originalBytes, result.CandidateContent.ToArray());
        Assert.Equal(
            expectedStyle,
            Assert.IsType<NfoDocumentFormat>(result.CandidateFormat).NewLineStyle);
    }

    [Theory]
    [InlineData("<tvshow><year>2024</year></tvshow>")]
    [InlineData("<tvshow><title>   </title><year>2024</year></tvshow>")]
    public async Task UpdateRejectsBlankEffectiveSourceTitle(string xml)
    {
        var fileSystem = new RecordingNfoFileSystem
        {
            Bytes = Encoding.UTF8.GetBytes(xml),
        };

        NfoDocumentChangeResult result =
            await CreateService(fileSystem).CreateShowUpdateCandidateAsync(
                @"X:\Concert\tvshow.nfo",
                CreateShowUpdate(year: NfoFieldEdit.Set(2025)),
                TestContext.Current.CancellationToken);

        Assert.False(result.IsSuccess);
        Assert.Equal(NfoDocumentChangeStatus.InvalidMetadata, result.Status);
        Assert.False(result.HasChanges);
        Assert.True(result.CandidateContent.IsEmpty);
        Assert.Equal(1, fileSystem.ReadCallCount);
    }

    [Theory]
    [InlineData(NfoTextEncoding.Utf8, false)]
    [InlineData(NfoTextEncoding.Utf8, true)]
    [InlineData(NfoTextEncoding.Utf16LittleEndian, false)]
    [InlineData(NfoTextEncoding.Utf16LittleEndian, true)]
    [InlineData(NfoTextEncoding.Utf16BigEndian, false)]
    [InlineData(NfoTextEncoding.Utf16BigEndian, true)]
    public async Task UpdatePreservesSupportedEncodingAndBom(
        NfoTextEncoding encodingKind,
        bool includeBom)
    {
        Encoding encoding = CreateEncoding(encodingKind);
        string declaredEncoding = encodingKind == NfoTextEncoding.Utf8
            ? "utf-8"
            : "utf-16";
        string xml =
            $"<?xml version=\"1.0\" encoding=\"{declaredEncoding}\"?>" +
            "<tvshow><title>旧标题</title></tvshow>";
        var fileSystem = new RecordingNfoFileSystem
        {
            Bytes = Encode(xml, encoding, includeBom),
        };
        ShowNfoUpdate update = CreateShowUpdate(
            title: NfoFieldEdit.Set("新标题 & Encore"));

        NfoDocumentChangeResult result =
            await CreateService(fileSystem).CreateShowUpdateCandidateAsync(
                @"X:\Concert\tvshow.nfo",
                update,
                TestContext.Current.CancellationToken);

        NfoDocumentFormat format = Assert.IsType<NfoDocumentFormat>(result.CandidateFormat);
        Assert.Equal(encodingKind, format.Encoding);
        Assert.Equal(includeBom, format.HasByteOrderMark);
        byte[] content = result.CandidateContent.ToArray();
        Assert.Equal(includeBom, content.AsSpan().StartsWith(encoding.GetPreamble()));
        Assert.Equal("新标题 & Encore", ParseCandidate(result).Root?.Element("title")?.Value);
    }

    [Theory]
    [InlineData(NfoTextEncoding.Utf16LittleEndian)]
    [InlineData(NfoTextEncoding.Utf16BigEndian)]
    public async Task UpdateRejectsUndeclaredUtf16WithoutBom(
        NfoTextEncoding encodingKind)
    {
        Encoding encoding = CreateEncoding(encodingKind);
        const string xml = "<tvshow><title>Old</title></tvshow>";
        var fileSystem = new RecordingNfoFileSystem
        {
            Bytes = Encode(xml, encoding, includeBom: false),
        };

        NfoDocumentChangeResult result =
            await CreateService(fileSystem).CreateShowUpdateCandidateAsync(
                @"X:\Concert\tvshow.nfo",
                CreateShowUpdate(title: NfoFieldEdit.Set("New")),
                TestContext.Current.CancellationToken);

        Assert.False(result.IsSuccess);
        Assert.Equal(NfoDocumentChangeStatus.UnsupportedEncoding, result.Status);
        Assert.True(result.CandidateContent.IsEmpty);
    }

    [Theory]
    [InlineData("\r\n", NfoNewLineStyle.CrLf)]
    [InlineData("\n", NfoNewLineStyle.Lf)]
    [InlineData("\r", NfoNewLineStyle.Cr)]
    public async Task UpdatePreservesSingleNewLineStyle(
        string newLine,
        NfoNewLineStyle expectedStyle)
    {
        string xml = string.Join(
            newLine,
            "<tvshow>",
            "  <title>Old</title>",
            "  <plot>Old plot</plot>",
            "</tvshow>",
            string.Empty);
        var fileSystem = new RecordingNfoFileSystem
        {
            Bytes = Encoding.UTF8.GetBytes(xml),
        };
        ShowNfoUpdate update = CreateShowUpdate(
            plot: NfoFieldEdit.Set("One\r\nTwo\nThree\rFour"));

        NfoDocumentChangeResult result =
            await CreateService(fileSystem).CreateShowUpdateCandidateAsync(
                @"X:\Concert\tvshow.nfo",
                update,
                TestContext.Current.CancellationToken);

        Assert.Equal(
            expectedStyle,
            Assert.IsType<NfoDocumentFormat>(result.CandidateFormat).NewLineStyle);
        Assert.Equal(
            "One\nTwo\nThree\nFour",
            ParseCandidate(result).Root?.Element("plot")?.Value);
    }

    [Fact]
    public async Task UpdatePreservesMixedExistingNewLines()
    {
        const string xml =
            "<tvshow>\r\n<title>Old</title>\n<custom>keep</custom>\r" +
            "<plot>Old</plot>\r\n</tvshow>";
        var fileSystem = new RecordingNfoFileSystem
        {
            Bytes = Encoding.UTF8.GetBytes(xml),
        };
        ShowNfoUpdate update = CreateShowUpdate(
            title: NfoFieldEdit.Set("New"));

        NfoDocumentChangeResult result =
            await CreateService(fileSystem).CreateShowUpdateCandidateAsync(
                @"X:\Concert\tvshow.nfo",
                update,
                TestContext.Current.CancellationToken);

        Assert.Equal(
            NfoNewLineStyle.Mixed,
            Assert.IsType<NfoDocumentFormat>(result.CandidateFormat).NewLineStyle);
        Assert.Equal("keep", ParseCandidate(result).Root?.Element("custom")?.Value);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UpdatePreservesTrailingNewLinePresence(bool hasTrailingNewLine)
    {
        string xml = "<tvshow><title>Old</title></tvshow>" +
            (hasTrailingNewLine ? "\n" : string.Empty);
        var fileSystem = new RecordingNfoFileSystem
        {
            Bytes = Encoding.UTF8.GetBytes(xml),
        };
        ShowNfoUpdate update = CreateShowUpdate(
            title: NfoFieldEdit.Set("New"));

        NfoDocumentChangeResult result =
            await CreateService(fileSystem).CreateShowUpdateCandidateAsync(
                @"X:\Concert\tvshow.nfo",
                update,
                TestContext.Current.CancellationToken);

        Assert.Equal(
            hasTrailingNewLine,
            DecodeCandidate(result).EndsWith('\n'));
    }

    [Fact]
    public async Task UpdateInsertsMissingManagedElementWithoutReorderingExistingElements()
    {
        const string xml =
            "<tvshow>\n  <title>Concert</title>\n  <custom>keep</custom>\n" +
            "  <plot>Plot</plot>\n</tvshow>\n";
        var fileSystem = new RecordingNfoFileSystem
        {
            Bytes = Encoding.UTF8.GetBytes(xml),
        };
        ShowNfoUpdate update = CreateShowUpdate(year: NfoFieldEdit.Set(2025));

        NfoDocumentChangeResult result =
            await CreateService(fileSystem).CreateShowUpdateCandidateAsync(
                @"X:\Concert\tvshow.nfo",
                update,
                TestContext.Current.CancellationToken);

        XElement root = Assert.IsType<XElement>(ParseCandidate(result).Root);
        Assert.Equal(
            ["title", "custom", "year", "plot"],
            root.Elements().Select(static element => element.Name.LocalName));
    }

    [Fact]
    public async Task UpdateReturnsSourceFailureWithoutCandidateContent()
    {
        var fileSystem = new RecordingNfoFileSystem
        {
            Bytes = Encoding.UTF8.GetBytes("<movie><title>Wrong</title></movie>"),
        };

        NfoDocumentChangeResult result =
            await CreateService(fileSystem).CreateShowUpdateCandidateAsync(
                @"X:\Concert\tvshow.nfo",
                CreateShowUpdate(title: NfoFieldEdit.Set("New")),
                TestContext.Current.CancellationToken);

        Assert.False(result.IsSuccess);
        Assert.False(result.HasChanges);
        Assert.Equal(NfoDocumentChangeStatus.UnexpectedRootElement, result.Status);
        Assert.True(result.CandidateContent.IsEmpty);
        Assert.Null(result.CandidateFormat);
        Assert.Empty(result.Warnings);
    }

    [Fact]
    public async Task CanceledUpdateDoesNotReadSource()
    {
        var fileSystem = new RecordingNfoFileSystem
        {
            Bytes = Encoding.UTF8.GetBytes("<tvshow><title>Old</title></tvshow>"),
        };
        using var cancellationSource = new CancellationTokenSource();
        cancellationSource.Cancel();

        NfoDocumentChangeResult result =
            await CreateService(fileSystem).CreateShowUpdateCandidateAsync(
                @"X:\Concert\tvshow.nfo",
                CreateShowUpdate(title: NfoFieldEdit.Set("New")),
                cancellationSource.Token);

        Assert.Equal(NfoDocumentChangeStatus.Canceled, result.Status);
        Assert.Equal(0, fileSystem.ReadCallCount);
    }

    [Fact]
    public async Task InvalidRequiredEditIsRejectedBeforeReadingSource()
    {
        var fileSystem = new RecordingNfoFileSystem
        {
            Bytes = Encoding.UTF8.GetBytes("<tvshow><title>Old</title></tvshow>"),
        };

        await Assert.ThrowsAsync<ArgumentException>(
            () => CreateService(fileSystem).CreateShowUpdateCandidateAsync(
                @"X:\Concert\tvshow.nfo",
                CreateShowUpdate(title: NfoFieldEdit.Clear<string>()),
                TestContext.Current.CancellationToken));
        Assert.Equal(0, fileSystem.ReadCallCount);
    }

    [Theory]
    [InlineData("", NfoDocumentKind.Show)]
    [InlineData(" \t ", NfoDocumentKind.Show)]
    [InlineData("", NfoDocumentKind.Episode)]
    [InlineData(" \t ", NfoDocumentKind.Episode)]
    public async Task BlankRequiredEditIsRejectedBeforeReadingSource(
        string title,
        NfoDocumentKind documentKind)
    {
        var fileSystem = new RecordingNfoFileSystem
        {
            Bytes = Encoding.UTF8.GetBytes("<tvshow><title>Old</title></tvshow>"),
        };
        NfoDocumentService service = CreateService(fileSystem);

        Func<Task> action = documentKind == NfoDocumentKind.Show
            ? () => service.CreateShowUpdateCandidateAsync(
                @"X:\Concert\tvshow.nfo",
                CreateShowUpdate(title: NfoFieldEdit.Set(title)),
                TestContext.Current.CancellationToken)
            : () => service.CreateEpisodeUpdateCandidateAsync(
                @"X:\Concert\episode.nfo",
                CreateEpisodeUpdate(title: NfoFieldEdit.Set(title)),
                TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<ArgumentException>(action);
        Assert.Equal(0, fileSystem.ReadCallCount);
    }

    [Theory]
    [InlineData("load", ".mkv")]
    [InlineData("load", ".STRM")]
    [InlineData("update", ".mkv")]
    [InlineData("update", ".STRM")]
    public async Task NfoServiceRejectsMediaPathBeforeReading(
        string operation,
        string extension)
    {
        var fileSystem = new RecordingNfoFileSystem
        {
            Bytes = Encoding.UTF8.GetBytes("<tvshow><title>Never read</title></tvshow>"),
        };
        NfoDocumentService service = CreateService(fileSystem);
        string mediaPath = @"X:\Concert\entry" + extension;

        Func<Task> action = operation switch
        {
            "load" => () => service.LoadShowAsync(
                mediaPath,
                TestContext.Current.CancellationToken),
            "update" => () => service.CreateShowUpdateCandidateAsync(
                mediaPath,
                CreateShowUpdate(title: NfoFieldEdit.Set("New")),
                TestContext.Current.CancellationToken),
            _ => throw new ArgumentOutOfRangeException(nameof(operation)),
        };

        await Assert.ThrowsAsync<ArgumentException>(action);
        Assert.Equal(0, fileSystem.ReadCallCount);
    }

    private static NfoDocumentService CreateService(INfoFileSystem? fileSystem = null)
    {
        return new NfoDocumentService(fileSystem ?? new RecordingNfoFileSystem());
    }

    private static ShowNfoUpdate CreateShowUpdate(
        NfoFieldEdit<string>? title = null,
        NfoFieldEdit<int>? year = null,
        NfoFieldEdit<string>? plot = null)
    {
        return new ShowNfoUpdate(
            title ?? NfoFieldEdit.Unchanged<string>(),
            year ?? NfoFieldEdit.Unchanged<int>(),
            plot ?? NfoFieldEdit.Unchanged<string>());
    }

    private static EpisodeNfoUpdate CreateEpisodeUpdate(
        NfoFieldEdit<string>? title = null,
        NfoFieldEdit<DateOnly>? airedDate = null,
        NfoFieldEdit<int>? seasonNumber = null,
        NfoFieldEdit<int>? episodeNumber = null,
        NfoFieldEdit<string>? plot = null)
    {
        return new EpisodeNfoUpdate(
            title ?? NfoFieldEdit.Unchanged<string>(),
            airedDate ?? NfoFieldEdit.Unchanged<DateOnly>(),
            seasonNumber ?? NfoFieldEdit.Unchanged<int>(),
            episodeNumber ?? NfoFieldEdit.Unchanged<int>(),
            plot ?? NfoFieldEdit.Unchanged<string>());
    }

    private static void AssertSuccess(
        NfoDocumentChangeResult result,
        NfoDocumentChangeStatus expectedStatus,
        bool hasChanges)
    {
        Assert.True(result.IsSuccess);
        Assert.Equal(expectedStatus, result.Status);
        Assert.Equal(hasChanges, result.HasChanges);
        Assert.False(result.CandidateContent.IsEmpty);
        Assert.NotNull(result.CandidateFormat);
    }

    private static void AssertDuplicateWarning(
        NfoLoadWarning warning,
        string elementName,
        int occurrenceCount)
    {
        Assert.Equal(NfoLoadWarningCode.DuplicateManagedElement, warning.Code);
        Assert.Equal(elementName, warning.ElementName);
        Assert.Equal(occurrenceCount, warning.OccurrenceCount);
    }

    private static XDocument ParseCandidate(
        NfoDocumentChangeResult result,
        LoadOptions loadOptions = LoadOptions.None)
    {
        using var stream = new MemoryStream(result.CandidateContent.ToArray(), writable: false);
        return XDocument.Load(stream, loadOptions);
    }

    private static string DecodeCandidate(NfoDocumentChangeResult result)
    {
        NfoDocumentFormat format = Assert.IsType<NfoDocumentFormat>(result.CandidateFormat);
        Encoding encoding = CreateEncoding(format.Encoding);
        byte[] content = result.CandidateContent.ToArray();
        int preambleLength = format.HasByteOrderMark
            ? encoding.GetPreamble().Length
            : 0;
        return encoding.GetString(content, preambleLength, content.Length - preambleLength);
    }

    private static Encoding CreateEncoding(NfoTextEncoding encoding)
    {
        return encoding switch
        {
            NfoTextEncoding.Utf8 => new UTF8Encoding(encoderShouldEmitUTF8Identifier: true),
            NfoTextEncoding.Utf16LittleEndian => new UnicodeEncoding(
                bigEndian: false,
                byteOrderMark: true),
            NfoTextEncoding.Utf16BigEndian => new UnicodeEncoding(
                bigEndian: true,
                byteOrderMark: true),
            _ => throw new ArgumentOutOfRangeException(nameof(encoding)),
        };
    }

    private static byte[] Encode(string text, Encoding encoding, bool includeBom)
    {
        byte[] content = encoding.GetBytes(text);
        return includeBom ? [.. encoding.GetPreamble(), .. content] : content;
    }

    private sealed class RecordingNfoFileSystem : INfoFileSystem
    {
        public byte[]? Bytes { get; init; }

        public int ReadCallCount { get; private set; }

        public Task<NfoFileContent?> ReadFileAsync(
            string filePath,
            CancellationToken cancellationToken)
        {
            ReadCallCount++;
            cancellationToken.ThrowIfCancellationRequested();
            NfoFileContent? result = Bytes is null
                ? null
                : new NfoFileContent(Bytes, DateTimeOffset.UnixEpoch);
            return Task.FromResult(result);
        }
    }

}
