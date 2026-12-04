using System;

struct Empty { }

struct Pair<TKey, TValue> { public TKey Key; public TValue Value; }

static class Program
{
    static Pair<TKey, TValue> Make<TKey, TValue>(TValue value) => new Pair<TKey, TValue> { Value = value };

    static int Main()
    {
        Pair<string, int> text = Make<string, int>(3);
        Pair<Empty, int> empty = Make<Empty, int>(4);
        Pair<Pair<int, int>, int> nested = Make<Pair<int, int>, int>(5);
        return text.Key.Bytes.Length + text.Value + empty.Value + nested.Key.Value + nested.Value;
    }
}
