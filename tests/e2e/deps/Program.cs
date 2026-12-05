namespace Sample;

[Import("tally.h")]
static partial class Tally
{
}

[Import("zlib.h")]
static partial class Zlib
{
}

static unsafe class Program
{
    private const int Size = 4096;
    private const int Capacity = 4160;
    private const int Period = 7;

    static int Main()
    {
        byte* original = stackalloc byte[Size];
        byte* packed = stackalloc byte[Capacity];
        byte* restored = stackalloc byte[Size];
        for (int i = 0; i < Size; i++)
        {
            original[i] = (byte)(i % Period);
        }

        CULong packedLength = new CULong((nuint)Capacity);
        if (Zlib.compress(packed, &packedLength, original, new CULong((nuint)Size)) != Zlib.Z_OK)
        {
            return 1;
        }

        CULong restoredLength = new CULong((nuint)Size);
        if (Zlib.uncompress(restored, &restoredLength, packed, packedLength) != Zlib.Z_OK)
        {
            return 2;
        }

        Tally.tally before = default;
        Tally.tally after = default;
        Tally.tally_add(&before, original, (nuint)Size);
        Tally.tally_add(&after, restored, restoredLength.Value);
        return before.total.Value == after.total.Value && after.count == (nuint)Size ? 42 : 3;
    }
}
