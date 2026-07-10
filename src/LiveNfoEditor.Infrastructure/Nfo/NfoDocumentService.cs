using System.Globalization;
using System.Security;
using System.Xml;
using System.Xml.Linq;
using LiveNfoEditor.Core.Nfo;
using LiveNfoEditor.Core.Validation;

namespace LiveNfoEditor.Infrastructure.Nfo;

public sealed class NfoDocumentService : INfoDocumentService
{
    private const string ShowRootElementName = "tvshow";
    private const string EpisodeRootElementName = "episodedetails";

    private readonly INfoFileSystem fileSystem;

    public NfoDocumentService(INfoFileSystem fileSystem)
    {
        ArgumentNullException.ThrowIfNull(fileSystem);
        this.fileSystem = fileSystem;
    }

    public Task<NfoDocumentLoadResult<ShowNfoMetadata>> LoadShowAsync(
        string nfoFilePath,
        CancellationToken cancellationToken)
    {
        return LoadAsync(
            nfoFilePath,
            ShowRootElementName,
            MapShowMetadata,
            cancellationToken);
    }

    public Task<NfoDocumentLoadResult<EpisodeNfoMetadata>> LoadEpisodeAsync(
        string nfoFilePath,
        CancellationToken cancellationToken)
    {
        return LoadAsync(
            nfoFilePath,
            EpisodeRootElementName,
            MapEpisodeMetadata,
            cancellationToken);
    }

    private async Task<NfoDocumentLoadResult<TMetadata>> LoadAsync<TMetadata>(
        string nfoFilePath,
        string expectedRootElementName,
        Func<XElement, List<NfoLoadWarning>, TMetadata> mapMetadata,
        CancellationToken cancellationToken)
        where TMetadata : class
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(nfoFilePath);

        if (cancellationToken.IsCancellationRequested)
        {
            return NfoDocumentLoadResult.CreateFailure<TMetadata>(
                NfoDocumentLoadStatus.Canceled);
        }

        try
        {
            byte[]? bytes = await fileSystem.ReadAllBytesAsync(
                nfoFilePath,
                cancellationToken).ConfigureAwait(false);
            if (bytes is null)
            {
                return NfoDocumentLoadResult.CreateFailure<TMetadata>(
                    NfoDocumentLoadStatus.Missing);
            }

            return await Task.Run(
                () => ParseDocument(
                    bytes,
                    expectedRootElementName,
                    mapMetadata,
                    cancellationToken),
                CancellationToken.None).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return NfoDocumentLoadResult.CreateFailure<TMetadata>(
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

    private static NfoDocumentLoadResult<TMetadata> ParseDocument<TMetadata>(
        byte[] bytes,
        string expectedRootElementName,
        Func<XElement, List<NfoLoadWarning>, TMetadata> mapMetadata,
        CancellationToken cancellationToken)
        where TMetadata : class
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!NfoTextInspector.TryInspect(bytes, out _, out NfoDocumentFormat? format))
        {
            return NfoDocumentLoadResult.CreateFailure<TMetadata>(
                NfoDocumentLoadStatus.UnsupportedEncoding);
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
            return NfoDocumentLoadResult.CreateFailure<TMetadata>(
                NfoDocumentLoadStatus.MalformedXml);
        }

        cancellationToken.ThrowIfCancellationRequested();
        XElement? root = document.Root;
        if (root is null)
        {
            return NfoDocumentLoadResult.CreateFailure<TMetadata>(
                NfoDocumentLoadStatus.MalformedXml);
        }

        if (root.Name.Namespace != XNamespace.None)
        {
            return NfoDocumentLoadResult.CreateFailure<TMetadata>(
                NfoDocumentLoadStatus.NamespaceNotSupported);
        }

        if (!string.Equals(
            root.Name.LocalName,
            expectedRootElementName,
            StringComparison.Ordinal))
        {
            return NfoDocumentLoadResult.CreateFailure<TMetadata>(
                NfoDocumentLoadStatus.UnexpectedRootElement);
        }

        List<NfoLoadWarning> warnings = [];
        TMetadata metadata = mapMetadata(root, warnings);
        return NfoDocumentLoadResult.CreateValid(
            metadata,
            format!,
            warnings);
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

        return new EpisodeNfoMetadata(
            title,
            ParseOptionalDate(airedText, warnings),
            ParseOptionalInteger(seasonText, "season", mustBePositive: true, warnings),
            ParseOptionalInteger(episodeText, "episode", mustBePositive: true, warnings));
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

    private static NfoDocumentLoadResult<TMetadata> CreateAccessFailure<TMetadata>()
        where TMetadata : class
    {
        return NfoDocumentLoadResult.CreateFailure<TMetadata>(
            NfoDocumentLoadStatus.AccessFailed);
    }
}
