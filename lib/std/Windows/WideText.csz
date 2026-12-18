#if OS_WINDOWS
namespace Std;

internal static unsafe class WideText
{
    public const int Capacity = 32767;
    public const int BytesPerUnit = 3;

    private const int AsciiLimit = 0x80;
    private const int TwoByteLimit = 0x800;
    private const int ThreeByteLead = 0xE0;
    private const int FourByteLead = 0xF0;
    private const int ContinuationTag = 0x80;
    private const int ContinuationBits = 6;
    private const int ContinuationPayload = 0x3F;
    private const int TwoByteMark = 0xC0;
    private const int TwoBytePayload = 0x1F;
    private const int ThreeBytePayload = 0x0F;
    private const int FourBytePayload = 0x07;
    private const int FirstPlaneEnd = 0x10000;
    private const int HighSurrogate = 0xD800;
    private const int LowSurrogate = 0xDC00;
    private const int SurrogateEnd = 0xE000;
    private const int SurrogateBits = 10;
    private const int SurrogatePayload = 0x3FF;

    public static Result<int, IoError> Terminate(string text, ushort* buffer)
    {
        ReadOnlySpan<byte> bytes = text;
        if (bytes.IndexOf((byte)0) >= 0)
        {
            return IoError.InvalidName;
        }

        int length = 0;
        int at = 0;
        while (at < bytes.Length)
        {
            int lead = bytes[at];
            int width = lead < AsciiLimit ? 1 : lead >= FourByteLead ? 4 : lead >= ThreeByteLead ? 3 : 2;
            int scalar = width == 1 ? lead : lead & (width == 2 ? TwoBytePayload : width == 3 ? ThreeBytePayload : FourBytePayload);
            for (int i = 1; i < width; i++)
            {
                scalar = (scalar << ContinuationBits) | (bytes[at + i] & ContinuationPayload);
            }

            at += width;
            int units = scalar < FirstPlaneEnd ? 1 : 2;
            if (length + units >= Capacity)
            {
                return IoError.NameTooLong;
            }

            if (units == 1)
            {
                buffer[length] = (ushort)scalar;
            }
            else
            {
                int offset = scalar - FirstPlaneEnd;
                buffer[length] = (ushort)(HighSurrogate + (offset >> SurrogateBits));
                buffer[length + 1] = (ushort)(LowSurrogate + (offset & SurrogatePayload));
            }

            length += units;
        }

        buffer[length] = 0;
        return length;
    }

    public static int Decode(ushort* units, int count, byte* bytes)
    {
        int length = 0;
        int at = 0;
        while (at < count)
        {
            int scalar = units[at];
            at++;
            if (scalar >= HighSurrogate && scalar < LowSurrogate && at < count && units[at] >= LowSurrogate && units[at] < SurrogateEnd)
            {
                scalar = FirstPlaneEnd + ((scalar - HighSurrogate) << SurrogateBits) + (units[at] - LowSurrogate);
                at++;
            }

            if (scalar < AsciiLimit)
            {
                bytes[length++] = (byte)scalar;
                continue;
            }

            int following = scalar < TwoByteLimit ? 1 : scalar < FirstPlaneEnd ? 2 : 3;
            int mark = following == 1 ? TwoByteMark : following == 2 ? ThreeByteLead : FourByteLead;
            bytes[length++] = (byte)(mark | (scalar >> (following * ContinuationBits)));
            for (int i = following - 1; i >= 0; i--)
            {
                bytes[length++] = (byte)(ContinuationTag | ((scalar >> (i * ContinuationBits)) & ContinuationPayload));
            }
        }

        return length;
    }

    public static Result<string, AllocError> Copy(IAllocator allocator, ushort* units, int count)
    {
        byte* bytes = stackalloc byte[count * BytesPerUnit + 1];
        int length = Decode(units, count, bytes);
        if (!Mem.TryDupe<byte>(allocator, new Span<byte>(bytes, length)).TryGet(out Span<byte> copy, out AllocError error))
        {
            return error;
        }

        return Utf8.Trusted(copy);
    }
}
#endif
