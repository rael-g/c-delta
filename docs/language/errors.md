# Errors

CΔ has no exceptions. A function that can fail returns an error union, and the caller must handle
it. A situation that cannot be handled is a panic, which stops the program.

## Error sets

An error set is an ordinary `enum`:

```csharp
enum FileError { NotFound, AccessDenied, IsDirectory }
enum ConfigError { NotFound, Malformed }
```

The identity of an error is its **member name**, across the whole program: `FileError.NotFound`
and `ConfigError.NotFound` are the same error. The compiler gives every distinct error name of the
program one code, starting at `1`; `0` means success. The numeric values declared in the enum
remain the values of the enum itself and are unrelated to error codes.

`Error` (corelib) is the set of all errors of the program. `error.Name` is its member name as
UTF-8 text, from a table the compiler emits only if `Name` is used.

## Error unions

| Type | Meaning | Layout |
|---|---|---|
| `Result` | success or any error | `uint16_t` code |
| `Result<T>` | a `T` or any error | `T` and a `uint16_t` code |
| `Result<T, E>` | a `T` or an error of set `E` | `T` and a `uint16_t` code |
| `Result<Void, E>` | success or an error of set `E` | `uint16_t` code |

Codes are `uint16_t` until a program has more than 65535 distinct error names, which is an error.

Making them:

```csharp
static Result<int, ParseError> Digit(byte c)
{
    if (c < '0' || c > '9') return ParseError.InvalidDigit;
    return c - '0';
}

static Result<File> Open(ReadOnlySpan<byte> path)
{
    if (path.Length == 0) return Fail(FileError.NotFound);
    ...
}
```

- A `T` converts implicitly to `Result<T>` and `Result<T, E>`.
- An `E` converts implicitly to `Result<T, E>`.
- `Fail(e)` converts any error set member to `Error`, which converts implicitly to `Result` and
  `Result<T>`. A generic conversion from every enum cannot be declared in C#, hence `Fail`.
- `default` is success with the default payload: `return default;` ends a `Result` function.
- Code generic over an error set takes it as a type parameter `where E : struct, Enum`:
  `Result<T, E>`, `Fail(e)` and the conversions above work on it, and each instantiation has the
  set of its type argument.

## Handling

| Need | CΔ |
|---|---|
| Propagate to the caller | `var f = Open(path).Try();` |
| Replace an error with a value | `var n = Parse(s).Catch(0);` |
| Inspect | `if (!r.TryGet(out var value, out var error)) { ... }` |
| Branch on the error | `switch (error) { case FileError.NotFound: ... }` |
| Assert success | `r.Value`: illegal behavior if `r` is an error |
| Read the error | `r.Error`: illegal behavior if `r` is a success |
| Test | `r.IsError` |
| Ignore deliberately | `_ = Close(f);` |

### `Try`

`r.Try()` evaluates `r`; on success it yields the payload, on error it returns the error from the
enclosing function, running the pending `ErrDefer` and `Defer` bodies first.

- The enclosing function must return a `Result` type (`CD3001`).
- If it returns `Result<U, F>`, every member name of the operand's set must exist in `F`
  (`CD3002`). If it returns `Result` or `Result<U>`, any set is accepted.
- `Try` is an extension method call in syntax and a control flow statement in meaning. It is the
  only intrinsic that returns from its caller; its name says so.
- It is postfix, so a chain reads in the order it runs and never nests:
  `File.Open(io, path).Try().ReadAll(io, a).Try()`. `Catch` is postfix too: `Parse(s).Catch(0)`.

### A `Result` cannot be dropped

An expression statement whose value is a `Result` type is an error (`CD3004`). Discard explicitly
with `_ =`.

## `ErrDefer`

```csharp
static Result<Buffer> Make(IAllocator a)
{
    var memory = a.Alloc(4096, 16).Try();
    ErrDefer(() => a.Free(memory));
    var header = WriteHeader(memory).Try();
    return new Buffer(memory, header);
}
```

`ErrDefer(() => body)` runs `body` when the scope exits by returning an error, through `Try` or
through a `return` whose value is an error. It is allowed only in functions returning a `Result`
(`CD3003`). The argument of `Defer` and `ErrDefer` must be a lambda written in place (`CD3005`);
it is inlined, never turned into a delegate. Ordering with `Defer` is in
[memory.md](memory.md#defer).

## Error return traces

In Debug and ReleaseSafe the compiler records, per thread (in one global without libc), the source location of each `Try` and
`return` that propagated an error, in a fixed ring of 32 entries. When `Main` returns an error or a
panic happens while an error is in flight, the trace is printed. ReleaseFast and ReleaseSmall
record nothing. The ring needs no allocation and is part of the generated code, not a runtime.
An error handled by `Catch` or `TryGet` removes the entries it added, so the trace shows only the
path of the error that is still in flight. `PrintErrorTrace()` writes the trace of the current
thread to standard error, as a failing `Main` does, and leaves it unchanged; it writes nothing
when the trace is empty, in ReleaseFast and ReleaseSmall, and without libc. `Std.Process.Run`
writes `error: <Name>` with `error.Name`, then calls it; a `[PanicHandler]` may call it too. The output format is in
[../compiler/backend-c.md](../compiler/backend-c.md#output-of-a-panic).

## Panics

```csharp
throw Panic("index table corrupted");
throw Unreachable();
```

- A panic calls the panic handler and never returns. Nothing unwinds and no `Defer` runs.
- `Panic` and `Unreachable` are intrinsics returning a corelib `Exception`. They can only be the
  operand of `throw` (`CD3007`), and `throw` accepts nothing else (`CD1011`). Using `throw` gives
  them C# flow analysis for free: code after them is unreachable, and a function ending in one
  needs no `return`.
- `Unreachable` in Debug and ReleaseSafe panics with "reached unreachable code". In ReleaseFast
  and ReleaseSmall reaching it is illegal behavior, so the C compiler may optimize on it.
- Every safety check failure ([memory.md](memory.md#build-modes-and-illegal-behavior)) is a panic.

### Stack traces

In Debug and ReleaseSafe, and wherever the property `StackTraces` is set, a panic also reports the
calls that led to it. Capturing them needs nothing of the platform but its own stack: every function
keeps a frame pointer, and the panic walks the chain of frames and records up to 32 return
addresses, on a console or on bare metal as on a desktop. WebAssembly keeps its call stack outside
the memory a program can read, so a wasm build captures nothing, its handler gets no frames and
`StackTrace.BuildId()` is `0`, as where stack traces are off; the build keeps the module's function
names instead, so the trap that ends the panic shows the runtime's own trace, by C names that the
symbols file maps to IR names. Turning addresses into files and lines needs the debug information,
which the program does not carry at run time, so it happens on the host:

- the program writes each frame as its offset in its own image, with an identifier of the build;
- `cdc run` and `cdc test` resolve those lines as they print the program's output, from the debug
  information of the build they made;
- `cdc symbolize` resolves a saved report later, such as one a console or a device sent back, given
  the build's output and its debug information.

A function with `[StackTraceHidden]`, the attribute .NET gives the same meaning, is left out of a
resolved trace, so a helper that checks for its caller and panics shows the caller's line first.
Nothing is passed to the helper for it: the position comes from the return addresses the frames
already hold. Inlined calls appear as their own frames, from the inlining records of the debug
information.

The error return trace of [above](#error-return-traces) is a different thing and stays: it records
the `Try` that propagated an error, with no debug information and in every safe build, so a failure
reported as an error names its lines even where stack traces are off.

### The panic handler

The default handler writes the message, the source location and the error return trace to
standard error when libc is linked, then aborts; without libc it executes a trap instruction. A
program replaces it with one function:

```csharp
[PanicHandler]
static void OnPanic(ReadOnlySpan<byte> message, ReadOnlySpan<byte> file, int line)
{
    ...
    throw Unreachable();
}
```

A handler may take a fourth parameter, `ReadOnlySpan<nuint> returnAddresses`, the frames captured
for the panic as the default handler writes them: offsets from the start of the image, or absolute
addresses on a freestanding target, empty where stack traces are off. `StackTrace.BuildId()` of the
corelib gives the build identifier as a `UInt128`, `0` where stack traces are off. A program on a
console or on bare metal sends both with its report, and `cdc symbolize` reads them in the block
format of the [default output](../compiler/backend-c.md#output-of-a-panic), which the handler writes
with `{id:x32}` and `{offset:x}`.

`StackTrace.Capture(Span<nuint> frames)` of the corelib records the return addresses of its
caller's frames into `frames`, in the same form, and returns how many it wrote: up to the span's
length, `0` where stack traces are off. A tool that reports where something happened, such as the
debug allocator, writes them in the same block, so `cdc` resolves them as it resolves a panic's.

Only one `[PanicHandler]` may exist in a program (`CD3008`), and it must not return.

### Access faults

In Debug and ReleaseSafe, and wherever stack traces are on, an access to memory the OS refuses is a
panic like any other, with the frames of the access: `access fault at 0x<address>`, through the
same handler. On POSIX the runtime catches `SIGSEGV` and `SIGBUS` on a stack of its own, so a
stack overflow is caught too, and on Windows an access violation; a freestanding target has no
such signal and keeps the platform's behavior. Before panicking, the runtime asks every
`DebugAllocator` in page mode whether the address is in one of its pages, and if so the panic is
that allocator's message instead ([std.md](../std.md#debug-allocator)).

## `Main`

| Signature | Exit code |
|---|---|
| `static void Main()` | `0` |
| `static int Main()` | the returned value |
| `static Result Main()` | `0` on success; on error `1`, with `error: <Name>` and the trace on standard error |
| `static Result<int> Main()` | the returned value, or as above |

Any other `Main` is `CD3006`. Arguments are read with `Std.Process.Args()`. An executable without
`Main` starts at the `main` of its C sources ([c-interop.md](c-interop.md#compiling-c-sources)).

Top-level statements are the entry point of their file, returning nothing or an `int` as in C#.
They cannot use `Try`, since they do not return a `Result`; `Std.Process.Run` runs a function
returning `Result` or `Result<int>`, reports an error as a failing `Main` would, and gives the
exit code:

```csharp
using Std;

return Process.Run(Run);

static Result Run()
{
    var lines = CountLines(Process.Args()[1]).Try();
    Debug.Print($"{lines}\n");
    return default;
}
```
