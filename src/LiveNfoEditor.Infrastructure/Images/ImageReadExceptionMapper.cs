using System.Runtime.InteropServices;
using System.Security;
using LiveNfoEditor.Core.Images;

namespace LiveNfoEditor.Infrastructure.Images;

internal static class ImageReadExceptionMapper
{
    private const int SharingViolation = 32;
    private const int LockViolation = 33;

    public static bool IsExpected(Exception exception)
    {
        return exception is FileNotFoundException or
            DirectoryNotFoundException or
            UnauthorizedAccessException or
            SecurityException or
            IOException or
            FileFormatException or
            NotSupportedException or
            ArgumentException or
            InvalidOperationException or
            COMException;
    }

    public static bool IsPathFailure(Exception exception)
    {
        return exception is ArgumentException or
            NotSupportedException or
            IOException or
            SecurityException;
    }

    public static ImageInspectionStatus Map(Exception exception)
    {
        return exception switch
        {
            FileNotFoundException or DirectoryNotFoundException =>
                ImageInspectionStatus.FileNotFound,
            UnauthorizedAccessException or SecurityException =>
                ImageInspectionStatus.AccessDenied,
            IOException ioException when IsLockFailure(ioException) =>
                ImageInspectionStatus.FileLocked,
            IOException => ImageInspectionStatus.AccessFailed,
            _ => ImageInspectionStatus.InvalidContent,
        };
    }

    private static bool IsLockFailure(IOException exception)
    {
        int errorCode = exception.HResult & 0xFFFF;
        return errorCode is SharingViolation or LockViolation;
    }
}
