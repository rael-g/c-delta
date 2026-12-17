static class Registry
{
    public static readonly int[] Slots = new int[4];
    public static readonly nint[] Owners = new nint[2];
}

static class Program
{
    static int Main()
    {
        Registry.Slots[2] = 40;
        Registry.Owners[1] = 2;
        Span<int> slots = Registry.Slots;
        return slots[2] + (int)Registry.Owners[1] + Registry.Slots.Length - 4 + Registry.Slots[0];
    }
}
