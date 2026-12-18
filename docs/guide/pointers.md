# Pointers

Most CΔ code holds no pointer, and reaching for one is a decision, not a habit. A pointer is the
right tool when the code builds a safe abstraction over raw memory: an allocator, a container, a
view of bytes as another type. Then the pointer lives inside one small function, and everything
outside it uses spans and `Result`.

In C every function that touches the memory carries the risk of every other one.

```c
void *bump_take(Bump *b, size_t size, size_t align);
```

The caller gets a `void *` and a promise.

## One `unsafe` method behind a safe API

From `samples/guide-pointers/pointers.csz`:

```csharp
using Std;

struct Bump
{
    private Span<byte> _memory;
    private int _used;

    public Bump(Span<byte> memory)
    {
        _memory = memory;
        _used = 0;
    }

    public Result<Span<T>> Take<T>(int count) where T : unmanaged
    {
        int alignment = Unsafe.SizeOf<T>();
        int start = _used + Padding(_memory[_used..], alignment);
        int end = start + count * alignment;
        if (end > _memory.Length)
        {
            return Fail(AllocError.OutOfMemory);
        }

        _used = end;
        return View<T>(_memory[start..end]);
    }

    private static unsafe int Padding(Span<byte> from, int alignment)
    {
        fixed (byte* address = from)
        {
            nuint misalignment = (nuint)address % (nuint)alignment;
            return (int)(((nuint)alignment - misalignment) % (nuint)alignment);
        }
    }

    private static unsafe Span<T> View<T>(Span<byte> bytes) where T : unmanaged
    {
        fixed (byte* start = bytes)
        {
            return new Span<T>((T*)start, bytes.Length / sizeof(T));
        }
    }
}

static class Program
{
    static Result Main()
    {
        Span<byte> storage = new byte[64];
        Bump bump = new(storage);
        Span<int> numbers = bump.Take<int>(4).Try();
        Span<long> wide = bump.Take<long>(2).Try();
        numbers[0] = 7;
        wide[1] = 35;
        Console.WriteLine($"{numbers[0] + wide[1]}");
        Console.WriteLine($"full {bump.Take<long>(8).IsError}");
        return default;
    }
}
```

`Take<T>` is the safe API. It computes the alignment, checks that the memory is large enough,
returns an error value when it is not, and gives back a `Span<T>`: a bounds-checked view the
caller cannot lose track of. The cast from bytes to `T*` is the one place that needs `unsafe`, so
it is the one place marked, and `View` is a private function of one `fixed` block. `Padding` reads
the address of the memory in another one, since the alignment of a span is a property of where its
bytes are, not of its offset. A reader who wants to audit the memory safety of `Bump` reads those
two functions and the arithmetic above them, nothing else.

The rules that keep it small:

- `unsafe` is on the smallest method that needs it, not on the type or the file.
- A pointer is never a parameter or return type of anything public. The public surface speaks
  spans, `Result` and allocators.
- A span is built from a pointer and a length together, in one place, so the length is never
  separated from its memory.
- The alignment is computed from the address of the memory (`Padding` above), not assumed from its
  offset.

## When it is the right tool

| Situation | Reason |
|---|---|
| implementing an allocator or a container | the memory has no type yet |
| viewing bytes as a struct, or the reverse | the cast is the operation |
| calling a C function that wants a pointer | a projection usually hides it ([c-libraries.md](c-libraries.md)) |

When none applies, a span, a `ref` or a `Result` does the job and is checked.
