using System.Security;

namespace LiveNfoEditor.Infrastructure.Images;

internal static class ImageFileExceptionClassifier
{
    public static bool IsExpected(Exception exception)
    {
        return exception is UnauthorizedAccessException or
            SecurityException or
            IOException or
            ArgumentException or
            NotSupportedException;
    }
}
