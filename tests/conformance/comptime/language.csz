using System;
using CDelta;

interface ICounter
{
    int Next();
}

struct Counter : ICounter
{
    public int Value;
    public int Next() => ++Value;
}

enum Failure { Negative, TooLarge }

static unsafe class Program
{
    public static readonly int Generic = Twice<Counter>();
    public static readonly int Results = Sum();
    public static readonly int Captures = Capture();
    public static readonly int Spans = Slice();
    public static readonly int Stack = Allocate(8);
    public static readonly int Optionals = Maybe(3) ?? -1;
    public static readonly int Absent = Maybe(-3) ?? -1;
    public static readonly int Recursion = Fibonacci(15);
    public static readonly int Patterns = Classify(7) * 100 + Classify(70);

    static int Twice<T>() where T : struct, ICounter
    {
        T counter = default;
        counter.Next();
        return counter.Next();
    }

    static Result<int, Failure> Check(int value)
    {
        if (value < 0) return Failure.Negative;
        if (value > 10) return Failure.TooLarge;
        return value;
    }

    static Result<int, Failure> Both(int left, int right) => Check(left).Try() + Check(right).Try();

    static int Sum()
    {
        int total = Both(2, 3).Catch(100);
        total += Both(2, 30).Catch(100);
        return total;
    }

    static int Capture()
    {
        int total = 0;
        Action<int> add = value => total += value;
        add(4);
        add(5);
        return total;
    }

    static int Slice()
    {
        ReadOnlySpan<int> items = [1, 2, 3, 4, 5, 6];
        int total = 0;
        foreach (int item in items[2..5]) total += item;
        return total;
    }

    static int Allocate(int count)
    {
        int* items = stackalloc int[count];
        for (int i = 0; i < count; i++) items[i] = i * i;
        var span = new Span<int>(items, count);
        int total = 0;
        foreach (int item in span) total += item;
        return total;
    }

    static int? Maybe(int value) => value < 0 ? null : value * 2;

    static int Fibonacci(int n) => n < 2 ? n : Fibonacci(n - 1) + Fibonacci(n - 2);

    static int Classify(int value) => value switch { < 0 => 0, < 10 => 1, _ => 2 };

    static int Main()
    {
        if (Generic != 2) return 1;
        if (Results != 105) return 2;
        if (Captures != 9) return 3;
        if (Spans != 12) return 4;
        if (Stack != 140) return 5;
        if (Optionals != 6 || Absent != -1) return 6;
        if (Recursion != 610) return 7;
        if (Patterns != 102) return 8;
        return 42;
    }
}
