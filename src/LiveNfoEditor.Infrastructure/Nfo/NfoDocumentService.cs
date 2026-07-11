using System.Globalization;
using System.Security;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using LiveNfoEditor.Core.Nfo;
using LiveNfoEditor.Core.Validation;

namespace LiveNfoEditor.Infrastructure.Nfo;

public sealed class NfoDocumentService : INfoDocumentService
{
    private const string ShowRootElementName = "tvshow";
    private const string EpisodeRootElementName = "episodedetails";

    private static readonly string[] ShowManagedElementOrder =
        ["title", "year", "plot"];

    private static readonly string[] EpisodeManagedElementOrder =
        ["title", "aired", "season", "episode", "plot"];

    private static readonly NfoDocumentFormat NewDocumentFormat = new(
        NfoTextEncoding.Utf8,
        HasByteOrderMark: false,
        NfoNewLineStyle.Lf);

    private readonly INfoFileSystem fileSystem;

    public NfoDocumentService(INfoFileSystem fileSystem)
    {
        ArgumentNullException.ThrowIfNull(fileSystem);
        this.fileSystem = fileSystem;
    }

    public NfoCandidateValidationStatus ValidateCandidate(
        NfoDocumentKind documentKind,
        ReadOnlyMemory<byte> candidateContent)
    {
        if (!Enum.IsDefined(documentKind))
        {
            throw new ArgumentOutOfRangeException(nameof(documentKind));
        }

        if (candidateContent.IsEmpty)
        {
            return NfoCandidateValidationStatus.Empty;
        }

        byte[] bytes = candidateContent.ToArray();
        NfoFileSnapshot snapshot = NfoSnapshotFactory.Create(
            bytes,
            DateTimeOffset.UnixEpoch);
        return documentKind switch
        {
            NfoDocumentKind.Show => ValidateShowCandidate(bytes, snapshot),
            NfoDocumentKind.Episode => ValidateEpisodeCandidate(bytes, snapshot),
            _ => throw new ArgumentOutOfRangeException(nameof(documentKind)),
        };
    }

    public NfoDocumentChangeResult CreateShowCandidate(ShowNfoMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        ValidateTitle(metadata.Title, nameof(metadata));
        ValidateYear(metadata.Year, nameof(metadata));

        var root = new XElement(
            ShowRootElementName,
            new XElement("title", NormalizeNewLines(metadata.Title!, NfoNewLineStyle.Lf)));
        if (metadata.Year.HasValue)
        {
            root.Add(new XElement(
                "year",
                metadata.Year.Value.ToString(CultureInfo.InvariantCulture)));
        }

        if (!string.IsNullOrEmpty(metadata.Plot))
        {
            root.Add(new XElement(
                "plot",
                NormalizeNewLines(metadata.Plot, NfoNewLineStyle.Lf)));
        }

        return CreateNewDocumentCandidate(root);
    }

    public NfoDocumentChangeResult CreateEpisodeCandidate(EpisodeNfoMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        ValidateTitle(metadata.Title, nameof(metadata));
        ValidatePositiveNumber(metadata.SeasonNumber, "Season number", nameof(metadata));
        ValidatePositiveNumber(metadata.EpisodeNumber, "Episode number", nameof(metadata));

        var root = new XElement(
            EpisodeRootElementName,
            new XElement("title", NormalizeNewLines(metadata.Title!, NfoNewLineStyle.Lf)));
        if (metadata.AiredDate.HasValue)
        {
            root.Add(new XElement(
                "aired",
                AiredDateTextParser.Format(metadata.AiredDate.Value)));
        }

        root.Add(
            new XElement(
                "season",
                metadata.SeasonNumber.GetValueOrDefault().ToString(
                    CultureInfo.InvariantCulture)),
            new XElement(
                "episode",
                metadata.EpisodeNumber.GetValueOrDefault().ToString(
                    CultureInfo.InvariantCulture)));
        if (!string.IsNullOrEmpty(metadata.Plot))
        {
            root.Add(new XElement(
                "plot",
                NormalizeNewLines(metadata.Plot, NfoNewLineStyle.Lf)));
        }

        return CreateNewDocumentCandidate(root);
    }

    public async Task<NfoDocumentLoadResult<ShowNfoMetadata>> LoadShowAsync(
        string nfoFilePath,
        CancellationToken cancellationToken)
    {
        ParsedNfoDocument<ShowNfoMetadata> parsed = await ReadAndParseAsync(
            nfoFilePath,
            ShowRootElementName,
            MapShowMetadata,
            cancellationToken).ConfigureAwait(false);

        return CreateLoadResult(parsed);
    }

    public async Task<NfoDocumentLoadResult<EpisodeNfoMetadata>> LoadEpisodeAsync(
        string nfoFilePath,
        CancellationToken cancellationToken)
    {
        ParsedNfoDocument<EpisodeNfoMetadata> parsed = await ReadAndParseAsync(
            nfoFilePath,
            EpisodeRootElementName,
            MapEpisodeMetadata,
            cancellationToken).ConfigureAwait(false);

        return CreateLoadResult(parsed);
    }

    public async Task<NfoDocumentChangeResult> CreateShowUpdateCandidateAsync(
        string nfoFilePath,
        ShowNfoUpdate update,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(update);
        ValidateTitleEdit(update.Title, nameof(update));
        ValidateYearEdit(update.Year, nameof(update));

        ParsedNfoDocument<ShowNfoMetadata> parsed = await ReadAndParseAsync(
            nfoFilePath,
            ShowRootElementName,
            MapShowMetadata,
            cancellationToken).ConfigureAwait(false);
        if (!parsed.IsValid)
        {
            return CreateChangeFailure(parsed.Status);
        }

        if (!HasValidEffectiveTitle(parsed.Metadata!.Title, update.Title))
        {
            return NfoDocumentChangeResult.CreateFailure(
                NfoDocumentChangeStatus.InvalidMetadata);
        }

        XElement root = parsed.Document!.Root!;
        bool hasChanges = false;
        hasChanges |= ApplyFieldEdit(
            root,
            "title",
            update.Title,
            static value => value,
            allowClear: false,
            ShowManagedElementOrder);
        hasChanges |= ApplyFieldEdit(
            root,
            "year",
            update.Year,
            static value => value.ToString(CultureInfo.InvariantCulture),
            allowClear: true,
            ShowManagedElementOrder);
        hasChanges |= ApplyFieldEdit(
            root,
            "plot",
            update.Plot,
            static value => value,
            allowClear: true,
            ShowManagedElementOrder);

        return CreateUpdateCandidate(parsed, hasChanges);
    }

    public async Task<NfoDocumentChangeResult> CreateEpisodeUpdateCandidateAsync(
        string nfoFilePath,
        EpisodeNfoUpdate update,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(update);
        ValidateTitleEdit(update.Title, nameof(update));
        ValidateRequiredNumberEdit(
            update.SeasonNumber,
            "Season number",
            nameof(update));
        ValidateRequiredNumberEdit(
            update.EpisodeNumber,
            "Episode number",
            nameof(update));

        ParsedNfoDocument<EpisodeNfoMetadata> parsed = await ReadAndParseAsync(
            nfoFilePath,
            EpisodeRootElementName,
            MapEpisodeMetadata,
            cancellationToken).ConfigureAwait(false);
        if (!parsed.IsValid)
        {
            return CreateChangeFailure(parsed.Status);
        }

        if (!HasValidEffectiveTitle(parsed.Metadata!.Title, update.Title))
        {
            return NfoDocumentChangeResult.CreateFailure(
                NfoDocumentChangeStatus.InvalidMetadata);
        }

        XElement root = parsed.Document!.Root!;
        bool hasChanges = false;
        hasChanges |= ApplyFieldEdit(
            root,
            "title",
            update.Title,
            static value => value,
            allowClear: false,
            EpisodeManagedElementOrder);
        hasChanges |= ApplyFieldEdit(
            root,
            "aired",
            update.AiredDate,
            AiredDateTextParser.Format,
            allowClear: true,
            EpisodeManagedElementOrder);
        hasChanges |= ApplyFieldEdit(
            root,
            "season",
            update.SeasonNumber,
            static value => value.ToString(CultureInfo.InvariantCulture),
            allowClear: false,
            EpisodeManagedElementOrder);
        hasChanges |= ApplyFieldEdit(
            root,
            "episode",
            update.EpisodeNumber,
            static value => value.ToString(CultureInfo.InvariantCulture),
            allowClear: false,
            EpisodeManagedElementOrder);
        hasChanges |= ApplyFieldEdit(
            root,
            "plot",
            update.Plot,
            static value => value,
            allowClear: true,
            EpisodeManagedElementOrder);

        return CreateUpdateCandidate(parsed, hasChanges);
    }

    private async Task<ParsedNfoDocument<TMetadata>> ReadAndParseAsync<TMetadata>(
        string nfoFilePath,
        string expectedRootElementName,
        Func<XElement, List<NfoLoadWarning>, TMetadata> mapMetadata,
        CancellationToken cancellationToken)
        where TMetadata : class
    {
        ValidateNfoFilePath(nfoFilePath);

        if (cancellationToken.IsCancellationRequested)
        {
            return ParsedNfoDocument<TMetadata>.CreateFailure(
                NfoDocumentLoadStatus.Canceled);
        }

        try
        {
            NfoFileContent? fileContent = await fileSystem.ReadFileAsync(
                nfoFilePath,
                cancellationToken).ConfigureAwait(false);
            if (fileContent is null)
            {
                return ParsedNfoDocument<TMetadata>.CreateFailure(
                    NfoDocumentLoadStatus.Missing,
                    NfoFileSnapshot.Missing);
            }

            byte[] bytes = fileContent.Content.ToArray();
            NfoFileSnapshot snapshot = NfoSnapshotFactory.Create(fileContent);

            return await Task.Run(
                () => ParseDocument(
                    bytes,
                    snapshot,
                    expectedRootElementName,
                    mapMetadata,
                    cancellationToken),
                CancellationToken.None).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return ParsedNfoDocument<TMetadata>.CreateFailure(
                NfoDocumentLoadStatus.Canceled);
        }
        catch (UnauthorizedAccessException)
        {
            return CreateAccessFailure<TMetadata>();
        }
        catch (SecurityException)
        {
            return CreateAccessFailure<TMetadata>();
        }
        catch (IOException)
        {
            return CreateAccessFailure<TMetadata>();
        }
        catch (ArgumentException)
        {
            return CreateAccessFailure<TMetadata>();
        }
        catch (NotSupportedException)
        {
            return CreateAccessFailure<TMetadata>();
        }
    }

    private static ParsedNfoDocument<TMetadata> ParseDocument<TMetadata>(
        byte[] bytes,
        NfoFileSnapshot snapshot,
        string expectedRootElementName,
        Func<XElement, List<NfoLoadWarning>, TMetadata> mapMetadata,
        CancellationToken cancellationToken)
        where TMetadata : class
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!NfoTextInspector.TryInspect(
            bytes,
            out string sourceText,
            out NfoDocumentFormat? format))
        {
            return ParsedNfoDocument<TMetadata>.CreateFailure(
                NfoDocumentLoadStatus.UnsupportedEncoding,
                snapshot);
        }

        XDocument document;
        try
        {
            using var stream = new MemoryStream(bytes, writable: false);
            using XmlReader reader = XmlReader.Create(stream, CreateReaderSettings());
            document = XDocument.Load(
                reader,
                LoadOptions.PreserveWhitespace | LoadOptions.SetLineInfo);
        }
        catch (XmlException)
        {
            return ParsedNfoDocument<TMetadata>.CreateFailure(
                NfoDocumentLoadStatus.MalformedXml,
                snapshot);
        }

        cancellationToken.ThrowIfCancellationRequested();
        XElement? root = document.Root;
        if (root is null)
        {
            return ParsedNfoDocument<TMetadata>.CreateFailure(
                NfoDocumentLoadStatus.MalformedXml,
                snapshot);
        }

        if (root.Name.Namespace != XNamespace.None)
        {
            return ParsedNfoDocument<TMetadata>.CreateFailure(
                NfoDocumentLoadStatus.NamespaceNotSupported,
                snapshot);
        }

        if (!string.Equals(
            root.Name.LocalName,
            expectedRootElementName,
            StringComparison.Ordinal))
        {
            return ParsedNfoDocument<TMetadata>.CreateFailure(
                NfoDocumentLoadStatus.UnexpectedRootElement,
                snapshot);
        }

        List<NfoLoadWarning> warnings = [];
        TMetadata metadata = mapMetadata(root, warnings);
        return ParsedNfoDocument<TMetadata>.CreateValid(
            bytes,
            snapshot,
            document,
            metadata,
            format!,
            ExtractNewLines(sourceText),
            warnings);
    }

    private static NfoCandidateValidationStatus ValidateShowCandidate(
        byte[] bytes,
        NfoFileSnapshot snapshot)
    {
        ParsedNfoDocument<ShowNfoMetadata> parsed = ParseDocument(
            bytes,
            snapshot,
            ShowRootElementName,
            MapShowMetadata,
            CancellationToken.None);
        NfoCandidateValidationStatus structuralStatus =
            GetCandidateValidationStatus(parsed.Status);
        if (structuralStatus != NfoCandidateValidationStatus.Valid)
        {
            return structuralStatus;
        }

        ShowNfoMetadata metadata = parsed.Metadata!;
        if (string.IsNullOrWhiteSpace(metadata.Title)
            || metadata.Year is < 1000 or > 9999
            || HasInvalidManagedValue(parsed.Warnings))
        {
            return NfoCandidateValidationStatus.InvalidMetadata;
        }

        return NfoCandidateValidationStatus.Valid;
    }

    private static NfoCandidateValidationStatus ValidateEpisodeCandidate(
        byte[] bytes,
        NfoFileSnapshot snapshot)
    {
        ParsedNfoDocument<EpisodeNfoMetadata> parsed = ParseDocument(
            bytes,
            snapshot,
            EpisodeRootElementName,
            MapEpisodeMetadata,
            CancellationToken.None);
        NfoCandidateValidationStatus structuralStatus =
            GetCandidateValidationStatus(parsed.Status);
        if (structuralStatus != NfoCandidateValidationStatus.Valid)
        {
            return structuralStatus;
        }

        EpisodeNfoMetadata metadata = parsed.Metadata!;
        if (string.IsNullOrWhiteSpace(metadata.Title)
            || metadata.SeasonNumber is null or <= 0
            || metadata.EpisodeNumber is null or <= 0
            || HasInvalidManagedValue(parsed.Warnings))
        {
            return NfoCandidateValidationStatus.InvalidMetadata;
        }

        return NfoCandidateValidationStatus.Valid;
    }

    private static NfoCandidateValidationStatus GetCandidateValidationStatus(
        NfoDocumentLoadStatus status)
    {
        return status switch
        {
            NfoDocumentLoadStatus.Valid => NfoCandidateValidationStatus.Valid,
            NfoDocumentLoadStatus.MalformedXml =>
                NfoCandidateValidationStatus.MalformedXml,
            NfoDocumentLoadStatus.UnexpectedRootElement =>
                NfoCandidateValidationStatus.UnexpectedRootElement,
            NfoDocumentLoadStatus.NamespaceNotSupported =>
                NfoCandidateValidationStatus.NamespaceNotSupported,
            NfoDocumentLoadStatus.UnsupportedEncoding =>
                NfoCandidateValidationStatus.UnsupportedEncoding,
            _ => NfoCandidateValidationStatus.InvalidMetadata,
        };
    }

    private static bool HasInvalidManagedValue(
        IEnumerable<NfoLoadWarning> warnings)
    {
        return warnings.Any(
            static warning => warning.Code == NfoLoadWarningCode.InvalidManagedValue);
    }

    private static XmlReaderSettings CreateReaderSettings()
    {
        return new XmlReaderSettings
        {
            CheckCharacters = true,
            CloseInput = true,
            DtdProcessing = DtdProcessing.Prohibit,
            IgnoreComments = false,
            IgnoreProcessingInstructions = false,
            IgnoreWhitespace = false,
            XmlResolver = null,
        };
    }

    private static NfoDocumentLoadResult<TMetadata> CreateLoadResult<TMetadata>(
        ParsedNfoDocument<TMetadata> parsed)
        where TMetadata : class
    {
        return parsed.IsValid
            ? NfoDocumentLoadResult.CreateValid(
                parsed.Metadata!,
                parsed.Format!,
                parsed.Snapshot!,
                parsed.Warnings)
            : NfoDocumentLoadResult.CreateFailure<TMetadata>(
                parsed.Status,
                parsed.Snapshot);
    }

    private static NfoDocumentChangeResult CreateNewDocumentCandidate(XElement root)
    {
        var document = new XDocument(
            new XDeclaration("1.0", "utf-8", standalone: null),
            root);
        byte[] candidateContent = SerializeDocument(
            document,
            NewDocumentFormat,
            indent: true,
            ensureTrailingNewLine: true,
            mixedNewLines: null);

        return NfoDocumentChangeResult.CreateSuccess(
            NfoDocumentChangeStatus.Created,
            candidateContent,
            InspectCandidateFormat(candidateContent),
            sourceSnapshot: NfoFileSnapshot.Missing);
    }

    private static NfoDocumentChangeResult CreateUpdateCandidate<TMetadata>(
        ParsedNfoDocument<TMetadata> parsed,
        bool hasChanges)
        where TMetadata : class
    {
        if (!hasChanges)
        {
            return NfoDocumentChangeResult.CreateSuccess(
                NfoDocumentChangeStatus.Unchanged,
                parsed.SourceBytes!,
                parsed.Format!,
                parsed.Warnings,
                parsed.Snapshot);
        }

        byte[] candidateContent = SerializeDocument(
            parsed.Document!,
            parsed.Format!,
            indent: false,
            ensureTrailingNewLine: false,
            parsed.SourceNewLines);
        return NfoDocumentChangeResult.CreateSuccess(
            NfoDocumentChangeStatus.Updated,
            candidateContent,
            InspectCandidateFormat(candidateContent),
            parsed.Warnings,
            parsed.Snapshot);
    }

    private static NfoDocumentChangeResult CreateChangeFailure(
        NfoDocumentLoadStatus status)
    {
        NfoDocumentChangeStatus changeStatus = status switch
        {
            NfoDocumentLoadStatus.Missing => NfoDocumentChangeStatus.Missing,
            NfoDocumentLoadStatus.MalformedXml => NfoDocumentChangeStatus.MalformedXml,
            NfoDocumentLoadStatus.UnexpectedRootElement =>
                NfoDocumentChangeStatus.UnexpectedRootElement,
            NfoDocumentLoadStatus.NamespaceNotSupported =>
                NfoDocumentChangeStatus.NamespaceNotSupported,
            NfoDocumentLoadStatus.UnsupportedEncoding =>
                NfoDocumentChangeStatus.UnsupportedEncoding,
            NfoDocumentLoadStatus.AccessFailed => NfoDocumentChangeStatus.AccessFailed,
            NfoDocumentLoadStatus.Canceled => NfoDocumentChangeStatus.Canceled,
            _ => throw new ArgumentOutOfRangeException(nameof(status)),
        };

        return NfoDocumentChangeResult.CreateFailure(changeStatus);
    }

    private static bool ApplyFieldEdit<T>(
        XElement root,
        string elementName,
        NfoFieldEdit<T> edit,
        Func<T, string> formatValue,
        bool allowClear,
        IReadOnlyList<string> managedElementOrder)
    {
        if (edit.Kind == NfoFieldEditKind.Unchanged)
        {
            return false;
        }

        if (edit.Kind == NfoFieldEditKind.Clear)
        {
            if (!allowClear)
            {
                throw new ArgumentException($"The {elementName} element cannot be cleared.");
            }

            return RemoveManagedElements(root, elementName);
        }

        string value = formatValue(edit.Value);
        if (allowClear && value.Length == 0)
        {
            return RemoveManagedElements(root, elementName);
        }

        return SetManagedElement(
            root,
            elementName,
            NormalizeNewLines(value, NfoNewLineStyle.Lf),
            managedElementOrder);
    }

    private static bool SetManagedElement(
        XElement root,
        string elementName,
        string value,
        IReadOnlyList<string> managedElementOrder)
    {
        XElement? firstElement = root.Elements(elementName).FirstOrDefault();
        if (firstElement is not null)
        {
            if (string.Equals(firstElement.Value, value, StringComparison.Ordinal))
            {
                return false;
            }

            firstElement.Value = value;
            return true;
        }

        InsertManagedElement(
            root,
            new XElement(elementName, value),
            managedElementOrder);
        return true;
    }

    private static bool RemoveManagedElements(XElement root, string elementName)
    {
        XElement[] elements = root.Elements(elementName).ToArray();
        foreach (XElement element in elements)
        {
            element.Remove();
        }

        return elements.Length > 0;
    }

    private static void InsertManagedElement(
        XElement root,
        XElement newElement,
        IReadOnlyList<string> managedElementOrder)
    {
        int newElementIndex = IndexOf(managedElementOrder, newElement.Name.LocalName);
        XElement? nextManagedElement = root.Elements().FirstOrDefault(
            element => element.Name.Namespace == XNamespace.None
                && IndexOf(managedElementOrder, element.Name.LocalName) > newElementIndex);

        if (nextManagedElement is null)
        {
            root.Add(newElement);
            return;
        }

        if (nextManagedElement.PreviousNode is XText whitespace
            && string.IsNullOrWhiteSpace(whitespace.Value)
            && ContainsNewLine(whitespace.Value))
        {
            nextManagedElement.AddBeforeSelf(
                newElement,
                new XText(whitespace.Value));
            return;
        }

        nextManagedElement.AddBeforeSelf(newElement);
    }

    private static int IndexOf(IReadOnlyList<string> values, string value)
    {
        for (int index = 0; index < values.Count; index++)
        {
            if (string.Equals(values[index], value, StringComparison.Ordinal))
            {
                return index;
            }
        }

        return -1;
    }

    private static byte[] SerializeDocument(
        XDocument document,
        NfoDocumentFormat format,
        bool indent,
        bool ensureTrailingNewLine,
        IReadOnlyList<string>? mixedNewLines)
    {
        Encoding encoding = CreateEncoding(format);
        var settings = new XmlWriterSettings
        {
            CheckCharacters = true,
            CloseOutput = false,
            Encoding = encoding,
            Indent = indent,
            IndentChars = "  ",
            NewLineChars = "\n",
            NewLineHandling = NewLineHandling.Entitize,
            OmitXmlDeclaration = document.Declaration is null,
        };

        using var stream = new MemoryStream();
        using (XmlWriter writer = XmlWriter.Create(stream, settings))
        {
            document.Save(writer);
        }

        byte[] bytes = stream.ToArray();
        if (format.NewLineStyle is NfoNewLineStyle.CrLf or NfoNewLineStyle.Cr
            || format.NewLineStyle == NfoNewLineStyle.Mixed
            && mixedNewLines is { Count: > 0 })
        {
            bytes = RestoreSerializedNewLines(
                bytes,
                encoding,
                format,
                mixedNewLines);
        }

        if (!ensureTrailingNewLine)
        {
            return bytes;
        }

        byte[] newLineBytes = encoding.GetBytes(
            GetPreferredNewLine(format.NewLineStyle));
        return bytes.AsSpan().EndsWith(newLineBytes)
            ? bytes
            : [.. bytes, .. newLineBytes];
    }

    private static Encoding CreateEncoding(NfoDocumentFormat format)
    {
        return format.Encoding switch
        {
            NfoTextEncoding.Utf8 => new UTF8Encoding(
                encoderShouldEmitUTF8Identifier: format.HasByteOrderMark,
                throwOnInvalidBytes: true),
            NfoTextEncoding.Utf16LittleEndian => new UnicodeEncoding(
                bigEndian: false,
                byteOrderMark: format.HasByteOrderMark,
                throwOnInvalidBytes: true),
            NfoTextEncoding.Utf16BigEndian => new UnicodeEncoding(
                bigEndian: true,
                byteOrderMark: format.HasByteOrderMark,
                throwOnInvalidBytes: true),
            _ => throw new ArgumentOutOfRangeException(nameof(format)),
        };
    }

    private static byte[] RestoreSerializedNewLines(
        byte[] bytes,
        Encoding encoding,
        NfoDocumentFormat format,
        IReadOnlyList<string>? sourceNewLines)
    {
        int preambleLength = format.HasByteOrderMark
            ? encoding.GetPreamble().Length
            : 0;
        string text = encoding.GetString(
            bytes,
            preambleLength,
            bytes.Length - preambleLength);
        var restored = new StringBuilder(text.Length);
        int sourceNewLineIndex = 0;

        for (int index = 0; index < text.Length; index++)
        {
            char character = text[index];
            if (character == '\r')
            {
                if (index + 1 < text.Length && text[index + 1] == '\n')
                {
                    index++;
                }

                restored.Append(GetSerializedNewLine(
                    format.NewLineStyle,
                    sourceNewLines,
                    sourceNewLineIndex++));
            }
            else if (character == '\n')
            {
                restored.Append(GetSerializedNewLine(
                    format.NewLineStyle,
                    sourceNewLines,
                    sourceNewLineIndex++));
            }
            else
            {
                restored.Append(character);
            }
        }

        byte[] content = encoding.GetBytes(restored.ToString());
        return format.HasByteOrderMark
            ? [.. encoding.GetPreamble(), .. content]
            : content;
    }

    private static string GetSerializedNewLine(
        NfoNewLineStyle style,
        IReadOnlyList<string>? sourceNewLines,
        int index)
    {
        if (style != NfoNewLineStyle.Mixed)
        {
            return GetPreferredNewLine(style);
        }

        if (sourceNewLines is null || sourceNewLines.Count == 0)
        {
            return "\n";
        }

        return index < sourceNewLines.Count
            ? sourceNewLines[index]
            : sourceNewLines[^1];
    }

    private static string[] ExtractNewLines(string text)
    {
        List<string> newLines = [];
        for (int index = 0; index < text.Length; index++)
        {
            if (text[index] == '\r')
            {
                if (index + 1 < text.Length && text[index + 1] == '\n')
                {
                    newLines.Add("\r\n");
                    index++;
                }
                else
                {
                    newLines.Add("\r");
                }
            }
            else if (text[index] == '\n')
            {
                newLines.Add("\n");
            }
        }

        return [.. newLines];
    }

    private static NfoDocumentFormat InspectCandidateFormat(byte[] candidateContent)
    {
        if (!NfoTextInspector.TryInspect(
            candidateContent,
            out _,
            out NfoDocumentFormat? candidateFormat))
        {
            throw new InvalidOperationException("Generated NFO content has an invalid format.");
        }

        return candidateFormat!;
    }

    private static string GetPreferredNewLine(NfoNewLineStyle style)
    {
        return style switch
        {
            NfoNewLineStyle.CrLf => "\r\n",
            NfoNewLineStyle.Cr => "\r",
            _ => "\n",
        };
    }

    private static string NormalizeNewLines(string value, NfoNewLineStyle style)
    {
        if (style is NfoNewLineStyle.None or NfoNewLineStyle.Mixed)
        {
            return value;
        }

        string newLine = GetPreferredNewLine(style);
        var normalized = new StringBuilder(value.Length);
        for (int index = 0; index < value.Length; index++)
        {
            char character = value[index];
            if (character == '\r')
            {
                if (index + 1 < value.Length && value[index + 1] == '\n')
                {
                    index++;
                }

                normalized.Append(newLine);
            }
            else if (character == '\n')
            {
                normalized.Append(newLine);
            }
            else
            {
                normalized.Append(character);
            }
        }

        return normalized.ToString();
    }

    private static bool ContainsNewLine(string value)
    {
        return value.Contains('\r', StringComparison.Ordinal)
            || value.Contains('\n', StringComparison.Ordinal);
    }

    private static void ValidateTitle(string? title, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            throw new ArgumentException("The NFO title cannot be blank.", parameterName);
        }
    }

    private static void ValidateNfoFilePath(string nfoFilePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(nfoFilePath);
        if (!string.Equals(
            Path.GetExtension(nfoFilePath),
            ".nfo",
            StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException(
                "Only an NFO file path can be read by the NFO document service.",
                nameof(nfoFilePath));
        }
    }

    private static void ValidateYear(int? year, string parameterName)
    {
        if (year is < 1000 or > 9999)
        {
            throw new ArgumentOutOfRangeException(
                parameterName,
                "The NFO year must contain four digits.");
        }
    }

    private static void ValidatePositiveNumber(
        int? value,
        string valueName,
        string parameterName)
    {
        if (value is null or <= 0)
        {
            throw new ArgumentOutOfRangeException(
                parameterName,
                $"{valueName} must be a positive integer.");
        }
    }

    private static void ValidateTitleEdit(
        NfoFieldEdit<string> edit,
        string parameterName)
    {
        if (edit.Kind == NfoFieldEditKind.Clear)
        {
            throw new ArgumentException("The NFO title cannot be cleared.", parameterName);
        }

        if (edit.Kind == NfoFieldEditKind.Set)
        {
            ValidateTitle(edit.Value, parameterName);
        }
    }

    private static bool HasValidEffectiveTitle(
        string? currentTitle,
        NfoFieldEdit<string> titleEdit)
    {
        string? effectiveTitle = titleEdit.Kind == NfoFieldEditKind.Set
            ? titleEdit.Value
            : currentTitle;
        return !string.IsNullOrWhiteSpace(effectiveTitle);
    }

    private static void ValidateYearEdit(
        NfoFieldEdit<int> edit,
        string parameterName)
    {
        if (edit.Kind == NfoFieldEditKind.Set)
        {
            ValidateYear(edit.Value, parameterName);
        }
    }

    private static void ValidateRequiredNumberEdit(
        NfoFieldEdit<int> edit,
        string valueName,
        string parameterName)
    {
        if (edit.Kind == NfoFieldEditKind.Clear)
        {
            throw new ArgumentException($"{valueName} cannot be cleared.", parameterName);
        }

        if (edit.Kind == NfoFieldEditKind.Set)
        {
            ValidatePositiveNumber(edit.Value, valueName, parameterName);
        }
    }

    private static ShowNfoMetadata MapShowMetadata(
        XElement root,
        List<NfoLoadWarning> warnings)
    {
        string? title = ReadManagedElementValue(root, "title", warnings);
        string? yearText = ReadManagedElementValue(root, "year", warnings);
        string? plot = ReadManagedElementValue(root, "plot", warnings);

        return new ShowNfoMetadata(
            title,
            ParseOptionalInteger(yearText, "year", mustBePositive: false, warnings),
            plot);
    }

    private static EpisodeNfoMetadata MapEpisodeMetadata(
        XElement root,
        List<NfoLoadWarning> warnings)
    {
        string? title = ReadManagedElementValue(root, "title", warnings);
        string? airedText = ReadManagedElementValue(root, "aired", warnings);
        string? seasonText = ReadManagedElementValue(root, "season", warnings);
        string? episodeText = ReadManagedElementValue(root, "episode", warnings);
        string? plot = ReadManagedElementValue(root, "plot", warnings);

        return new EpisodeNfoMetadata(
            title,
            ParseOptionalDate(airedText, warnings),
            ParseOptionalInteger(seasonText, "season", mustBePositive: true, warnings),
            ParseOptionalInteger(episodeText, "episode", mustBePositive: true, warnings),
            plot);
    }

    private static string? ReadManagedElementValue(
        XElement root,
        string elementName,
        List<NfoLoadWarning> warnings)
    {
        XElement[] elements = root.Elements(elementName).ToArray();
        if (elements.Length > 1)
        {
            warnings.Add(new NfoLoadWarning(
                NfoLoadWarningCode.DuplicateManagedElement,
                elementName,
                elements.Length));
        }

        return elements.FirstOrDefault()?.Value;
    }

    private static int? ParseOptionalInteger(
        string? value,
        string elementName,
        bool mustBePositive,
        List<NfoLoadWarning> warnings)
    {
        if (string.IsNullOrEmpty(value))
        {
            return null;
        }

        bool hasOnlyAsciiDigits = value.All(static character => character is >= '0' and <= '9');
        if (hasOnlyAsciiDigits
            && int.TryParse(
                value,
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out int parsedValue)
            && (!mustBePositive || parsedValue > 0))
        {
            return parsedValue;
        }

        warnings.Add(new NfoLoadWarning(
            NfoLoadWarningCode.InvalidManagedValue,
            elementName));
        return null;
    }

    private static DateOnly? ParseOptionalDate(
        string? value,
        List<NfoLoadWarning> warnings)
    {
        if (AiredDateTextParser.TryParse(value, out DateOnly? date))
        {
            return date;
        }

        warnings.Add(new NfoLoadWarning(
            NfoLoadWarningCode.InvalidManagedValue,
            "aired"));
        return null;
    }

    private static ParsedNfoDocument<TMetadata> CreateAccessFailure<TMetadata>()
        where TMetadata : class
    {
        return ParsedNfoDocument<TMetadata>.CreateFailure(
            NfoDocumentLoadStatus.AccessFailed);
    }

    private sealed class ParsedNfoDocument<TMetadata>
        where TMetadata : class
    {
        private ParsedNfoDocument(
            NfoDocumentLoadStatus status,
            byte[]? sourceBytes,
            NfoFileSnapshot? snapshot,
            XDocument? document,
            TMetadata? metadata,
            NfoDocumentFormat? format,
            IReadOnlyList<string> sourceNewLines,
            IReadOnlyList<NfoLoadWarning> warnings)
        {
            Status = status;
            SourceBytes = sourceBytes;
            Snapshot = snapshot;
            Document = document;
            Metadata = metadata;
            Format = format;
            SourceNewLines = sourceNewLines;
            Warnings = warnings;
        }

        public NfoDocumentLoadStatus Status { get; }

        public bool IsValid => Status == NfoDocumentLoadStatus.Valid;

        public byte[]? SourceBytes { get; }

        public NfoFileSnapshot? Snapshot { get; }

        public XDocument? Document { get; }

        public TMetadata? Metadata { get; }

        public NfoDocumentFormat? Format { get; }

        public IReadOnlyList<string> SourceNewLines { get; }

        public IReadOnlyList<NfoLoadWarning> Warnings { get; }

        public static ParsedNfoDocument<TMetadata> CreateValid(
            byte[] sourceBytes,
            NfoFileSnapshot snapshot,
            XDocument document,
            TMetadata metadata,
            NfoDocumentFormat format,
            IReadOnlyList<string> sourceNewLines,
            IEnumerable<NfoLoadWarning> warnings)
        {
            return new ParsedNfoDocument<TMetadata>(
                NfoDocumentLoadStatus.Valid,
                sourceBytes,
                snapshot,
                document,
                metadata,
                format,
                sourceNewLines,
                Array.AsReadOnly(warnings.ToArray()));
        }

        public static ParsedNfoDocument<TMetadata> CreateFailure(
            NfoDocumentLoadStatus status,
            NfoFileSnapshot? snapshot = null)
        {
            return new ParsedNfoDocument<TMetadata>(
                status,
                sourceBytes: null,
                snapshot,
                document: null,
                metadata: null,
                format: null,
                Array.Empty<string>(),
                Array.Empty<NfoLoadWarning>());
        }
    }
}
