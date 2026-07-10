namespace LiveNfoEditor.Core.Nfo;

public sealed record NfoDocumentFormat(
    NfoTextEncoding Encoding,
    bool HasByteOrderMark,
    NfoNewLineStyle NewLineStyle);
