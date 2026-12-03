using CDelta;

struct Pair
{
    public int Left;
    public int Right;
}

static class Program
{
    static int Offsets(int count)
    {
        int total = 0;
        for (int i = 0; i < count; i++)
            total += TypeInfo.Of<Pair>().Fields[i].Offset;
        return total;
    }

    static int Main() => Offsets(2);
}
