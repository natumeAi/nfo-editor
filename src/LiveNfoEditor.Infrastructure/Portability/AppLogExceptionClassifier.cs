using System.ComponentModel;
using System.Security;
using LiveNfoEditor.Core.Portability;

namespace LiveNfoEditor.Infrastructure.Portability;

internal static class AppLogExceptionClassifier
{
    private const int SharingViolation = 32;
    private const int LockViolation = 33;

    public static bool IsExpected(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);

        return exception is UnauthorizedAccessException or
            SecurityException or
            DirectoryNotFoundException or
            FileNotFoundException or
            IOException or
            ArgumentException or
            NotSupportedException or
            Win32Exception or
            InvalidOperationException;
    }

    public static AppLogFailureCode Map(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);

        return exception switch
        {
            UnauthorizedAccessException or SecurityException =>
                AppLogFailureCode.AccessDenied,
            DirectoryNotFoundException => AppLogFailureCode.DirectoryUnavailable,
            FileNotFoundException => AppLogFailureCode.FileUnavailable,
            PathTooLongException => AppLogFailureCode.InvalidPath,
            IOException ioException when IsLockFailure(ioException) =>
                AppLogFailureCode.FileLocked,
            IOException => AppLogFailureCode.IoFailure,
            ArgumentException or NotSupportedException =>
                AppLogFailureCode.InvalidPath,
            Win32Exception => AppLogFailureCode.UnexpectedFailure,
            InvalidOperationException => AppLogFailureCode.UnexpectedFailure,
            _ => AppLogFailureCode.UnexpectedFailure,
        };
    }

    public static AppLogFailureCode MapLaunch(Exception exception)
    {
        AppLogFailureCode failureCode = Map(exception);
        return failureCode is
            AppLogFailureCode.AccessDenied or
            AppLogFailureCode.InvalidPath
            ? failureCode
            : AppLogFailureCode.LaunchFailed;
    }

    private static bool IsLockFailure(IOException exception)
    {
        int errorCode = exception.HResult & 0xFFFF;
        return errorCode is SharingViolation or LockViolation;
    }
}
