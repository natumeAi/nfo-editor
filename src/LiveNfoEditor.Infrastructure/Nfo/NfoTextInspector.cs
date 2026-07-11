using System.Text;
using System.Text.RegularExpressions;
using LiveNfoEditor.Core.Nfo;

namespace LiveNfoEditor.Infrastructure.Nfo;

internal static partial class NfoTextInspector
{
    private static readonly Encoding StrictUtf8 = new UTF8Encoding(
        encoderShouldEmitUTF8Identifier: false,
        throwOnInvalidBytes: true);

    private static readonly Encoding StrictUtf16LittleEndian = new UnicodeEncoding(
        bigEndian: false,
        byteOrderMark: false,
        throwOnInvalidBytes: true);

    private static readonly Encoding StrictUtf16BigEndian = new UnicodeEncoding(
        bigEndian: true,
        byteOrderMark: false,
        throwOnInvalidBytes: true);

    public static bool TryInspect(
        byte[] bytes,
        out string text,
        out NfoDocumentFormat? format)
    {
        ArgumentNullException.ThrowIfNull(bytes);

        if (!TryGetEncoding(
            bytes,
            out NfoTextEncoding encodingKind,
            out Encoding? encoding,
            out int preambleLength))
        {
            text = string.Empty;
            format = null;
            return false;
        }

        try
        {
            text = encoding.GetString(bytes, preambleLength, bytes.Length - preambleLength);
        }
        catch (DecoderFallbackException)
        {
            text = string.Empty;
            format = null;
            return false;
        }

        if (!IsDeclaredEncodingCompatible(text, encodingKind))
        {
            text = string.Empty;
            format = null;
            return false;
        }

        format = new NfoDocumentFormat(
            encodingKind,
            HasByteOrderMark: preambleLength > 0,
            DetectNewLineStyle(text));
        return true;
    }

    private static bool TryGetEncoding(
        byte[] bytes,
        out NfoTextEncoding encodingKind,
        out Encoding encoding,
        out int preambleLength)
    {
        if (StartsWith(bytes, 0x00, 0x00, 0xFE, 0xFF)
            || StartsWith(bytes, 0xFF, 0xFE, 0x00, 0x00)
            || StartsWith(bytes, 0x00, 0x00, 0x00, 0x3C)
            || StartsWith(bytes, 0x3C, 0x00, 0x00, 0x00))
        {
            encodingKind = default;
            encoding = null!;
            preambleLength = 0;
            return false;
        }

        if (StartsWith(bytes, 0xEF, 0xBB, 0xBF))
        {
            encodingKind = NfoTextEncoding.Utf8;
            encoding = StrictUtf8;
            preambleLength = 3;
            return true;
        }

        if (StartsWith(bytes, 0xFF, 0xFE))
        {
            encodingKind = NfoTextEncoding.Utf16LittleEndian;
            encoding = StrictUtf16LittleEndian;
            preambleLength = 2;
            return true;
        }

        if (StartsWith(bytes, 0xFE, 0xFF))
        {
            encodingKind = NfoTextEncoding.Utf16BigEndian;
            encoding = StrictUtf16BigEndian;
            preambleLength = 2;
            return true;
        }

        if (StartsWith(bytes, 0x3C, 0x00, 0x3F, 0x00))
        {
            encodingKind = NfoTextEncoding.Utf16LittleEndian;
            encoding = StrictUtf16LittleEndian;
            preambleLength = 0;
            return true;
        }

        if (StartsWith(bytes, 0x00, 0x3C, 0x00, 0x3F))
        {
            encodingKind = NfoTextEncoding.Utf16BigEndian;
            encoding = StrictUtf16BigEndian;
            preambleLength = 0;
            return true;
        }

        if (bytes.Contains((byte)0))
        {
            encodingKind = default;
            encoding = null!;
            preambleLength = 0;
            return false;
        }

        encodingKind = NfoTextEncoding.Utf8;
        encoding = StrictUtf8;
        preambleLength = 0;
        return true;
    }

    private static bool StartsWith(byte[] bytes, params byte[] prefix)
    {
        return bytes.Length >= prefix.Length
            && bytes.AsSpan(0, prefix.Length).SequenceEqual(prefix);
    }

    private static bool IsDeclaredEncodingCompatible(
        string text,
        NfoTextEncoding actualEncoding)
    {
        string prefix = text[..Math.Min(text.Length, 1024)];
        Match match = XmlDeclarationEncodingRegex().Match(prefix);
        if (!match.Success)
        {
            return true;
        }

        string declaredEncoding = match.Groups["encoding"].Value
            .Replace("-", string.Empty, StringComparison.Ordinal)
            .Replace("_", string.Empty, StringComparison.Ordinal)
            .ToUpperInvariant();

        return actualEncoding switch
        {
            NfoTextEncoding.Utf8 => declaredEncoding == "UTF8",
            NfoTextEncoding.Utf16LittleEndian =>
                declaredEncoding is "UTF16" or "UTF16LE",
            NfoTextEncoding.Utf16BigEndian =>
                declaredEncoding is "UTF16" or "UTF16BE",
            _ => false,
        };
    }

    private static NfoNewLineStyle DetectNewLineStyle(string text)
    {
        bool hasCrLf = false;
        bool hasLf = false;
        bool hasCr = false;

        for (int index = 0; index < text.Length; index++)
        {
            if (text[index] == '\r')
            {
                if (index + 1 < text.Length && text[index + 1] == '\n')
                {
                    hasCrLf = true;
                    index++;
                }
                else
                {
                    hasCr = true;
                }
            }
            else if (text[index] == '\n')
            {
                hasLf = true;
            }
        }

        int styleCount = (hasCrLf ? 1 : 0) + (hasLf ? 1 : 0) + (hasCr ? 1 : 0);
        if (styleCount > 1)
        {
            return NfoNewLineStyle.Mixed;
        }

        if (hasCrLf)
        {
            return NfoNewLineStyle.CrLf;
        }

        if (hasLf)
        {
            return NfoNewLineStyle.Lf;
        }

        return hasCr ? NfoNewLineStyle.Cr : NfoNewLineStyle.None;
    }

    [GeneratedRegex(
        @"\A<\?xml\b[^?]*\bencoding\s*=\s*[""'](?<encoding>[^""']+)[""'][^?]*\?>",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex XmlDeclarationEncodingRegex();
}
