# Memory

CΔ has no collector and no hidden allocation, and still most code never calls `free`. Memory
follows three patterns, from the cheapest to the most explicit.

## 1. The stack: a fixed size known up front

In C a scratch buffer is `char buf[32]`. In CΔ it is `Span<byte> buffer = new byte[32];`: one
line, zeroed, and stack memory that is valid until the function returns. The function that fills
it takes a span and does not care where the bytes live. Returning the span, or anything that
points into it, does not compile (`CD2006`). Inside a loop each pass gets new memory. The form for
a fixed array that is a field of a struct is `[InlineArray(N)]`.

From `samples/guide-stack/stack.cs`:

```csharp
using Std;

static class Program
{
    static Result<string> Label(Span<byte> buffer, string name, int level)
    {
        return string.Format(buffer, $"{name}-{level:D3}");
    }

    static Result Main()
    {
        Span<byte> buffer = new byte[32];
        string label = Label(buffer, "boss", 7).Try();
        Console.WriteLine($"{label}").Try();

        string tooLong = "a-name-that-does-not-fit-in-thirty-two-bytes";
        Console.WriteLine($"too long fails: {Label(buffer, tooLong, 7).IsError}").Try();

        Span<int> levels = [3, 1, 4, 1, 5];
        Console.WriteLine($"{levels[0]} {levels[levels.Length - 1]}").Try();
        return default;
    }
}
```

`string.Format(buffer, ...)` writes into the buffer you give it and returns a `Result`: a name
that does not fit is an error value, never an overflow. A collection expression such as
`Span<int> levels = [3, 1, 4, 1, 5]` is the same pattern for a small array of known contents.

## 2. An arena per phase: many allocations, one release

In C, a phase that makes many small strings frees each of them, or leaks them. In C# the
collector frees them later, at a time you do not choose. In CΔ the phase gets an arena: every
allocation is a pointer bump, nothing is freed one by one, and `Reset` or the end of the scope
releases the whole phase at once.

From `samples/guide-arena/arena.cs`:

```csharp
using Std;

static class Program
{
    static Result<int> LongestField(IAllocator allocator, string table)
    {
        int longest = 0;
        foreach (string line in table.EnumerateLines())
        {
            foreach (string field in line.Split(",", StringSplitOptions.TrimEntries))
            {
                string upper = field.ToUpper(allocator).Try();
                if (upper.Bytes.Length > longest)
                {
                    longest = upper.Bytes.Length;
                }
            }
        }

        return longest;
    }

    static Result Main()
    {
        using IArena memory = Heap.Arena(Heap.C());
        for (int pass = 1; pass <= 3; pass++)
        {
            string table = string.Format(memory, $"id, name\n{pass}, Beatrice{pass}\n").Try();
            int longest = LongestField(memory, table).Try();
            Console.WriteLine($"pass {pass}: longest {longest}").Try();
            memory.Reset();
        }

        return default;
    }
}
```

`Heap.Arena(Heap.C())` makes an arena that takes its blocks from the C heap, and `using` returns
them. Everything the three passes allocate (`table`, every `upper`) is gone after `Reset`, so a
phase such as one frame of a game or one request of a server uses constant memory. Because the
helper takes an `IAllocator`, it neither knows nor cares that it was given an arena.

## 3. An owner with `using`: one value, one lifetime

When memory outlives one phase, someone owns it and gives it back. In C that is the pair
`create` and `destroy` that every caller must match. In C# it is `IDisposable`. CΔ uses the same
`IDisposable` and the same `using`, and the owner is a plain struct.

From `samples/guide-owner/owner.cs`:

```csharp
using Std;

struct Roster : IDisposable
{
    public List<string> Names;
    public Dictionary<string, int> Scores;

    public Roster(IAllocator allocator)
    {
        Names = new List<string>(allocator);
        Scores = new Dictionary<string, int>(allocator);
    }

    public void Add(string name, int score)
    {
        Names.Add(name);
        Scores.TryAdd(name, score);
    }

    public void Dispose()
    {
        Names.Dispose();
        Scores.Dispose();
    }
}

static class Program
{
    static int Best(IAllocator allocator)
    {
        using Roster roster = new(allocator);
        roster.Add("ana", 12);
        roster.Add("bo", 30);
        roster.Add("cy", 5);
        int best = 0;
        foreach (string name in roster.Names)
        {
            int score = roster.Scores[name];
            if (score > best)
            {
                best = score;
            }
        }

        return best;
    }

    static Result Main()
    {
        Console.WriteLine($"best {Best(Heap.C())}").Try();
        return default;
    }
}
```

`Roster` owns a list and a dictionary and disposes both. The caller writes one `using` and
cannot forget it, and `Dispose` runs on every exit path. The tests find a missing one: the debug
allocator of [safety-net.md](safety-net.md) reports it as a leak.

## Choosing

| The memory | Use |
|---|---|
| has a size known at compile time and dies with the function | the stack |
| is made in bursts and dies together | an arena, `Reset` between bursts |
| lives for as long as a value says | an owner with `using` |

When none of them fits, the answer is almost always an arena with a longer scope, not a pointer.
