using System.Security;

namespace LiveNfoEditor.Infrastructure.Nfo;

internal static class NfoFileExceptionClassifier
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
