namespace LiveNfoEditor.Core.Images;

public enum ImageInspectionStatus
{
    Success,
    Canceled,
    FileNotFound,
    AccessDenied,
    FileLocked,
    AccessFailed,
    PathNotAllowed,
    InvalidPurpose,
    InvalidSourceKind,
    EmptyFile,
    EncodedFileTooLarge,
    UnsupportedFormat,
    InvalidContent,
    SourceDimensionsExceeded,
    PixelCountExceeded,
    InvalidPreviewDimensions,
    PreviewDimensionsExceeded,
}
