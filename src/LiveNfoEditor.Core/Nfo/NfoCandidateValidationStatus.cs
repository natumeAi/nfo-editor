namespace LiveNfoEditor.Core.Nfo;

public enum NfoCandidateValidationStatus
{
    Valid,
    Empty,
    MalformedXml,
    UnexpectedRootElement,
    NamespaceNotSupported,
    UnsupportedEncoding,
    InvalidMetadata,
}
