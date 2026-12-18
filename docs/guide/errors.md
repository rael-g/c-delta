# Errors

CΔ has no exceptions. A function that can fail says so in its return type, and the caller sees
every place an error can leave the function.

In C a failure is a return code the caller may ignore, or `errno` that something else may have
overwritten. In C# it is an exception that unwinds the stack without showing in any signature.

```csharp
int fd = open(path, O_RDONLY);
if (fd < 0) return -1;
```

## Error sets are enums, and an error is its name

From `samples/guide-errors/errors.csz`:

```csharp
using Std;

enum ParseError { Empty, NotADigit }
enum ConfigError { Empty, NotADigit, TooLarge }

static class Program
{
    private const int Limit = 100;

    static Result<int, ParseError> Parse(string text)
    {
        if (text == "")
        {
            return ParseError.Empty;
        }

        if (!int.Parse(text).TryGet(out int value, out _))
        {
            return ParseError.NotADigit;
        }

        return value;
    }

    static Result<int, ConfigError> Port(string text)
    {
        int value = Parse(text).Try();
        if (value > Limit)
        {
            return ConfigError.TooLarge;
        }

        return value;
    }

    static Result<Span<byte>> Reserve(IAllocator allocator, string text)
    {
        Span<byte> block = allocator.Alloc(16, 8).Try();
        ErrDefer(() => allocator.Free(block));
        block[0] = (byte)Port(text).Try();
        return block;
    }

    static Result Main()
    {
        Console.WriteLine($"ok {Port("80").Catch(-1)}");
        Console.WriteLine($"too large {Port("500").Catch(-1)}");
        Console.WriteLine($"empty {Port("").Catch(-1)}");

        if (!Port("x1").TryGet(out int port, out ConfigError error))
        {
            Console.WriteLine($"error {error}");
        }

        IAllocator allocator = Heap.C();
        Span<byte> block = Reserve(allocator, "80").Try();
        Console.WriteLine($"reserved for port {block[0]}");
        allocator.Free(block);
        Console.WriteLine($"rejected {Reserve(allocator, "500").IsError}");
        return default;
    }
}
```

`ParseError` and `ConfigError` are ordinary enums. The identity of an error is its member name, so
`Empty` is the same error in both sets, and `Try` passes an error between functions of different
sets without a conversion. If `ConfigError` had no `NotADigit`, the call `Parse(text).Try()` in `Port`
would not compile (`CD3002`): the compiler checks that every error a callee can return is one the
caller declares.

| Need | Write |
|---|---|
| pass the error up | `Parse(text).Try()` |
| use a default instead | `Port("500").Catch(-1)` |
| look at the error | `if (!r.TryGet(out int value, out ConfigError error))` |
| give back what you hold on the error path | `ErrDefer(() => allocator.Free(block))` |
| test only | `r.IsError` |

`Reserve` shows `ErrDefer`: the block is freed only when the function leaves with an error, and
handed to the caller when it succeeds. A `Result` cannot be dropped: a statement that ignores one
does not compile, and `_ =` says on purpose that you do not care.

## Where an error came from

A failing `Main` prints the error and the path it took through the program, one line for every
`Try` and `return` that carried it. There is nothing to enable and no debug information is needed.

From `samples/guide-trace/trace.csz`:

```csharp
using Std;

enum LoadError { NotFound }

static class Program
{
    static Result<string> Load(IAllocator allocator, string path)
    {
        if (!File.Exists(path))
        {
            return Fail(LoadError.NotFound);
        }

        return File.ReadAllText(allocator, path).Try();
    }

    static Result<int> Settings(IAllocator allocator)
    {
        string text = Load(allocator, "settings.cfg").Try();
        return text.Bytes.Length;
    }

    static Result Main()
    {
        IAllocator allocator = Heap.C();
        Console.WriteLine($"settings {Settings(allocator).Try()}");
        return default;
    }
}
```

Running it prints:

```
error: NotFound
error return trace:
  trace.csz:11
  trace.csz:19
  trace.csz:26
```

and exits with status 1. The three lines are where `Fail` made the error, where `Settings` passed
it on and where `Main` did. `Fail(LoadError.NotFound)` turns a member of any error set into the
general `Error`, which the plain `Result<string>` carries. ReleaseFast and ReleaseSmall record no
trace.

## Errors and panics

An error is an expected failure the caller can handle. A panic is a bug: an index out of range, an
integer overflow, a broken invariant. It stops the program with a message and a stack trace, and
nothing unwinds. Use a `Result` when a caller could do something about it; do not use a panic for
bad input.

Running out of memory panics, so that a call such as `ToUpper` or `Path.Combine` has no `Try()` to
write for a failure most code cannot handle, and neither does `Console.WriteLine`, which ends the
program quietly when its output is a closed pipe. Code that must survive running out of memory
asks for it: `Mem.TryAllocSpan` and `TryEnsureCapacity` return the error as a `Result`, and
[safety-net.md](safety-net.md) shows how to test that path.
