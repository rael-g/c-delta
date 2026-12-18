struct Frame
{
    public int Tag;
    public byte[] Data = new byte[8];
}

struct Pair
{
    public Frame Left;
    public long[] Slots = new long[2];
}

static unsafe class Program
{
    static int Take(Frame* frame) => sizeof(Frame);

    static int Main()
    {
        Pair pair = default;
        Frame* left = &pair.Left;
        Pair* both = &pair;
        return Take(left) + sizeof(Pair) + (int)both->Slots[0];
    }
}
