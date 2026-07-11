namespace LiveNfoEditor.Core.Images;

public sealed record ImageReadRequest(
    string ConcertRootPath,
    string SourceFilePath,
    ImageAssetPurpose Purpose,
    ImageSourceKind SourceKind);
