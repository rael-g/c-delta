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
