using System.Security.Cryptography;
using LiveNfoEditor.Core.Nfo;

namespace LiveNfoEditor.Infrastructure.Nfo;

internal static class NfoSnapshotFactory
{
    public static NfoFileSnapshot Create(NfoFileContent fileContent)
    {
        ArgumentNullException.ThrowIfNull(fileContent);
        return Create(fileContent.Content.Span, fileContent.LastWriteTimeUtc);
    }

    public static NfoFileSnapshot Create(
        ReadOnlySpan<byte> content,
        DateTimeOffset lastWriteTimeUtc)
    {
        byte[] hash = SHA256.HashData(content);
        return NfoFileSnapshot.CreateExisting(
            content.Length,
            lastWriteTimeUtc,
            Convert.ToHexString(hash));
    }
}
