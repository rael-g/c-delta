using CDelta;

struct Triple
{
    public int First;
    public int Second;
    public int Third;
}

static class Program
{
    [ComptimeQuota(2)]
    static int Offsets()
    {
        int total = 0;
        foreach (var field in TypeInfo.Of<Triple>().Fields)
            total += field.Offset;
        return total;
    }

    static int Main() => Offsets();
}
