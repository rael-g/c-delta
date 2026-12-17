using System.Collections.Generic;

static unsafe class Program
{
    enum Color { Red, Green }

    struct Pair
    {
        public int Left;
        public string Name;
    }

    struct Empty
    {
    }

    struct Three
    {
        public int[] Items = new int[3];
    }

    static int Hash<T>(T value) => EqualityComparer<T>.Default.GetHashCode(value);

    static bool Compare<T, C>(C comparer, T a, T b) where C : IEqualityComparer<T> =>
        comparer.Equals(a, b) && comparer.GetHashCode(a) == comparer.GetHashCode(b);

    static int Sample() => Hash(new Pair { Left = 7, Name = "x" });

    static int Main()
    {
        Three three = default;
        three.Items[0] = 1;
        three.Items[1] = 2;
        three.Items[2] = 3;
        if (Hash(5) != 52855362) return 1;
        if (Hash(-1) != -421965796) return 2;
        if (Hash(true) != -2137753648) return 3;
        if (Hash("abc") != -497093294) return 4;
        if (Hash(0.0) != 0) return 5;
        if (Hash(-0.0) != 0) return 6;
        if (Hash(1.5f) != 574876629) return 7;
        if (Hash(Color.Green) != -2137753648) return 8;
        if (Hash(new Pair { Left = 7, Name = "x" }) != 2094675552) return 9;
        if (Hash(new Empty()) != 1339080641) return 10;
        if (Hash((int?)null) != 1430861382) return 11;
        if (Hash((int?)3) != 275690301) return 12;
        if (Hash(three) != -126846667) return 13;
        if (Comptime(() => Sample()) != Sample()) return 90;
        if (!Compare(EqualityComparer<int>.Default, 4, 4)) return 91;
        Func<int> first = () => 1;
        if (!EqualityComparer<Func<int>>.Default.Equals(first, first)) return 92;
        if (Hash(first) != Hash(first)) return 93;
        return 0;
    }
}
