using System.Globalization;
using System.Text;

namespace Kkdev92.StackChan.Gateway.Protocol.Atoms3R.Sse;

/// <summary>Replaces the <c>\uXXXX</c> escapes in an event with the characters they stand for.</summary>
/// <remarks>
/// The firmware reads only the two-character escapes such as <c>\n</c>. It drops an event whose text
/// contains <c>\uXXXX</c>, together with the audio in that event. The relaxed JSON encoder still writes
/// this form for emoji and every other supplementary character, for private-use characters, and for
/// every space other than U+0020, including the full-width space of Japanese text.
/// </remarks>
internal static class JsonUnicodeEscapes
{
    /// <summary>The length of <c>\uXXXX</c>.</summary>
    private const int EscapeLength = 6;

    /// <summary>Decodes the escapes in place.</summary>
    /// <param name="json">Well-formed JSON. The result is written from its beginning.</param>
    /// <returns>The length of the result, which never exceeds the length of the input.</returns>
    public static int Decode(Span<byte> json)
    {
        var read = 0;
        var written = 0;

        while (true)
        {
            // Base64 has no backslash, so audio is passed over in one step.
            var next = json[read..].IndexOf((byte)'\\');
            var plain = next < 0 ? json.Length - read : next;

            json.Slice(read, plain).CopyTo(json[written..]);
            read += plain;
            written += plain;

            if (next < 0)
            {
                return written;
            }

            if (json[read + 1] == (byte)'u')
            {
                written += Write(Read(json, ref read), json[written..]);
                continue;
            }

            // Copy both bytes, so that the second half of \\ is not taken for the start of an escape.
            json.Slice(read, 2).CopyTo(json[written..]);
            read += 2;
            written += 2;
        }
    }

    private static Rune Read(ReadOnlySpan<byte> json, ref int position)
    {
        var first = CodeUnit(json[position..]);
        position += EscapeLength;

        // A supplementary character is written as two escapes, one for each surrogate.
        if (char.IsHighSurrogate(first) &&
            json[position..].StartsWith("\\u"u8) &&
            Rune.TryCreate(first, CodeUnit(json[position..]), out var pair))
        {
            position += EscapeLength;
            return pair;
        }

        return Rune.TryCreate(first, out var character) ? character : Rune.ReplacementChar;
    }

    private static char CodeUnit(ReadOnlySpan<byte> escape) => (char)ushort.Parse(
        escape.Slice(2, EscapeLength - 2),
        NumberStyles.AllowHexSpecifier,
        CultureInfo.InvariantCulture);

    private static int Write(Rune character, Span<byte> destination)
    {
        switch (character.Value)
        {
            case '"' or '\\':
                // As a plain byte, either of these would change where the JSON string ends.
                destination[0] = (byte)'\\';
                destination[1] = (byte)character.Value;
                return 2;

            case < 0x20:
                // JSON has no other form for these control characters. They mean nothing in a caption
                // or in speech, so a space takes their place.
                destination[0] = (byte)' ';
                return 1;

            default:
                return character.EncodeToUtf8(destination);
        }
    }
}
