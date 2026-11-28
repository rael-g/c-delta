[Align(16)]
struct Wide
{
    public int Value;
}

struct Mixed
{
    public byte Tag;
    [Align(8)] public byte Late;
    public int Tail;
}

static unsafe class P
{
    [Align(32)] public static readonly int[] Table = [1, 2, 3, 4];

    public static int Main()
    {
        Mixed mixed = default;
        int late = (int)((byte*)&mixed.Late - (byte*)&mixed);
        int aligned = 0;
        fixed (int* table = Table)
        {
            aligned = ((nuint)table % 32) == 0 ? 2 : 0;
        }

        return sizeof(Wide) + sizeof(Mixed) + late + aligned;
    }
}
