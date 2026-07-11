using System.Security;
using LiveNfoEditor.Core.Portability;

namespace LiveNfoEditor.Infrastructure.Portability;

internal static class SettingsFileExceptionClassifier
{
    public static bool IsExpected(Exception exception)
    {
        return exception is UnauthorizedAccessException or
            SecurityException or
            IOException or
            ArgumentException or
            NotSupportedException;
    }

    public static SettingsFailureCode Map(Exception exception)
    {
        return exception switch
        {
            UnauthorizedAccessException or SecurityException =>
                SettingsFailureCode.AccessDenied,
            DirectoryNotFoundException => SettingsFailureCode.DirectoryUnavailable,
            FileNotFoundException => SettingsFailureCode.FileUnavailable,
            IOException when IsSharingViolation(exception) =>
                SettingsFailureCode.FileLocked,
            IOException => SettingsFailureCode.IoFailure,
            ArgumentException or NotSupportedException =>
                SettingsFailureCode.InvalidPath,
            _ => SettingsFailureCode.UnexpectedFailure,
        };
    }

    private static bool IsSharingViolation(Exception exception)
    {
        const int SharingViolation = 32;
        const int LockViolation = 33;
        int errorCode = exception.HResult & 0xFFFF;
        return errorCode is SharingViolation or LockViolation;
    }
}
