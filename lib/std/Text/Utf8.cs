namespace Std;

internal static unsafe class Utf8
{
    private const int AsciiLimit = 0x80;
    private const int ContinuationMask = 0xC0;
    private const int ContinuationTag = 0x80;
    private const int ContinuationBits = 6;
    private const int ContinuationPayload = 0x3F;
    private const int FirstTwoByteLead = 0xC2;
    private const int FirstThreeByteLead = 0xE0;
    private const int FirstFourByteLead = 0xF0;
    private const int LeadLimit = 0xF5;
    private const int TwoBytePayload = 0x1F;
    private const int ThreeBytePayload = 0x0F;
    private const int FourBytePayload = 0x07;
    private const int TwoByteMark = 0xC0;
    private const int ThreeByteMark = 0xE0;
    private const int FourByteMark = 0xF0;
    private const int SmallestThreeByte = 0x800;
    private const int SmallestFourByte = 0x10000;
    private const int FirstSurrogate = 0xD800;
    private const int LastSurrogate = 0xDFFF;
    private const int LastScalar = 0x10FFFF;

    public static int Encode(int scalar, byte* destination)
    {
        if (scalar < AsciiLimit)
        {
            destination[0] = (byte)scalar;
            return 1;
        }

        int length = scalar < SmallestThreeByte ? 2 : scalar < SmallestFourByte ? 3 : 4;
        int mark = length == 2 ? TwoByteMark : length == 3 ? ThreeByteMark : FourByteMark;
        for (int i = length - 1; i > 0; i--)
        {
            destination[i] = (byte)(ContinuationTag | (scalar & ContinuationPayload));
            scalar >>= ContinuationBits;
        }

        destination[0] = (byte)(mark | scalar);
        return length;
    }

    public static bool IsValid(ReadOnlySpan<byte> bytes)
    {
        int at = 0;
        while (at < bytes.Length)
        {
            int lead = bytes[at];
            if (lead < AsciiLimit)
            {
                at++;
                continue;
            }

            if (lead < FirstTwoByteLead || lead >= LeadLimit)
            {
                return false;
            }

            int count = lead >= FirstFourByteLead ? 3 : lead >= FirstThreeByteLead ? 2 : 1;
            if (bytes.Length - at <= count)
            {
                return false;
            }

            int scalar = lead & (count == 3 ? FourBytePayload : count == 2 ? ThreeBytePayload : TwoBytePayload);
            for (int i = 1; i <= count; i++)
            {
                int next = bytes[at + i];
                if ((next & ContinuationMask) != ContinuationTag)
                {
                    return false;
                }

                scalar = (scalar << ContinuationBits) | (next & ContinuationPayload);
            }

            if (count == 2 && (scalar < SmallestThreeByte || scalar >= FirstSurrogate && scalar <= LastSurrogate))
            {
                return false;
            }

            if (count == 3 && (scalar < SmallestFourByte || scalar > LastScalar))
            {
                return false;
            }

            at += count + 1;
        }

        return true;
    }

    public static string Trusted(ReadOnlySpan<byte> bytes)
    {
        fixed (byte* start = bytes)
        {
            var view = new View { Pointer = start, Length = bytes.Length };
            return *(string*)&view;
        }
    }

    private struct View
    {
        public byte* Pointer;
        public int Length;
    }
}

static unsafe class Utf8Tests
{
    [Test]
    static Result EncodeWritesTheShortestForm()
    {
        int* scalars = stackalloc int[] { 0x41, 0x7F, 0x80, 0x7FF, 0x800, 0xFFFF, 0x10000, 0x10FFFF };
        int* lengths = stackalloc int[] { 1, 1, 2, 2, 3, 3, 4, 4 };
        byte* bytes = stackalloc byte[4];
        for (int i = 0; i < 8; i++)
        {
            Assert.Equal(lengths[i], Utf8.Encode(scalars[i], bytes)).Try();
            Assert.True(Utf8.IsValid(new ReadOnlySpan<byte>(bytes, lengths[i]))).Try();
        }

        return default;
    }

    [Test]
    static Result EncodeProducesTheExpectedBytes()
    {
        byte* bytes = stackalloc byte[4];
        Utf8.Encode(0xE9, bytes);
        Assert.Equal(0xC3, (int)bytes[0]).Try();
        Assert.Equal(0xA9, (int)bytes[1]).Try();
        Utf8.Encode(0x20AC, bytes);
        Assert.Equal(0xE2, (int)bytes[0]).Try();
        Assert.Equal(0x82, (int)bytes[1]).Try();
        Assert.Equal(0xAC, (int)bytes[2]).Try();
        Utf8.Encode(0x1F600, bytes);
        Assert.Equal(0xF0, (int)bytes[0]).Try();
        Assert.Equal(0x9F, (int)bytes[1]).Try();
        Assert.Equal(0x98, (int)bytes[2]).Try();
        return Assert.Equal(0x80, (int)bytes[3]);
    }

    [Test]
    static Result IsValidAcceptsWellFormedText()
    {
        Assert.True(Utf8.IsValid(default(ReadOnlySpan<byte>))).Try();
        Assert.True(Utf8.IsValid("plain"u8)).Try();
        Assert.True(Utf8.IsValid("é€\U0001F600"u8)).Try();
        byte* edge = stackalloc byte[] { 0xED, 0x9F, 0xBF, 0xEE, 0x80, 0x80, 0xF4, 0x8F, 0xBF, 0xBF };
        return Assert.True(Utf8.IsValid(new ReadOnlySpan<byte>(edge, 10)));
    }

    [Test]
    static Result IsValidRejectsBytesThatCannotLeadOrStartASequence()
    {
        int* leads = stackalloc int[] { 0x80, 0xC0, 0xC1, 0xF5, 0xFF };
        for (int i = 0; i < 5; i++)
        {
            byte* bytes = stackalloc byte[] { (byte)leads[i], 0x80, 0x80, 0x80 };
            Assert.False(Utf8.IsValid(new ReadOnlySpan<byte>(bytes, 4))).Try();
        }

        return default;
    }

    [Test]
    static Result IsValidRejectsTruncatedBadContinuationOverlongSurrogateAndTooLarge()
    {
        byte* truncated = stackalloc byte[] { 0xE2, 0x82 };
        Assert.False(Utf8.IsValid(new ReadOnlySpan<byte>(truncated, 2))).Try();
        byte* badContinuation = stackalloc byte[] { 0xC3, 0x28 };
        Assert.False(Utf8.IsValid(new ReadOnlySpan<byte>(badContinuation, 2))).Try();
        byte* overlongThree = stackalloc byte[] { 0xE0, 0x80, 0x80 };
        Assert.False(Utf8.IsValid(new ReadOnlySpan<byte>(overlongThree, 3))).Try();
        byte* surrogate = stackalloc byte[] { 0xED, 0xA0, 0x80 };
        Assert.False(Utf8.IsValid(new ReadOnlySpan<byte>(surrogate, 3))).Try();
        byte* overlongFour = stackalloc byte[] { 0xF0, 0x80, 0x80, 0x80 };
        Assert.False(Utf8.IsValid(new ReadOnlySpan<byte>(overlongFour, 4))).Try();
        byte* tooLarge = stackalloc byte[] { 0xF4, 0x90, 0x80, 0x80 };
        return Assert.False(Utf8.IsValid(new ReadOnlySpan<byte>(tooLarge, 4)));
    }

    [Test]
    static Result TrustedViewsTheSameBytes()
    {
        ReadOnlySpan<byte> bytes = "abc"u8;
        string text = Utf8.Trusted(bytes);
        ReadOnlySpan<byte> back = text;
        Assert.Equal(3, back.Length).Try();
        return Assert.True(Mem.Eql(bytes, back));
    }
}
