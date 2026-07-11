using System.Text;
using LiveNfoEditor.Core.Nfo;
using LiveNfoEditor.Infrastructure.Nfo;

namespace LiveNfoEditor.Infrastructure.Tests;

public sealed class NfoDocumentServiceTests
{
    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Integration)]
    public async Task LoadShowAsyncMapsUtf8FieldsWithoutChangingSourceDocument()
    {
        using var directory = new TemporaryDirectory();
        string xml =
            "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n" +
            "<tvshow source=\"fixture\">\n" +
            "  <!-- preserved comment -->\n" +
            "  <title>五月天 &amp; Friends &lt;Live&gt;</title>\n" +
            "  <year>2025</year>\n" +
            "  <plot>第一行\n第二行 &amp; 终场</plot>\n" +
            "  <unknown enabled=\"true\">keep</unknown>\n" +
            "</tvshow>\n";
        byte[] originalBytes = Encoding.UTF8.GetBytes(xml);
        string filePath = directory.WriteFile("tvshow.nfo", originalBytes);

        NfoDocumentLoadResult<ShowNfoMetadata> result =
            await CreateService().LoadShowAsync(
                filePath,
                TestContext.Current.CancellationToken);

        ShowNfoMetadata metadata = AssertValid(result);
        Assert.Equal("五月天 & Friends <Live>", metadata.Title);
        Assert.Equal(2025, metadata.Year);
        Assert.Equal("第一行\n第二行 & 终场", metadata.Plot);
        Assert.Empty(result.Warnings);
        NfoDocumentFormat format = Assert.IsType<NfoDocumentFormat>(result.Format);
        Assert.Equal(NfoTextEncoding.Utf8, format.Encoding);
        Assert.False(format.HasByteOrderMark);
        Assert.Equal(NfoNewLineStyle.Lf, format.NewLineStyle);
        Assert.Equal(
            originalBytes,
            await File.ReadAllBytesAsync(
                filePath,
                TestContext.Current.CancellationToken));
    }

    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Integration)]
    public async Task LoadEpisodeAsyncMapsAllManagedFields()
    {
        using var directory = new TemporaryDirectory();
        string xml =
            "<?xml version=\"1.0\" encoding=\"utf-8\"?>\r\n" +
            "<episodedetails>\r\n" +
            "  <title>第一日 &amp; Encore</title>\r\n" +
            "  <aired>2025-05-01</aired>\r\n" +
            "  <season>1</season>\r\n" +
            "  <episode>2</episode>\r\n" +
            "  <plot>第一行\r\n第二行</plot>\r\n" +
            "  <credits>unknown field</credits>\r\n" +
            "</episodedetails>\r\n";
        string filePath = directory.WriteUtf8File("episode.nfo", xml);

        NfoDocumentLoadResult<EpisodeNfoMetadata> result =
            await CreateService().LoadEpisodeAsync(
                filePath,
                TestContext.Current.CancellationToken);

        EpisodeNfoMetadata metadata = AssertValid(result);
        Assert.Equal("第一日 & Encore", metadata.Title);
        Assert.Equal(new DateOnly(2025, 5, 1), metadata.AiredDate);
        Assert.Equal(1, metadata.SeasonNumber);
        Assert.Equal(2, metadata.EpisodeNumber);
        Assert.Equal("第一行\n第二行", metadata.Plot);
        Assert.Empty(result.Warnings);
        Assert.Equal(
            NfoNewLineStyle.CrLf,
            Assert.IsType<NfoDocumentFormat>(result.Format).NewLineStyle);
    }

    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Integration)]
    public async Task LoadAsyncMapsMissingOptionalElementsToNull()
    {
        using var directory = new TemporaryDirectory();
        string showPath = directory.WriteUtf8File(
            "tvshow.nfo",
            "<tvshow><title>Concert</title></tvshow>");
        string episodePath = directory.WriteUtf8File(
            "episode.nfo",
            "<episodedetails><title>Episode</title></episodedetails>");
        NfoDocumentService service = CreateService();

        NfoDocumentLoadResult<ShowNfoMetadata> showResult =
            await service.LoadShowAsync(
                showPath,
                TestContext.Current.CancellationToken);
        NfoDocumentLoadResult<EpisodeNfoMetadata> episodeResult =
            await service.LoadEpisodeAsync(
                episodePath,
                TestContext.Current.CancellationToken);

        ShowNfoMetadata show = AssertValid(showResult);
        Assert.Equal("Concert", show.Title);
        Assert.Null(show.Year);
        Assert.Null(show.Plot);
        EpisodeNfoMetadata episode = AssertValid(episodeResult);
        Assert.Equal("Episode", episode.Title);
        Assert.Null(episode.AiredDate);
        Assert.Null(episode.SeasonNumber);
        Assert.Null(episode.EpisodeNumber);
        Assert.Null(episode.Plot);
    }

    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Integration)]
    public async Task LoadShowAsyncReturnsMissingForAbsentFile()
    {
        using var directory = new TemporaryDirectory();
        string filePath = Path.Combine(directory.RootPath, "missing.nfo");

        NfoDocumentLoadResult<ShowNfoMetadata> result =
            await CreateService().LoadShowAsync(
                filePath,
                TestContext.Current.CancellationToken);

        AssertFailure(result, NfoDocumentLoadStatus.Missing);
    }

    [Theory]
    [Trait(TestTraits.TestType, TestTraits.Unit)]
    [InlineData("")]
    [InlineData("<tvshow>")]
    public async Task LoadShowAsyncReturnsMalformedForInvalidXml(string xml)
    {
        var fileSystem = new RecordingNfoFileSystem
        {
            Bytes = Encoding.UTF8.GetBytes(xml),
        };

        NfoDocumentLoadResult<ShowNfoMetadata> result =
            await CreateService(fileSystem).LoadShowAsync(
                @"X:\Concert\tvshow.nfo",
                TestContext.Current.CancellationToken);

        AssertFailure(result, NfoDocumentLoadStatus.MalformedXml);
    }

    [Theory]
    [Trait(TestTraits.TestType, TestTraits.Unit)]
    [InlineData(NfoDocumentKind.Show)]
    [InlineData(NfoDocumentKind.Episode)]
    public async Task LoadAsyncDistinguishesUnexpectedRootElements(
        NfoDocumentKind documentKind)
    {
        var fileSystem = new RecordingNfoFileSystem
        {
            Bytes = Encoding.UTF8.GetBytes("<movie><title>Wrong</title></movie>"),
        };
        NfoDocumentService service = CreateService(fileSystem);

        if (documentKind == NfoDocumentKind.Show)
        {
            AssertFailure(
                await service.LoadShowAsync(
                    @"X:\Concert\tvshow.nfo",
                    TestContext.Current.CancellationToken),
                NfoDocumentLoadStatus.UnexpectedRootElement);
        }
        else
        {
            AssertFailure(
                await service.LoadEpisodeAsync(
                    @"X:\Concert\episode.nfo",
                    TestContext.Current.CancellationToken),
                NfoDocumentLoadStatus.UnexpectedRootElement);
        }
    }

    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Unit)]
    public async Task LoadShowAsyncRejectsNamespacedDocument()
    {
        var fileSystem = new RecordingNfoFileSystem
        {
            Bytes = Encoding.UTF8.GetBytes(
                "<tvshow xmlns=\"urn:unsupported\"><title>Concert</title></tvshow>"),
        };

        NfoDocumentLoadResult<ShowNfoMetadata> result =
            await CreateService(fileSystem).LoadShowAsync(
                @"X:\Concert\tvshow.nfo",
                TestContext.Current.CancellationToken);

        AssertFailure(result, NfoDocumentLoadStatus.NamespaceNotSupported);
    }

    [Theory]
    [Trait(TestTraits.TestType, TestTraits.Unit)]
    [InlineData(
        "<!DOCTYPE tvshow [<!ENTITY value \"blocked\">]>" +
        "<tvshow><title>&value;</title></tvshow>")]
    [InlineData(
        "<!DOCTYPE tvshow SYSTEM \"file:///Z:/never-read.dtd\">" +
        "<tvshow><title>Concert</title></tvshow>")]
    public async Task LoadShowAsyncProhibitsDtdAndExternalEntities(string xml)
    {
        var fileSystem = new RecordingNfoFileSystem
        {
            Bytes = Encoding.UTF8.GetBytes(xml),
        };

        NfoDocumentLoadResult<ShowNfoMetadata> result =
            await CreateService(fileSystem).LoadShowAsync(
                @"X:\Concert\tvshow.nfo",
                TestContext.Current.CancellationToken);

        AssertFailure(result, NfoDocumentLoadStatus.MalformedXml);
        Assert.Equal(1, fileSystem.ReadCallCount);
    }

    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Integration)]
    public async Task LoadShowAsyncReadsFirstDuplicateAndWarnsWithoutChangingFile()
    {
        using var directory = new TemporaryDirectory();
        string xml =
            "<tvshow>" +
            "<title>First title</title><title>Second title</title>" +
            "<year>2025</year><year>2026</year>" +
            "<plot>First plot</plot><plot>Second plot</plot>" +
            "</tvshow>";
        byte[] originalBytes = Encoding.UTF8.GetBytes(xml);
        string filePath = directory.WriteFile("tvshow.nfo", originalBytes);

        NfoDocumentLoadResult<ShowNfoMetadata> result =
            await CreateService().LoadShowAsync(
                filePath,
                TestContext.Current.CancellationToken);

        ShowNfoMetadata metadata = AssertValid(result);
        Assert.Equal("First title", metadata.Title);
        Assert.Equal(2025, metadata.Year);
        Assert.Equal("First plot", metadata.Plot);
        Assert.Collection(
            result.Warnings,
            warning => AssertDuplicateWarning(warning, "title", 2),
            warning => AssertDuplicateWarning(warning, "year", 2),
            warning => AssertDuplicateWarning(warning, "plot", 2));
        Assert.Equal(
            originalBytes,
            await File.ReadAllBytesAsync(
                filePath,
                TestContext.Current.CancellationToken));
    }

    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Unit)]
    public async Task LoadEpisodeAsyncReadsFirstDuplicateAndWarnsForEachManagedField()
    {
        string xml =
            "<episodedetails>" +
            "<title>First</title><title>Second</title>" +
            "<aired>2025-05-01</aired><aired>2025-05-02</aired>" +
            "<season>1</season><season>2</season>" +
            "<episode>3</episode><episode>4</episode>" +
            "</episodedetails>";
        var fileSystem = new RecordingNfoFileSystem
        {
            Bytes = Encoding.UTF8.GetBytes(xml),
        };

        NfoDocumentLoadResult<EpisodeNfoMetadata> result =
            await CreateService(fileSystem).LoadEpisodeAsync(
                @"X:\Concert\episode.nfo",
                TestContext.Current.CancellationToken);

        EpisodeNfoMetadata metadata = AssertValid(result);
        Assert.Equal("First", metadata.Title);
        Assert.Equal(new DateOnly(2025, 5, 1), metadata.AiredDate);
        Assert.Equal(1, metadata.SeasonNumber);
        Assert.Equal(3, metadata.EpisodeNumber);
        Assert.Collection(
            result.Warnings,
            warning => AssertDuplicateWarning(warning, "title", 2),
            warning => AssertDuplicateWarning(warning, "aired", 2),
            warning => AssertDuplicateWarning(warning, "season", 2),
            warning => AssertDuplicateWarning(warning, "episode", 2));
    }

    [Theory]
    [Trait(TestTraits.TestType, TestTraits.Unit)]
    [InlineData(NfoDocumentKind.Show)]
    [InlineData(NfoDocumentKind.Episode)]
    public async Task LoadAsyncWarnsForInvalidManagedValuesWithoutRejectingValidXml(
        NfoDocumentKind documentKind)
    {
        if (documentKind == NfoDocumentKind.Show)
        {
            var fileSystem = new RecordingNfoFileSystem
            {
                Bytes = Encoding.UTF8.GetBytes(
                    "<tvshow><title>Concert</title><year>２０２５</year></tvshow>"),
            };
            NfoDocumentLoadResult<ShowNfoMetadata> result =
                await CreateService(fileSystem).LoadShowAsync(
                @"X:\Concert\tvshow.nfo",
                TestContext.Current.CancellationToken);

            Assert.Null(AssertValid(result).Year);
            AssertInvalidValueWarning(Assert.Single(result.Warnings), "year");
            return;
        }

        var episodeFileSystem = new RecordingNfoFileSystem
        {
            Bytes = Encoding.UTF8.GetBytes(
                "<episodedetails><title>Episode</title>" +
                "<aired>2025-02-29</aired><season>0</season><episode>-1</episode>" +
                "</episodedetails>"),
        };
        NfoDocumentLoadResult<EpisodeNfoMetadata> episodeResult =
            await CreateService(episodeFileSystem).LoadEpisodeAsync(
                @"X:\Concert\episode.nfo",
                TestContext.Current.CancellationToken);

        EpisodeNfoMetadata episode = AssertValid(episodeResult);
        Assert.Null(episode.AiredDate);
        Assert.Null(episode.SeasonNumber);
        Assert.Null(episode.EpisodeNumber);
        Assert.Collection(
            episodeResult.Warnings,
            warning => AssertInvalidValueWarning(warning, "aired"),
            warning => AssertInvalidValueWarning(warning, "season"),
            warning => AssertInvalidValueWarning(warning, "episode"));
    }

    [Theory]
    [Trait(TestTraits.TestType, TestTraits.Unit)]
    [InlineData(NfoTextEncoding.Utf8, true)]
    [InlineData(NfoTextEncoding.Utf16LittleEndian, true)]
    [InlineData(NfoTextEncoding.Utf16BigEndian, true)]
    [InlineData(NfoTextEncoding.Utf16LittleEndian, false)]
    [InlineData(NfoTextEncoding.Utf16BigEndian, false)]
    public async Task LoadShowAsyncRecordsSupportedEncodingAndBom(
        NfoTextEncoding expectedEncoding,
        bool includeBom)
    {
        Encoding encoding = CreateEncoding(expectedEncoding);
        string declaredEncoding = expectedEncoding == NfoTextEncoding.Utf8
            ? "utf-8"
            : "utf-16";
        string xml =
            $"<?xml version=\"1.0\" encoding=\"{declaredEncoding}\"?>" +
            "<tvshow><title>演唱会</title><year>2025</year></tvshow>";
        byte[] bytes = Encode(xml, encoding, includeBom);
        var fileSystem = new RecordingNfoFileSystem { Bytes = bytes };

        NfoDocumentLoadResult<ShowNfoMetadata> result =
            await CreateService(fileSystem).LoadShowAsync(
                @"X:\Concert\tvshow.nfo",
                TestContext.Current.CancellationToken);

        Assert.Equal("演唱会", AssertValid(result).Title);
        NfoDocumentFormat format = Assert.IsType<NfoDocumentFormat>(result.Format);
        Assert.Equal(expectedEncoding, format.Encoding);
        Assert.Equal(includeBom, format.HasByteOrderMark);
        Assert.Equal(NfoNewLineStyle.None, format.NewLineStyle);
    }

    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Unit)]
    public async Task LoadShowAsyncRejectsUtf32()
    {
        const string xml =
            "<?xml version=\"1.0\" encoding=\"utf-32\"?>" +
            "<tvshow><title>Concert</title></tvshow>";
        byte[] bytes = Encode(xml, new UTF32Encoding(), includeBom: true);
        var fileSystem = new RecordingNfoFileSystem { Bytes = bytes };

        NfoDocumentLoadResult<ShowNfoMetadata> result =
            await CreateService(fileSystem).LoadShowAsync(
                @"X:\Concert\tvshow.nfo",
                TestContext.Current.CancellationToken);

        AssertFailure(result, NfoDocumentLoadStatus.UnsupportedEncoding);
    }

    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Unit)]
    public async Task LoadShowAsyncRejectsUnsupportedDeclaredLegacyEncoding()
    {
        const string xml =
            "<?xml version=\"1.0\" encoding=\"iso-8859-1\"?>" +
            "<tvshow><title>Concert</title></tvshow>";
        var fileSystem = new RecordingNfoFileSystem
        {
            Bytes = Encoding.UTF8.GetBytes(xml),
        };

        NfoDocumentLoadResult<ShowNfoMetadata> result =
            await CreateService(fileSystem).LoadShowAsync(
                @"X:\Concert\tvshow.nfo",
                TestContext.Current.CancellationToken);

        AssertFailure(result, NfoDocumentLoadStatus.UnsupportedEncoding);
    }

    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Unit)]
    public async Task LoadShowAsyncRejectsEncodingDeclarationThatConflictsWithBom()
    {
        const string xml =
            "<?xml version=\"1.0\" encoding=\"utf-16\"?>" +
            "<tvshow><title>Concert</title></tvshow>";
        byte[] bytes = Encode(
            xml,
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: true),
            includeBom: true);
        var fileSystem = new RecordingNfoFileSystem { Bytes = bytes };

        NfoDocumentLoadResult<ShowNfoMetadata> result =
            await CreateService(fileSystem).LoadShowAsync(
                @"X:\Concert\tvshow.nfo",
                TestContext.Current.CancellationToken);

        AssertFailure(result, NfoDocumentLoadStatus.UnsupportedEncoding);
    }

    [Theory]
    [Trait(TestTraits.TestType, TestTraits.Unit)]
    [InlineData("", NfoNewLineStyle.None)]
    [InlineData("\r\n", NfoNewLineStyle.CrLf)]
    [InlineData("\n", NfoNewLineStyle.Lf)]
    [InlineData("\r", NfoNewLineStyle.Cr)]
    public async Task LoadShowAsyncRecordsSingleNewLineStyle(
        string newLine,
        NfoNewLineStyle expectedStyle)
    {
        string xml = string.Join(
            newLine,
            "<tvshow>",
            "<title>Concert</title>",
            "</tvshow>");
        var fileSystem = new RecordingNfoFileSystem
        {
            Bytes = Encoding.UTF8.GetBytes(xml),
        };

        NfoDocumentLoadResult<ShowNfoMetadata> result =
            await CreateService(fileSystem).LoadShowAsync(
                @"X:\Concert\tvshow.nfo",
                TestContext.Current.CancellationToken);

        AssertValid(result);
        Assert.Equal(
            expectedStyle,
            Assert.IsType<NfoDocumentFormat>(result.Format).NewLineStyle);
    }

    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Unit)]
    public async Task LoadShowAsyncRecordsMixedNewLines()
    {
        const string xml =
            "<tvshow>\r\n<title>Concert</title>\n<plot>Plot</plot>\r</tvshow>";
        var fileSystem = new RecordingNfoFileSystem
        {
            Bytes = Encoding.UTF8.GetBytes(xml),
        };

        NfoDocumentLoadResult<ShowNfoMetadata> result =
            await CreateService(fileSystem).LoadShowAsync(
                @"X:\Concert\tvshow.nfo",
                TestContext.Current.CancellationToken);

        AssertValid(result);
        Assert.Equal(
            NfoNewLineStyle.Mixed,
            Assert.IsType<NfoDocumentFormat>(result.Format).NewLineStyle);
    }

    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Unit)]
    public async Task LoadShowAsyncMapsAccessFailureWithoutExceptionDetails()
    {
        var fileSystem = new RecordingNfoFileSystem
        {
            ReadException = new UnauthorizedAccessException(
                @"Access denied at \\private-server\secret-share\tvshow.nfo."),
        };

        NfoDocumentLoadResult<ShowNfoMetadata> result =
            await CreateService(fileSystem).LoadShowAsync(
                @"X:\Concert\tvshow.nfo",
                TestContext.Current.CancellationToken);

        AssertFailure(result, NfoDocumentLoadStatus.AccessFailed);
        Assert.Equal(1, fileSystem.ReadCallCount);
    }

    [Fact]
    [Trait(TestTraits.TestType, TestTraits.Unit)]
    public async Task LoadShowAsyncReturnsCanceledBeforeReadingFile()
    {
        var fileSystem = new RecordingNfoFileSystem
        {
            Bytes = Encoding.UTF8.GetBytes("<tvshow />"),
        };
        using var cancellationSource = new CancellationTokenSource();
        cancellationSource.Cancel();

        NfoDocumentLoadResult<ShowNfoMetadata> result =
            await CreateService(fileSystem).LoadShowAsync(
                @"X:\Concert\tvshow.nfo",
                cancellationSource.Token);

        AssertFailure(result, NfoDocumentLoadStatus.Canceled);
        Assert.Equal(0, fileSystem.ReadCallCount);
    }

    private static NfoDocumentService CreateService(INfoFileSystem? fileSystem = null)
    {
        return new NfoDocumentService(fileSystem ?? new SystemNfoFileSystem());
    }

    private static TMetadata AssertValid<TMetadata>(
        NfoDocumentLoadResult<TMetadata> result)
        where TMetadata : class
    {
        Assert.True(result.IsValid);
        Assert.Equal(NfoDocumentLoadStatus.Valid, result.Status);
        Assert.NotNull(result.Format);
        return Assert.IsType<TMetadata>(result.Metadata);
    }

    private static void AssertFailure<TMetadata>(
        NfoDocumentLoadResult<TMetadata> result,
        NfoDocumentLoadStatus expectedStatus)
        where TMetadata : class
    {
        Assert.False(result.IsValid);
        Assert.Equal(expectedStatus, result.Status);
        Assert.Null(result.Metadata);
        Assert.Null(result.Format);
        Assert.Empty(result.Warnings);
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

    private static void AssertInvalidValueWarning(
        NfoLoadWarning warning,
        string elementName)
    {
        Assert.Equal(NfoLoadWarningCode.InvalidManagedValue, warning.Code);
        Assert.Equal(elementName, warning.ElementName);
        Assert.Null(warning.OccurrenceCount);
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

        public Exception? ReadException { get; init; }

        public int ReadCallCount { get; private set; }

        public Task<NfoFileContent?> ReadFileAsync(
            string filePath,
            CancellationToken cancellationToken)
        {
            ReadCallCount++;
            if (ReadException is not null)
            {
                throw ReadException;
            }

            cancellationToken.ThrowIfCancellationRequested();
            NfoFileContent? result = Bytes is null
                ? null
                : new NfoFileContent(Bytes, DateTimeOffset.UnixEpoch);
            return Task.FromResult(result);
        }
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        public TemporaryDirectory()
        {
            RootPath = Path.Combine(
                Path.GetTempPath(),
                "LiveNfoEditor.Tests",
                Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(RootPath);
        }

        public string RootPath { get; }

        public string WriteUtf8File(string fileName, string content)
        {
            return WriteFile(fileName, Encoding.UTF8.GetBytes(content));
        }

        public string WriteFile(string fileName, byte[] content)
        {
            string filePath = Path.Combine(RootPath, fileName);
            File.WriteAllBytes(filePath, content);
            return filePath;
        }

        public void Dispose()
        {
            if (Directory.Exists(RootPath))
            {
                Directory.Delete(RootPath, recursive: true);
            }
        }
    }
}
