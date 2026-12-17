using System.Collections.Generic;

static unsafe class Program
{
    struct Pair
    {
        public int Left;
        public string? Name;
    }

    struct Modular : IEquatable<Modular>
    {
        public int Value;

        public readonly bool Equals(Modular other) => Value % 10 == other.Value % 10;
    }

    struct Holder<T>
    {
        public T Item;
        public long Extra;
    }

    struct Three
    {
        public int[] Items = new int[3];
    }

    static bool Same<T>(T a, T b) => EqualityComparer<T>.Default.Equals(a, b);

    static bool Computed()
    {
        var first = new Pair { Left = 2, Name = "y" };
        var second = new Pair { Left = 2, Name = "y" };
        return Same(first, second);
    }

    static int Main()
    {
        int total = 0;
        total += Same(4, 4) ? 1 : 100;
        total += Same(4, 5) ? 100 : 1;
        total += Same("ab", "ab") ? 1 : 100;
        total += Same(new Pair { Left = 1, Name = "x" }, new Pair { Left = 1, Name = "x" }) ? 1 : 100;
        total += Same(new Pair { Left = 1, Name = "x" }, new Pair { Left = 1 }) ? 100 : 1;
        total += Same(new Pair { Left = 1 }, new Pair { Left = 1 }) ? 1 : 100;
        total += Same(new Modular { Value = 13 }, new Modular { Value = 3 }) ? 1 : 100;
        total += Same(new Holder<Modular> { Item = new Modular { Value = 12 } }, new Holder<Modular> { Item = new Modular { Value = 2 } }) ? 1 : 100;
        int? some = 3;
        int? none = null;
        total += Same(some, none) ? 100 : 1;
        total += Same(none, none) ? 1 : 100;
        Three first = default;
        Three second = default;
        first.Items[2] = 7;
        total += Same(first, second) ? 100 : 1;
        second.Items[2] = 7;
        total += Same(first, second) ? 1 : 100;
        int* storage = stackalloc int[2];
        var span = new Span<int>(storage, 2);
        var other = new ReadOnlySpan<int>(storage, 1);
        total += Same(new Wrapped { Items = span }, new Wrapped { Items = span }) ? 1 : 100;
        total += Same(new Wrapped { Items = span }, new Wrapped { Items = span.Slice(0, 1) }) ? 100 : 1;
        bool computed = Comptime(() => Computed());
        total += computed ? 1 : 100;
        return total + other.Length - 1;
    }

    struct Wrapped
    {
        public Span<int> Items;
    }
}
