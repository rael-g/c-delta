namespace Std;

internal static class Whitespace
{
    private const int FirstControl = 0x09;
    private const int LastControl = 0x0D;
    private const int Space = 0x20;
    private const int NextLine = 0x85;
    private const int NoBreakSpace = 0xA0;
    private const int OghamSpaceMark = 0x1680;
    private const int EnQuad = 0x2000;
    private const int HairSpace = 0x200A;
    private const int LineSeparator = 0x2028;
    private const int ParagraphSeparator = 0x2029;
    private const int NarrowNoBreakSpace = 0x202F;
    private const int MathematicalSpace = 0x205F;
    private const int IdeographicSpace = 0x3000;
    private const int ContinuationMask = 0xC0;
    private const int ContinuationTag = 0x80;
    private const int ContinuationBits = 6;
    private const int ContinuationPayload = 0x3F;
    private const int AsciiLimit = 0x80;
    private const int ThreeByteLead = 0xE0;
    private const int TwoBytePayload = 0x1F;
    private const int ThreeBytePayload = 0x0F;
    private const int LongestWhitespace = 3;

    public static int LeadingLength(ReadOnlySpan<byte> text)
    {
        int at = 0;
        while (at < text.Length)
        {
            int width = 1;
            while (at + width < text.Length && IsContinuation(text[at + width]))
            {
                width++;
            }

            if (!IsWhitespace(text.Slice(at, width)))
            {
                break;
            }

            at += width;
        }

        return at;
    }

    public static int LengthWithoutTrailing(ReadOnlySpan<byte> text)
    {
        int end = text.Length;
        while (end > 0)
        {
            int start = end - 1;
            while (start > 0 && IsContinuation(text[start]))
            {
                start--;
            }

            if (!IsWhitespace(text.Slice(start, end - start)))
            {
                break;
            }

            end = start;
        }

        return end;
    }

    private static bool IsContinuation(byte value) => (value & ContinuationMask) == ContinuationTag;

    private static bool IsWhitespace(ReadOnlySpan<byte> rune)
    {
        if (rune.Length > LongestWhitespace)
        {
            return false;
        }

        int scalar = rune[0];
        if (scalar >= AsciiLimit)
        {
            scalar &= scalar >= ThreeByteLead ? ThreeBytePayload : TwoBytePayload;
            for (int i = 1; i < rune.Length; i++)
            {
                scalar = (scalar << ContinuationBits) | (rune[i] & ContinuationPayload);
            }
        }

        return (scalar >= FirstControl && scalar <= LastControl) || scalar == Space || scalar == NextLine
            || scalar == NoBreakSpace || scalar == OghamSpaceMark || (scalar >= EnQuad && scalar <= HairSpace)
            || scalar == LineSeparator || scalar == ParagraphSeparator || scalar == NarrowNoBreakSpace
            || scalar == MathematicalSpace || scalar == IdeographicSpace;
    }
}

static class WhitespaceTests
{
    [Test]
    static Result LeadingLengthCountsBytesOfLeadingWhiteSpace()
    {
        Assert.Equal(0, Whitespace.LeadingLength("abc"u8)).Try();
        Assert.Equal(3, Whitespace.LeadingLength(" \t\nabc"u8)).Try();
        Assert.Equal(2, Whitespace.LeadingLength("\u00a0a"u8)).Try();
        Assert.Equal(3, Whitespace.LeadingLength("\u2003a"u8)).Try();
        Assert.Equal(3, Whitespace.LeadingLength("\u3000A"u8)).Try();
        Assert.Equal(2, Whitespace.LeadingLength("\u0085x"u8)).Try();
        Assert.Equal(0, Whitespace.LeadingLength("\u200bx"u8)).Try();
        Assert.Equal(0, Whitespace.LeadingLength("\u00e9"u8)).Try();
        Assert.Equal(3, Whitespace.LeadingLength("   "u8)).Try();
        return Assert.Equal(0, Whitespace.LeadingLength(default(ReadOnlySpan<byte>)));
    }

    [Test]
    static Result LengthWithoutTrailingGivesTheEndOfTheContent()
    {
        Assert.Equal(3, Whitespace.LengthWithoutTrailing("abc"u8)).Try();
        Assert.Equal(3, Whitespace.LengthWithoutTrailing("abc \t\n"u8)).Try();
        Assert.Equal(1, Whitespace.LengthWithoutTrailing("a\u00a0"u8)).Try();
        Assert.Equal(1, Whitespace.LengthWithoutTrailing("a\u2028\u2029"u8)).Try();
        Assert.Equal(1, Whitespace.LengthWithoutTrailing("a\u202f\u205f\u1680"u8)).Try();
        Assert.Equal(5, Whitespace.LengthWithoutTrailing("a\u2007b\u2008"u8)).Try();
        Assert.Equal(0, Whitespace.LengthWithoutTrailing("  "u8)).Try();
        Assert.Equal(2, Whitespace.LengthWithoutTrailing("\u00e9"u8)).Try();
        return Assert.Equal(0, Whitespace.LengthWithoutTrailing(default(ReadOnlySpan<byte>)));
    }
}
