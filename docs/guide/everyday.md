# Everyday CΔ

Most CΔ code holds no pointer and frees nothing by hand. It looks like the C# you know, with
spans where C# has arrays, `Result` where C# throws, and an allocator wherever memory is needed.
This page covers the daily tools; [memory.md](memory.md) covers where memory comes from.

## A pointer and a length is a span

In C a function that reads a sequence takes a pointer and a count, and every caller must keep the
two in step.

```c
int sum(const int *values, size_t count)
{
    int total = 0;
    for (size_t i = 0; i < count; i++) total += values[i];
    return total;
}
```

In CΔ the two travel together as a `ReadOnlySpan<T>`. It is bounds-checked, slices without
copying, and `foreach` walks it. A collection expression makes a small array on the stack.

From `samples/guide-spans/spans.cs`:

```csharp
using Std;

static class Program
{
    static int Sum(ReadOnlySpan<int> values)
    {
        int total = 0;
        foreach (int value in values)
        {
            total += value;
        }

        return total;
    }

    static Result Main()
    {
        ReadOnlySpan<int> numbers = [4, 8, 15, 16, 23, 42];
        Console.WriteLine($"all {Sum(numbers)}").Try();
        Console.WriteLine($"first three {Sum(numbers[..3])}").Try();
        Console.WriteLine($"last two {Sum(numbers[^2..])}").Try();
        return default;
    }
}
```

## Text is a string, not a char pointer

In C text is a `char *` ended by a zero byte, and splitting it means `strtok`, which writes into
the input and hides state. In C# `string.Split` allocates an array.

```csharp
string[] fields = line.Split('=');
int points = int.Parse(fields[1].Trim());
```

In CΔ a `string` is a view of UTF-8 bytes, and nothing here allocates. `Split` fills a span you
own, `EnumerateLines` and the `Split` enumerator walk the text in place, and `Parse` returns a
`Result`. `Length` is gone because a count of UTF-16 units would lie; `Bytes.Length` says what it
counts.

## Errors are values

In C an error is an `int` that callers forget to test. In C# it is an exception that unwinds the
stack invisibly. In CΔ it is the return type: `Result<T, E>` holds a value or an error, and
`.Try()` returns early on an error, exactly where you can see it.

From `samples/guide-text/text.cs`:

```csharp
using Std;

enum ScoreError { MissingSeparator, NotANumber }

static class Program
{
    static Result<int, ScoreError> Score(string line)
    {
        Span<string> fields = ["", ""];
        if (line.Split("=", fields) != 2)
        {
            return ScoreError.MissingSeparator;
        }

        if (!int.Parse(fields[1].Trim()).TryGet(out int points, out _))
        {
            return ScoreError.NotANumber;
        }

        return points;
    }

    static Result Main()
    {
        string table = "ana = 12\nbo = 30\n\ncy = 5\n";
        int total = 0;
        foreach (string line in table.EnumerateLines())
        {
            if (line == "")
            {
                continue;
            }

            total += Score(line).Try();
        }

        Console.WriteLine($"total {total}").Try();
        Console.WriteLine($"bad {Score("dee 7").IsError}").Try();
        return default;
    }
}
```

`Result<int, ScoreError>` names the error. A plain `Result<int>` carries a general `Error`, and a
`Main` that returns a `Result` exits with failure and prints the error when one escapes.
[errors.md](errors.md) goes further.

## Collections own memory, so they take an allocator and are disposed

In C a growable array is a `realloc` you write again each time. In C# `List<T>` hides the
collector. In CΔ `List<T>` and `Dictionary<TKey, TValue>` are structs over an allocator you pass
in, and `using` disposes them when the scope ends, on every path, including an early `Try`.

From `samples/guide-collections/collections.cs`:

```csharp
using Std;

static class Program
{
    static Result<int> CountWords(IAllocator allocator, string text)
    {
        using Dictionary<string, int> counts = new(allocator);
        foreach (string word in text.Split(" ", StringSplitOptions.RemoveEmptyEntries))
        {
            counts.GetValueRefOrAddDefault(word, out _)++;
        }

        int most = 0;
        foreach (var entry in counts)
        {
            if (entry.Value > most)
            {
                most = entry.Value;
            }
        }

        return most;
    }

    static Result Main()
    {
        IAllocator allocator = Heap.C();
        using List<int> squares = new(allocator);
        for (int i = 1; i <= 5; i++)
        {
            squares.Add(i * i);
        }

        foreach (int square in squares)
        {
            Console.WriteLine($"{square}").Try();
        }

        int most = CountWords(allocator, "to be or not to be and to go").Try();
        Console.WriteLine($"most {most}").Try();
        return default;
    }
}
```

`Heap.C()` is the allocator that calls `malloc` and `free`. Passing the allocator in, instead of
reaching for a global one, is the rule the rest of the guide builds on.
