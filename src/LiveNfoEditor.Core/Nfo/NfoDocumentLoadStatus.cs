namespace LiveNfoEditor.Core.Nfo;

public enum NfoDocumentLoadStatus
{
    Valid,
    Missing,
    MalformedXml,
    UnexpectedRootElement,
    NamespaceNotSupported,
    UnsupportedEncoding,
    AccessFailed,
    Canceled,
}
