using System;

struct Counter
{
    public int Value;
}

static class Extensions
{
    extension(ref Counter counter)
    {
        public void Add(int amount) => counter.Value += amount;
    }

    extension(in Counter counter)
    {
        public int Doubled() => counter.Value * 2;
    }

    extension<T>(ReadOnlySpan<T> items)
    {
        public int Size() => items.Length;

        public int SizeTimes<TScale>(TScale unused) => items.Size() * 2;
    }

    extension(string value)
    {
        public int Bytes2() => value.Bytes.Length * 2;
    }

    extension(string)
    {
        public static int Twice(int x) => x * 2;
    }

    extension(int value)
    {
        public int Plus(int other) => value + other;
    }
}

static class Program
{
    static int Main()
    {
        var counter = new Counter();
        counter.Add(3);
        counter.Add(4);
        ReadOnlySpan<byte> text = "abc"u8;
        return counter.Doubled() + "ab".Bytes2() + string.Twice(3) + 1.Plus(2) + text.Size() + text.SizeTimes(1) + Extensions.Plus(1, 1);
    }
}
