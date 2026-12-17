struct Primes
{
    public int[] Values = [2, 3, 5, 7];
    public byte[] Flags = new byte[3];
    public ushort[] Pair = new ushort[] { 4, 5 };
}

struct Inner
{
    public int[] Slots = [1, 2];
}

struct Outer
{
    public Inner Left;
    public Inner[] Many = new Inner[2];
    public int Tag;
}

static class Program
{
    static int Main()
    {
        Primes primes = new();
        Outer outer = new();
        outer.Left = new Inner();
        outer.Many[1] = new Inner();
        outer.Many[1].Slots[0] = 8;
        int total = primes.Values[3] + primes.Flags[2] + primes.Pair[1] + primes.Values.Length;
        total += outer.Left.Slots[1] + outer.Many[1].Slots[0] + outer.Many[0].Slots[1] + outer.Many.Length;
        return total == 7 + 0 + 5 + 4 + 2 + 8 + 0 + 2 ? 42 : 1;
    }
}
