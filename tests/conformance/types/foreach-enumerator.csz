static unsafe class Program
{
    struct Countdown
    {
        public int From;

        public readonly Enumerator GetEnumerator() => new Enumerator { Value = From + 1 };

        public struct Enumerator
        {
            public int Value;

            public readonly int Current => Value;

            public bool MoveNext()
            {
                Value--;
                return Value > 0;
            }
        }
    }

    struct Tracked
    {
        public int* Disposed;

        public Enumerator GetEnumerator() => new Enumerator { Disposed = Disposed, Left = 3 };

        public struct Enumerator : IDisposable
        {
            public int* Disposed;
            public int Left;

            public int Current
            {
                get { return Left; }
            }

            public bool MoveNext() => --Left >= 0;

            public void Dispose() => *Disposed += 100;
        }
    }

    struct Cells
    {
        public int* Items;

        public Enumerator GetEnumerator() => new Enumerator { Items = Items, Index = -1 };

        public struct Enumerator
        {
            public int* Items;
            public int Index;

            public ref int Current => ref Items[Index];

            public bool MoveNext() => ++Index < 2;
        }
    }

    static int Sum<T>(T source) where T : unmanaged, IEnumeratorLike
    {
        int total = 0;
        while (source.MoveNext()) total += source.Current;
        return total;
    }

    interface IEnumeratorLike
    {
        int Current { get; }
        bool MoveNext();
    }

    struct Once : IEnumeratorLike
    {
        public int Left;

        public readonly int Current => 40;

        public bool MoveNext() => Left-- > 0;
    }

    static int Main()
    {
        int total = 0;
        foreach (int value in new Countdown { From = 4 }) total += value;
        int disposed = 0;
        foreach (var left in new Tracked { Disposed = &disposed }) total += left;
        foreach (var left in new Tracked { Disposed = &disposed })
        {
            if (left == 2) break;
        }

        int* cells = stackalloc int[2] { 1, 2 };
        foreach (ref int cell in new Cells { Items = cells }) cell *= 10;
        total += cells[0] + cells[1];
        total += Sum(new Once { Left = 1 });
        return total + disposed / 100;
    }
}
