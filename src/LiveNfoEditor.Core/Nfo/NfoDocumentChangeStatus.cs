namespace LiveNfoEditor.Core.Nfo;

public enum NfoDocumentChangeStatus
{
    Created,
    Updated,
    Unchanged,
    Missing,
    MalformedXml,
    UnexpectedRootElement,
    NamespaceNotSupported,
    UnsupportedEncoding,
    InvalidMetadata,
    AccessFailed,
    Canceled,
}
