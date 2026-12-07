using Std;

static class Holder
{
    public struct Inside
    {
        public int Value;
    }
}

static class Program
{
    static bool InHolder() => TypeInfo.Of<Holder.Inside>().DeclaringType is { } holder && Mem.Eql(holder.Name, "Holder"u8) && holder.Fields.Length == 0;

    static int Main()
    {
        if (!Comptime(() => InHolder()))
            return 1;
        var inside = new Holder.Inside { Value = 0 };
        return inside.Value;
    }
}
