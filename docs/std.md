# Standard library

The std is a CΔ package shipped with the compiler. It is not a BCL, but it closes the largest
gaps the absence of one leaves, and it is lazy: where a C library already solves a problem well
and fits CΔ's rules, the std projects it instead of reimplementing it (D147).

## Rules

- Every function that allocates takes an `IAllocator` (or a type parameter constrained to it).
- Every function that can fail returns a `Result`; nothing in the std panics on bad input, only on
  illegal behavior and on running out of memory (D308).
- Running out of memory panics with `out of memory`, and every member that may allocate carries
  `[AllocationPanic]`. A member whose purpose is to allocate or to reserve has a twin named `Try`
  and its name (`TryAllocSpan`, `TryEnsureCapacity`) that returns `AllocError.OutOfMemory`
  instead, and `AddWithinCapacity` returns an error instead of growing, so code that must survive
  reserves first and then works within what it reserved.
- Every public type is in namespace `Std`. A module (`Std.Mem`, `Std.Heap`) groups documentation and
  the folders of `lib/std`; it is not a namespace. A type takes the name of its .NET counterpart or
  the one its signature gives, and the members of a module that belong to no type are static members
  of a class named after the last segment of the module (`Mem.Copy`, `Text.FromUtf8`, `Fmt.Write`),
  except in `Std.C`, whose class is `CInterop` because `C` is the usual name of a class of imports,
  and `Std.Math`, whose class is `Checked` because `Math` is the corelib's.
- A field that is not part of its type's contract is `private`, or `internal` when another type of
  the std uses it, and its name starts with `_` (`_backing`, `_used`), as C# names private fields; a
  type only such fields hold is `internal`.
- Wrapping is an implementation detail: the public surface of the std speaks CΔ (spans, `Result`,
  allocators), never raw C types.
- What needs the OS works through libc on targets that link it, and through the OS API where
  libc is absent or worse (Windows uses Win32 directly).
- The std follows the same subset rules as user code; it gets no exemption.
- From 1.0, the std and the corelib only grow; before 1.0 they change freely. A build has one of
  each, shared by packages of every edition, so nothing in it is removed or changed incompatibly: a
  member that ages gets `[Obsolete]` naming its replacement, and an incompatible change is a new
  member (D161). The fields and types that start with `_` are exempt.

## What is CΔ and what is projected

A module is written in CΔ when any of these holds:

- it must work at comptime (the interpreter runs no C bodies before the [C parity arc](roadmap.md#c-parity));
- it must work on freestanding targets, where there is no libc;
- it is generic: a CΔ `List<T>` is monomorphized and typed, a C container is `void*`.

Otherwise it may be built on a C library, which the std vendors as `CSource` items compiled by the
same toolchain, with the same target and mode, and links statically, private to each output
([language/modules-build.md](language/modules-build.md#linkage), D356). A C library qualifies only
when all of these hold:

| Criterion | Why |
|---|---|
| a permissive license (MIT, BSD, ISC, zlib, Apache-2.0, public domain); never GPL or LGPL | the license of a static library binds the user's program |
| it allocates nothing, or through hooks given per object or context, so each maps to an `IAllocator` | every function that allocates takes an allocator; a process-wide allocator hook does not qualify |
| no hidden mutable global state, or the projection can confine it completely | locale, static buffers and global initialization change behavior at a distance |
| errors come back as return values, never through `abort`, `exit` or `longjmp` | they become `Result` |
| reentrant per context | `Std.Threading` makes no global lock |
| it builds as C99 or C11 from a list of files on every tier 1 target, without its own build system | the std is built by `cdc`, from pinned sources |

A library that fails a criterion is not part of the std. A program that accepts its defects uses
it directly with `[Import]`, which is already zero cost.

A projected module is the projection's output over the library's headers (errno and
status codes to `Result`, pointer and length pairs to spans, allocation hooks to `IAllocator`),
plus a thin hand-written layer where the semantics need it. Its public surface speaks CΔ only.

## Modules

| Module | Contents | Built on |
|---|---|---|
| `Std.Mem` | `Copy`, `Set`, `Eql`; extension members on `Span<T>` and `ReadOnlySpan<T>` with the meaning of C#'s span extensions: `IndexOf` and `LastIndexOf` of an element or a span (the element index, `-1` when absent), `StartsWith`, `EndsWith`; `Swap`, `AllocError`, `AllocSpan<T>`, `FreeSpan<T>`, `Dupe<T>` | CΔ loops, so that they run at comptime and on freestanding targets |
| `Std.Heap` | `PageAllocator`, `CAllocator` (`malloc`, `realloc`, `free`), `FixedBufferAllocator`, `ArenaAllocator`, `VirtualArenaAllocator` ([below](#virtual-arena)), `DebugAllocator` | the OS page API, libc |
| `Std.Collections` | `List<T>` (growable array), `Dictionary<TKey, TValue>` and `HashSet<T>` (keys compared and hashed by the std's [equality](#equality) and [hashing](#hashing)), `Dictionary<TKey, TValue, TComparer>` and `HashSet<T, TComparer>` with an `IEqualityComparer<T>` given at construction, `Queue<T>`, `Stack<T>`, `EventHandlers<TDelegate>` (the handlers of an event, which converts to the delegate that calls each in the order they were added, [language/generics-interfaces-delegates.md](language/generics-interfaces-delegates.md#events)), `Pool<T>` (slots addressed by a `Handle<T>` of the slot's address and a generation, through which a `[Handled]` struct is used as its own value; a stale handle panics at its access, [language/memory.md](language/memory.md#handles)); every growing operation takes the allocator given at construction and panics when memory runs out, `EnsureCapacity` panics as `Add` does and `TryEnsureCapacity` returns a `Result`, `AddWithinCapacity` returns an error instead of growing, and `Add` within the reserved capacity never allocates (D026) | itself |
| `Std.Text` | `StringBuilder` (a struct over an allocator, with an interpolated string handler for `Append($"...")`, `ToString()` giving a `string` over its buffer); extension members on `string`: `StartsWith`, `EndsWith`, `Contains`, `Split`, `SplitOnce`, `EnumerateLines`, `Trim`, `EqualsIgnoreCase`; `FromUtf8` validation; `string.Concat(allocator, ...)`, `ToUpper(allocator)`, `ToLower(allocator)`; static extensions `int.Parse(string)` and the other numeric types returning `Result`; `Ascii`; formatting of integers and floats | itself, since formatting runs at comptime |
| `Std.Fmt` | `IWriter`, interpolated string handlers that format into a writer, a buffer or an allocation, `string.Format(buffer, $"...")` and `string.Format(allocator, $"...")`, the `{value:spec}` format specifiers, `IFormattable` for formatters | itself, with comptime `TypeInfo` for structs and enums |
| `Std.Io` | `IReader`, `IWriter`, `BufferedReader<T>`, `BufferedWriter<T>`, `Console` for the standard streams | `read`, `write`; Win32 handles |
| `Std.Fs` | `File`, `Dir`, open, read, write, stat, iterate, paths | POSIX through libc; Win32 |
| `Std.Process` | `Process` with `Args()`, `Exit`, `Run(Func<Result>)` and `Run(Func<Result<int>>)` giving the exit code of a failing `Main`, and child processes; `Environment` | libc; Win32 |
| `Std.Linq` | lazy queries over spans and enumerators, each operator a struct holding its source and delegate: `Where`, `Select`, `SelectMany`, `Take`, `Skip`, `TakeWhile`, `SkipWhile`, `Zip`, `Concat`; terminals `Count`, `Any`, `All`, `Sum`, `Min`, `Max`, `Aggregate`, `First` and `Last` as optionals; those that need memory take an allocator: `ToList(allocator)`, `OrderBy` and `GroupBy`. Method syntax only; query expressions stay removed (`CD1014`) | itself |
| `Std.Time` | monotonic and wall clocks, `Sleep`, `Stopwatch`, `TimeSpan`, `DateTime` (UTC; time zones are later) | `clock_gettime`; Win32 |
| `Std.Random` | `Random`, a struct with an explicit seed; `Random.Shared`, one per thread, seeded from the OS | itself; the OS for seeding |
| `Std.Threading` | `Thread`, `ThreadLocal<T>`, `Atomic<T>`, `SpinWait`, `Mutex`, `RwLock`, `SpinLock`, `Condition`, `Semaphore`, `Barrier`, `CountdownEvent`, `ResetEvent`, `Once`, `Lazy<T>`, `CancellationTokenSource`, `CancellationToken` ([below](#concurrency)) | pthreads, Win32; futex, `WaitOnAddress`, `__ulock` |
| `Std.Math` | `Checked`, integer arithmetic with overflow as an error value; the functions of `<math.h>` are the corelib's `Math` and `MathF`, and wrapping is `unchecked(...)` | compiler builtins |
| `Std.Debug` | `Print` to standard error, `Assert`; the error return trace and stack traces are the runtime's ([language/errors.md](language/errors.md#stack-traces)) | `write`; Win32 handles |
| `Std.Testing` | `Assert` ([tests](language/modules-build.md#tests)), `Allocator`, `Executable`, `TempDir` | `Std.Debug`, `Std.Fmt`; `Std.Fs` and `Std.Process` for `TempDir` and `Executable` |
| `Std.NativeLibrary` | `NativeLibrary`, a library loaded at run time: `Load(string path)` giving `Result<NativeLibrary>`, `GetExport(string name)` giving `Result<nint>` for the caller to cast to a `delegate* unmanaged`, and `Free()`; the path and the name are copied with their terminator into a stack buffer of the platform's longest path, so loading allocates nothing, and a longer one is an error | `dlopen`, `dlsym`, `dlclose`; `LoadLibraryW`, `GetProcAddress`, `FreeLibrary` |
| `Std.C` | helpers for C interop: `CString`, `s.ToCString(allocator)`, `CInterop.Flexible`, `CInterop.Errno()` | libc |

## Signatures

The public surface of the std follows these rules, so that a member's signature is derived, not
chosen.

### Derived from .NET

A member with a .NET counterpart of the same name and purpose keeps the counterpart's signature: its
name, type parameters, parameter names and order, and the overloads the subset can express. Then, in
this order:

1. A type that allocates as it is used, such as `List<T>`, `Dictionary<TKey, TValue>` or
   `StringBuilder`, takes an `IAllocator allocator` as the first parameter of each constructor,
   keeps it, and implements `IDisposable`, whose `Dispose` frees what it holds; a constructor that
   would allocate, such as one with a capacity, is left out, and `EnsureCapacity` reserves instead.
   Any other member that allocates takes `IAllocator allocator` as its first parameter, after `this`
   for an extension member.
2. A member that .NET makes throw for bad input or for the environment returns a result with the
   error set of its module ([below](#error-sets)). An index or a length out of range, a key an
   indexer does not find, an enum argument outside its members, and a combination of arguments the
   member excludes (such as `FileMode.Append` with `FileAccess.Read`) are illegal behavior, as on
   spans, and are not reported by a `Result`: they are mistakes of the calling code, not conditions
   of its input or of the environment.
3. A member that grows a collection as a side effect carries `[AllocationPanic]`, as the rules above
   say.
4. A member that returns an `IEnumerable<T>` returns a public nested struct `Enumerator`, as
   `List<T>.Enumerator` is in .NET, with `bool MoveNext()` and the property `Current`, so that
   `foreach` takes it ([language/subset.md](language/subset.md#statements)).
5. Members of `object` (`Equals(object)`, `GetHashCode()`, `ToString()`) are not overridden:
   equality is [below](#equality), hashing is in [the hashing rule](#hashing), and text is
   `Std.Fmt`, where text other than the default comes from a formatter (`IFormattable`).
6. A type parameter that .NET constrains to `IEquatable<T>` or `IComparable<T>` for equality is left
   unconstrained and uses the std's equality; ordering keeps the .NET constraint.
7. A property and an indexer stay as .NET declares them (D379, D392): `list.Count`,
   `builder.Length`, `dict[key] = value`. A setter that grows a collection uses the allocator the
   collection keeps and carries `[AllocationPanic]`, as `Add` does.

A member without a .NET counterpart has its signature in this section. A member whose signature
these rules leave open is a question to the owner, not a choice.

### Equality

The std compares two values of one type the same way everywhere: `Mem.Eql`, the span extensions, the
keys of `Dictionary` and `HashSet`, the members of `List<T>` that look for an item, and
`Assert.Equal`. A type that implements `IEquatable<T>` is compared by its `Equals`. Otherwise
primitives and enums compare with `==`, `string` by its bytes, other spans by address and length,
pointers and function pointers by address, interface values, delegates and closures by both of their
addresses, so that two are equal when they call the same function on the same target, optionals by
presence and then value, `[Union]` values by member and then value, and structs, tuples, inline
arrays and fixed buffers field by field and element by element in this same way. A struct whose
fields overlap (`LayoutKind.Explicit`, an imported C union) has no such equality: comparing or
hashing one without its own `Equals` is `CD5009`.

Generic code reaches it through the .NET names, which the corelib declares and the core writes for
each concrete type at instantiation ([compiler/ir.md](compiler/ir.md#places-operands-and-values)):
`EqualityComparer<T>.Default.Equals(x, y)` is this equality, and
`EqualityComparer<T>.Default.GetHashCode(obj)` is the hash of [the hashing rule](#hashing), which
agrees with it: values equal by it hash the same. `EqualityComparer<T>` implements
`IEqualityComparer<T>`, as in .NET, and is the comparer of `Dictionary<TKey, TValue>` and
`HashSet<T>`. A struct that overrides `GetHashCode()` is hashed by it, as in .NET. A type with its
own `Equals` and no such override has no hash that agrees with it, so hashing one, or a struct or
optional that holds one, is `CD5008` at the instantiation that needs it; a table of such keys takes
an `IEqualityComparer<T>`.

### Error sets

Every member that can fail returns `Result<T, E>`, or `Result<Void, E>` without a value, where `E`
is the error set of its module. A member whose only failure is running out of memory returns
`Result<T, AllocError>`, which only a `Try` twin does (D308), and one that passes on the errors of an `IReader` or `IWriter` the caller
supplies returns `Result` or `Result<T>`. Errors are identified by name
([language/errors.md](language/errors.md#error-sets)), so `OutOfMemory` and `NotFound` are one error
whichever set carries them.

| Module | Error set |
|---|---|
| `Std.Mem`, `Std.Heap` | `AllocError { OutOfMemory }` |
| `Std.Collections` | `CollectionError { DuplicateKey, CapacityExceeded }` |
| `Std.Io`, `Std.Fs`, `Std.Process` | `IoError`, below |
| `Std.Text` | `TextError { InvalidFormat, Overflow, InvalidUtf8 }` |
| `Std.Fmt` | `FmtError { NoSpaceLeft }` |
| `Std.Math` | `MathError { Overflow }` |
| `Std.Testing` | `AssertError { Failed }` |
| `Std.Json` | `JsonError { InvalidJson, Overflow }` |

`IoError` is what the OS reports, mapped from `errno` and from Win32 error codes; a call interrupted
by a signal (`EINTR`) is retried, and any code the table does not name is `Unexpected`. Where an OS
reports one condition by another code, the std asks what the path is and reports the member that
names the condition, so the same mistake gives the same member on every OS (D292):

| Member | `errno` | Win32 |
|---|---|---|
| `NotFound` | `ENOENT` | `ERROR_FILE_NOT_FOUND`, `ERROR_PATH_NOT_FOUND` |
| `AlreadyExists` | `EEXIST` | `ERROR_FILE_EXISTS`, `ERROR_ALREADY_EXISTS` |
| `AccessDenied` | `EACCES`, `EPERM` | `ERROR_ACCESS_DENIED` |
| `IsDirectory` | `EISDIR` | `ERROR_ACCESS_DENIED` on a path that is a directory |
| `NotDirectory` | `ENOTDIR` | `ERROR_DIRECTORY`, `ERROR_INVALID_NAME` on a path that is a file |
| `DirectoryNotEmpty` | `ENOTEMPTY`, `EEXIST` from `rmdir` | `ERROR_DIR_NOT_EMPTY` |
| `NameTooLong` | `ENAMETOOLONG` | `ERROR_FILENAME_EXCED_RANGE` |
| `InvalidName` | | `ERROR_INVALID_NAME` |
| `NoSpaceLeft` | `ENOSPC`, `EDQUOT` | `ERROR_DISK_FULL`, `ERROR_HANDLE_DISK_FULL` |
| `ReadOnlyFileSystem` | `EROFS` | `ERROR_WRITE_PROTECT` |
| `FileBusy` | `EBUSY`, `ETXTBSY` | `ERROR_SHARING_VIOLATION`, `ERROR_LOCK_VIOLATION` |
| `BrokenPipe` | `EPIPE` | `ERROR_BROKEN_PIPE`, `ERROR_NO_DATA` |
| `TooManyOpenFiles` | `EMFILE`, `ENFILE` | `ERROR_TOO_MANY_OPEN_FILES` |
| `SystemResources` | `ENOMEM`, `ENOBUFS`, `EAGAIN` from `fork` or `posix_spawn` | `ERROR_NOT_ENOUGH_MEMORY`, `ERROR_OUTOFMEMORY` |
| `InputOutput` | `EIO` | `ERROR_IO_DEVICE` |
| `InvalidSeek` | `EINVAL` from `lseek` | `ERROR_NEGATIVE_SEEK` |
| `Unseekable` | `ESPIPE` | |
| `Unexpected` | any other | any other |

The std adds members of its own to the set: `EndOfStream` when a read needs more bytes than the
stream has, `StreamTooLong` when a line does not fit the buffer that reads it, `InvalidUtf8` when
text read from outside is not UTF-8, `NameTooLong` and `InvalidName` for a path too long for the
platform or holding a NUL byte, and `OutOfMemory` from an allocator the member was given.

### `Std.Mem`

```csharp
namespace Std;

public enum AllocError { OutOfMemory }

public static class Mem
{
    public static void Copy<T>(ReadOnlySpan<T> source, Span<T> destination);
    public static void Set<T>(Span<T> destination, T value);
    public static bool Eql<T>(ReadOnlySpan<T> a, ReadOnlySpan<T> b);
    public static void Swap<T>(ref T a, ref T b);
    public static Span<T> AllocSpan<T>(IAllocator allocator, int length);
    public static Result<Span<T>, AllocError> TryAllocSpan<T>(IAllocator allocator, int length);
    public static void FreeSpan<T>(IAllocator allocator, ReadOnlySpan<T> span);
    public static Span<T> Dupe<T>(IAllocator allocator, ReadOnlySpan<T> source);
    public static Result<Span<T>, AllocError> TryDupe<T>(IAllocator allocator, ReadOnlySpan<T> source);
}

public static class Sorting
{
    extension<T>(Span<T> span)
    {
        public void Sort() where T : IComparable<T>;
        public void Sort(Comparison<T> comparison);
        public void Sort<TComparer>(TComparer comparer) where TComparer : IComparer<T>;
    }

    extension<T>(ReadOnlySpan<T> span)
    {
        public int BinarySearch(T value) where T : IComparable<T>;
        public int BinarySearch<TComparer>(T value, TComparer comparer)
            where TComparer : IComparer<T>;
    }
}
```

`Copy` and `Set` keep the order of .NET's `CopyTo` and `Fill`, source before destination; a
destination shorter than the source is illegal behavior. `FreeSpan` gives memory back to the
allocator that made it, which is the caller's to pass. An object that lasts is a `Handle<T>` of a
`Pool<T>` ([Std.Collections](#stdcollections)), and a block is a span from `AllocSpan<T>` (D386).

`Sort` and `BinarySearch` are .NET's members of `MemoryExtensions` on spans. `Sort` sorts in
place, allocates nothing and is not stable, as .NET's is; a comparer that is a struct is called
directly, with no interface value. `BinarySearch` returns the index of a match, or the bitwise
complement of the index where the value would go, as .NET does.

### `Std.Heap`

```csharp
public struct PageAllocator : IAllocator { }
public struct CAllocator : IAllocator { }
public struct GeneralAllocator : IAllocator, IDisposable
{
    public GeneralAllocator();
    public GeneralAllocator(Span<byte> region);
    public void Dispose();
}
public interface IArena : IAllocator, IDisposable
{
    void Reset();
}
public static class Heap
{
    public static IAllocator C { get; }
    public static IAllocator Page { get; }
    public static IAllocator General { get; }
    public static IArena Arena(IAllocator backing);
}
public struct FixedBufferAllocator : IAllocator
{
    public FixedBufferAllocator(Span<byte> buffer);
    public void Reset();
}
public struct ArenaAllocator : IAllocator, IDisposable
{
    public ArenaAllocator(IAllocator backing);
    public void Reset();
    public void Dispose();
}
public struct DebugAllocator : IAllocator, IDisposable
{
    public DebugAllocator(IAllocator backing);
    public int LiveCount { get; }
    public int CheckLeaks();
    public void Dispose();
}
```

`PageAllocator` and `CAllocator` hold no state, so each value of them is the same allocator, and
`Heap.C` and `Heap.Page` are interface values over one static instance of each, valid for the
whole program and safe to share between threads, as C's allocator and the OS are.

An arena (`ArenaAllocator`, `Heap.Arena`, `VirtualArenaAllocator`) and a `FixedBufferAllocator`
may be shared between threads for `Alloc`, `Resize` and `Free`: the top of the current block moves
by an atomic compare and swap, taking a new block or committing more pages happens under a lock of
the allocator's own, and `Resize` and `Free` do what they do on one thread. `Reset` and `Dispose` while another thread uses the allocator are
illegal behavior. Threads that share one contend on its top, so work that allocates on many
threads at once, as the jobs of a frame do, keeps one per thread or per worker and resets each
when the work ends (D350).

`Heap.Arena(backing)` is an arena whose state lives at the start of the first block
it takes from `backing`, so the `IArena` it returns points to memory that never moves and needs no
variable to anchor it: `using IArena memory = Heap.Arena(Heap.C);` is a whole arena, and `memory`
is passed wherever an `IAllocator` is asked for. Its `Dispose` gives every block, the first
included, back to `backing`; it panics with `out of memory` when `backing` has none for the first
block. `FixedBufferAllocator` and `ArenaAllocator` free nothing until `Reset` or `Dispose`, which
free everything at once. `Heap.General` is an interface value over one static
`GeneralAllocator` taking its pages from the OS, the allocator the std recommends when nothing
asks for another ([below](#general-allocator)); `Heap.C` is for memory that C allocates or
frees. `DebugAllocator` is [below](#debug-allocator), and `VirtualArenaAllocator`
[below](#virtual-arena).

`PageAllocator` maps whole pages of the size the OS reports at run time (`sysconf(_SC_PAGESIZE)`,
`GetSystemInfo`), never an assumed one. An alignment up to that size, or up to the allocation
granularity on Windows, comes from the mapping itself. A larger one maps `size + alignment` bytes
and keeps the aligned part: on POSIX it unmaps the head and the tail, and on Windows it reserves the
whole range, commits the aligned part, and `Free` releases the reservation from the base
`VirtualQuery` gives. Only an OS that refuses the mapping is `AllocError.OutOfMemory`.

### `Std.Testing`

```csharp
public static class Testing
{
    public static IAllocator Allocator { get; }
    public static Result CheckAllocationFailures(Func<IAllocator, Result> test);
}

public struct FailingAllocator : IAllocator
{
    public FailingAllocator(IAllocator backing, int failAfter);
    public int Allocations { get; }
}

public struct TempDir : IDisposable
{
    public static Result<TempDir> Create();
    public string Path { get; }
    public void Dispose();
}

public enum AssertError { Failed }

public static class Assert
{
    public static Result True(bool condition);
    public static Result False(bool condition);
    public static Result Equal<T>(T expected, T actual);
    public static Result NotEqual<T>(T expected, T actual);
    public static Result Null<T>(T? value) where T : struct;
    public static Result<T> NotNull<T>(T? value) where T : struct;
    public static Result Error(Error expected, Result result);
    public static Result Error<T>(Error expected, Result<T> result);
    public static Result Error<T, E>(E expected, Result<T, E> result) where E : struct, Enum;
    public static Result Ok(Result result);
    public static Result<T> Ok<T>(Result<T> result);
    public static Result<T> Ok<T, E>(Result<T, E> result) where E : struct, Enum;
}
```

`Testing.Allocator` is an interface value over a `DebugAllocator` in page mode that the
generated `Main` makes before each test and disposes after it, whether the test passed or not; at
the end, `CheckLeaks()` reports each block the test leaked and fails the test. Outside a test it
panics with `Testing.Allocator outside a test`.

`FailingAllocator` passes `failAfter` allocations and resizes to its backing, growing or shrinking,
since an allocator may refuse either, and returns `AllocError.OutOfMemory` from then on;
`Allocations()` counts those it passed, and the call it failed keeps its frames. Its backing in a
test is `Testing.Allocator`, so a path that fails still has its leaks and misuse checked. A test
that allocates allocates through these two, never through an allocator of its own (D293).

`CheckAllocationFailures(test)` runs `test` once over a `FailingAllocator` that never fails, to
count its allocations and resizes, then once for each of them, failing that one, each run over a
`DebugAllocator` in page mode of its own. A run that returns `AllocError.OutOfMemory` must leave no
live block, and any misuse panics as in any test. It returns `AssertError.Failed`, writing the index
and the frames of the call it failed, when a run leaks, when a run succeeds although a call failed
(`allocation failure swallowed`), or when a run makes a different number of calls than the first
(`allocations differ between runs`); any other error of `test` is its result.
The failures are named `allocation failure swallowed`, `allocation failure leaked a block`, with
the leaked blocks reported as `leak:` lines, and `allocations differ between runs`; each is
followed by `: call <index>`, and the first two by `failed at:` and the frames of the failed call
in the format of a panic's stack. A run that never reaches the call it was to fail is the third.

A failed assertion writes `assertion failed: ` and the message of the table to standard error, its
values formatted by `Std.Fmt` with their default format, and returns `AssertError.Failed`; `Assert`
carries `[StackTraceHidden]`.

`TempDir.Create()` makes a new, empty directory with a unique name under the system's temporary
directory: `TMPDIR`, or `/tmp` without it, on POSIX, and `GetTempPathW` on Windows. `Path()` is its
absolute path, a view of a buffer inside the struct, so creating it allocates nothing; the view is
valid while that value lives, and a method rather than a field because `Create` returns the struct
by copy. `Dispose()` removes it with everything inside, and a test that returns without disposing it
leaves it behind.

| Assertion | Message |
|---|---|
| `True`, `False` | `expected true` or `expected false` |
| `Equal` | `expected <expected>, got <actual>` |
| `NotEqual` | `expected a value other than <expected>` |
| `Null` | `expected null, got <value>` |
| `NotNull` | `expected a value, got null` |
| `Error` | `expected error <expected>, got error <name>`, or `expected error <expected>, got ok` |
| `Ok` | `expected ok, got error <name>` |

### `Std.Collections`

```csharp
public struct List<T> : IDisposable
{
    public List(IAllocator allocator);
    public int Count { get; }
    public int Capacity { get; }
    public ref T this[int index];
    public Span<T> AsSpan();
    [AllocationPanic] public void Add(T item);
    [AllocationPanic] public void AddRange(ReadOnlySpan<T> items);
    [AllocationPanic] public void Insert(int index, T item);
    public Result<Void, CollectionError> AddWithinCapacity(T item);
    public int EnsureCapacity(int capacity);
    public Result<int, AllocError> TryEnsureCapacity(int capacity);
    public void TrimExcess();
    public bool Contains(T item);
    public int IndexOf(T item);
    public bool Remove(T item);
    public void RemoveAt(int index);
    public void RemoveRange(int index, int count);
    public void Clear();
    public Enumerator GetEnumerator();
    public void Dispose();

    public struct Enumerator
    {
        public bool MoveNext();
        public T Current { get; }
    }
}

public readonly struct KeyValuePair<TKey, TValue>
{
    public KeyValuePair(TKey key, TValue value);
    public TKey Key { get; }
    public TValue Value { get; }
}

public struct Dictionary<TKey, TValue, TComparer> : IDisposable
    where TComparer : IEqualityComparer<TKey>
{
    public Dictionary(IAllocator allocator, TComparer comparer);
    public int Count { get; }
    public TValue this[TKey key] { get; [AllocationPanic] set; }
    [AllocationPanic] public Result<Void, CollectionError> Add(TKey key, TValue value);
    [AllocationPanic] public bool TryAdd(TKey key, TValue value);
    [AllocationPanic] public ref TValue GetValueRefOrAddDefault(TKey key, out bool exists);
    public Result<Void, CollectionError> AddWithinCapacity(TKey key, TValue value);
    public int EnsureCapacity(int capacity);
    public Result<int, AllocError> TryEnsureCapacity(int capacity);
    public ref TValue GetValueRefOrNullRef(TKey key);
    public bool TryGetValue(TKey key, out TValue value);
    public TValue GetValueOrDefault(TKey key);
    public bool ContainsKey(TKey key);
    public bool Remove(TKey key);
    public bool Remove(TKey key, out TValue value);
    public void Clear();
    public Enumerator GetEnumerator();
    public void Dispose();

    public struct Enumerator
    {
        public bool MoveNext();
        public KeyValuePair<TKey, TValue> Current { get; }
    }
}

public struct HashSet<T, TComparer> : IDisposable where TComparer : IEqualityComparer<T>
{
    public HashSet(IAllocator allocator, TComparer comparer);
    public int Count { get; }
    [AllocationPanic] public bool Add(T item);
    public Result<bool, CollectionError> AddWithinCapacity(T item);
    public int EnsureCapacity(int capacity);
    public Result<int, AllocError> TryEnsureCapacity(int capacity);
    public bool Contains(T item);
    public bool Remove(T item);
    public void Clear();
    public Enumerator GetEnumerator();
    public void Dispose();

    public struct Enumerator
    {
        public bool MoveNext();
        public T Current { get; }
    }
}

public struct EventHandlers<TDelegate> : IDisposable where TDelegate : Delegate
{
    [AllocationPanic] public EventHandlers(IAllocator allocator);
    public static implicit operator TDelegate(EventHandlers<TDelegate> handlers);
    public void Dispose();
}
```

`Dictionary<TKey, TValue>` and `HashSet<T>` have the same members with `EqualityComparer<TKey>` or
`EqualityComparer<T>` as the comparer, and a constructor that takes only the allocator. These are
the members of the first version; the rest of .NET's follow by the rules above.

Growing doubles the capacity, starting at `4`, or takes the capacity asked for when it is larger;
when the allocator refuses, a member with `[AllocationPanic]` panics with `out of memory`.
`EnsureCapacity` returns the capacity it reached, as in .NET, and `TryEnsureCapacity` the same
or `OutOfMemory`, and `TrimExcess` shrinks through
`Resize` and keeps the memory when the allocator refuses. `AddWithinCapacity` never allocates: it is
`CapacityExceeded` when the collection is full, and on a `Dictionary` `DuplicateKey` when the key is
present, as `Add` is. `AsSpan()`, which .NET has as `CollectionsMarshal.AsSpan`, gives the items in
use and is valid until the next call that adds or removes.

The indexer of a `Dictionary` gives the value of a key, whose absence is illegal behavior, and
setting it inserts or replaces, as in .NET. `GetValueRefOrNullRef` and `GetValueRefOrAddDefault`
keep the names of .NET's `CollectionsMarshal`. A `Dictionary` and a
`HashSet` enumerate in the order of insertion, and `Remove` moves the last entry into the place of
the one it removes, so the order is the same on every run and every target. Adding, removing or
clearing while an enumerator is in use is illegal behavior, found in safe modes by a count the
enumerator compares; writing an item through a reference is not a change.

### `Std.Io`

```csharp
public interface IReader
{
    Result<int> Read(Span<byte> buffer);
    Result ReadExactly(Span<byte> buffer);
}

public interface IWriter
{
    Result Write(ReadOnlySpan<byte> buffer);
    Result Flush();
}

public struct BufferedReader<T> : IReader where T : IReader
{
    public T Inner;
    public BufferedReader(T inner, Span<byte> buffer);
    public Result<int> Read(Span<byte> buffer);
    public Result ReadExactly(Span<byte> buffer);
    public Result<string?> ReadLine();
}

public struct BufferedWriter<T> : IWriter where T : IWriter
{
    public T Inner;
    public BufferedWriter(T inner, Span<byte> buffer);
    public Result Write(ReadOnlySpan<byte> buffer);
    public Result Flush();
}

public static class Console
{
    public static void Write(ReadOnlySpan<byte> value);
    public static void Write(ref ConsoleHandler handler);
    public static void WriteLine();
    public static void WriteLine(ReadOnlySpan<byte> value);
    public static void WriteLine(ref ConsoleHandler handler);
    public static File OpenStandardInput();
    public static File OpenStandardOutput();
    public static File OpenStandardError();
}
```

`Read` returns the number of bytes read, `0` only at the end of the stream or for an empty buffer;
`ReadExactly`, a default method, reads until the buffer is full and fails with `EndOfStream` before
that. `Write` writes the whole buffer or fails, retrying short writes. The buffered types take their
buffer from the caller and allocate nothing. `ReadLine` gives the next line without its `\n` or
`\r\n`, as a `string` over the buffer that is valid until the next read, `null` at the end of the
stream, `StreamTooLong` when the buffer fills without a `\n` and `InvalidUtf8`, consuming the line,
for a line that is not UTF-8. A line is read with its terminator, so a buffer of `n` bytes reads
lines of at most `n - 1` bytes before `\n` and `n - 2` before `\r\n`, and a last line without
terminator that fills the buffer is `StreamTooLong` as well, since the reader cannot look past a
full buffer. After `StreamTooLong` the buffer still holds the start of the line, and `Read` gives
it, so the caller can skip the line or read it in pieces. A `BufferedWriter` writes its buffer only
when it is full or on `Flush`; it has no `Dispose`, since a write at the end of a scope could not
report its error.

`Console` writes each call to the standard output with one write after formatting into a stack
buffer, keeping no buffer between calls; `WriteLine` adds `\n` (D309). A write to a closed pipe ends the
program quietly, as a C program ends on `SIGPIPE`: on POSIX by raising `SIGPIPE` with its default
action, on Windows with exit code `1`; any other failure panics. Code that must handle the error
writes through `OpenStandardOutput()`, a `File` whose writes return `Result`. On POSIX the entry
point of an executable sets `SIGPIPE` to be ignored, so that a write to a closed pipe elsewhere is
`BrokenPipe` instead of a signal that ends the process.

### `Std.Fmt`

```csharp
public static class Fmt
{
    public static Result Write(
        IWriter writer, [InterpolatedStringHandlerArgument("writer")] ref WriterHandler handler);

    extension(string)
    {
        public static Result<string> Format(
            Span<byte> buffer,
            [InterpolatedStringHandlerArgument("buffer")] ref BufferHandler handler);
        public static string Format(
            IAllocator allocator,
            [InterpolatedStringHandlerArgument("allocator")] ref AllocatorHandler handler);
    }
}

public interface IFormattable
{
    Result Format(IWriter writer, ReadOnlySpan<byte> format);
    static abstract bool IsValidFormat(ReadOnlySpan<byte> format);
}

[InterpolatedStringHandler]
public struct WriterHandler
{
    public WriterHandler(int literalLength, int formattedCount, IWriter writer);
    public bool AppendLiteral(string value);
    public bool AppendFormatted<T>(T value);
    public bool AppendFormatted<T>(T value, [Comptime] ReadOnlySpan<byte> format);
    public bool AppendFormatted<T>(T value, int alignment);
    public bool AppendFormatted<T>(T value, int alignment, [Comptime] ReadOnlySpan<byte> format);
    public Result Finish();
}
```

`BufferHandler`, `AllocatorHandler`, `ConsoleHandler` and `DebugHandler` have the same members, with
the constructor `(int literalLength, int formattedCount, Span<byte> buffer)` for the first,
`(int literalLength, int formattedCount, IAllocator allocator)` for the second and
`(int literalLength, int formattedCount)` for the others, which write to the standard output and to
standard error; `StringBuilder.AppendInterpolatedStringHandler` is .NET's. Each formats into a stack
buffer and writes it to its destination when it is full. An `Append` method returns `false` once a
write has failed, so Roslyn skips the holes after it, and `Finish`, which `Fmt.Write` and the other
methods that take a handler call, writes what is left and returns the first error.

`string.Format(buffer, ...)` gives the text as a `string` over the start of `buffer`, or
`NoSpaceLeft` when it does not fit. `string.Format(allocator, ...)` allocates `literalLength` plus
16 bytes per hole, doubles the allocation when it is full, and resizes it to the length of the text
at the end, so the `string` is exactly the allocation and is freed by passing it to the same
allocator, as `allocator.Free(text)` ([language/memory.md](language/memory.md#allocators)); running
out of memory panics (D308), and so does an error a type that formats itself returns, since writing
into memory fails for no other reason. `string.Format(buffer, ...)` returns `Result<string>` and not
a single error set, since such a type passes on whatever error its `Format` returns.
Formatting itself is [below](#formatting).

### `Std.Fs`

```csharp
public enum FileMode { CreateNew = 1, Create, Open, OpenOrCreate, Truncate, Append }
public enum FileAccess { Read = 1, Write, ReadWrite }
public enum SeekOrigin { Begin, Current, End }
public enum FileKind { File, Directory, SymbolicLink, Other }

public struct FileStatus
{
    public FileKind Kind;
    public long Length;
    public long LastWriteTimeUnixNanoseconds;
}

public struct File : IReader, IWriter, IDisposable
{
    public nint Handle;
    public static Result<File, IoError> Open(string path, FileMode mode, FileAccess access);
    public static Result<File, IoError> OpenRead(string path);
    public static Result<File, IoError> Create(string path);
    public static bool Exists(string path);
    public static Result<Void, IoError> Delete(string path);
    public static Result<Void, IoError> Move(string sourceFileName, string destFileName);
    public static Result<Void, IoError> Copy(string sourceFileName, string destFileName);
    public static Result<FileStatus, IoError> GetStatus(string path);
    public static Result<Span<byte>, IoError> ReadAllBytes(IAllocator allocator, string path);
    public static Result<string, IoError> ReadAllText(IAllocator allocator, string path);
    public static Result<Void, IoError> WriteAllBytes(string path, ReadOnlySpan<byte> bytes);
    public static Result<Void, IoError> WriteAllText(string path, string contents);
    public Result<int> Read(Span<byte> buffer);
    public Result ReadExactly(Span<byte> buffer);
    public Result Write(ReadOnlySpan<byte> buffer);
    public Result Flush();
    public Result<long, IoError> Seek(long offset, SeekOrigin origin);
    public Result<long, IoError> Length();
    public Result<FileStatus, IoError> GetStatus();
    public void Dispose();
}

public struct DirectoryEntry
{
    public string Name;
    public FileKind Kind;
}

public static class Directory
{
    public static Result<Void, IoError> CreateDirectory(string path);
    public static Result<Void, IoError> Delete(string path, bool recursive);
    public static bool Exists(string path);
    public static Result<Enumerator, IoError> EnumerateFileSystemEntries(string path);
    public static Result<string, IoError> GetCurrentDirectory(IAllocator allocator);
    public static Result<Void, IoError> SetCurrentDirectory(string path);

    public struct Enumerator : IDisposable
    {
        public static Result<Enumerator, IoError> Open(string path);
        public Result<DirectoryEntry?, IoError> Next();
        public void Dispose();
    }
}

public static class Path
{
    public static string GetFileName(string path);
    public static string GetFileNameWithoutExtension(string path);
    public static string GetExtension(string path);
    public static string? GetDirectoryName(string path);
    public static bool IsPathRooted(string path);
    public static string Combine(
        IAllocator allocator, string path1, string path2);
}
```

`File` joins .NET's static `File` and the instance members of `FileStream`, and `Handle` is the file
descriptor or the Win32 `HANDLE`. A file is unbuffered: `Flush` does nothing and exists for
`IWriter`, and a `BufferedReader<File>` or `BufferedWriter<File>` buffers it. `Dispose` closes it
and drops the error of closing, as .NET does. `Delete` of a missing file succeeds and
`CreateDirectory` creates the missing parents and accepts an existing directory, as in .NET;
`Exists` is `false` on any error. `ReadAllText` fails with `InvalidUtf8` for bytes that are not
UTF-8, and leaves out a leading UTF-8 byte order mark, as .NET does: it reads the first bytes before
allocating, so the allocation holds the text alone. A UTF-16 or UTF-32 mark is not UTF-8 and fails,
where .NET decodes it, and `WriteAllText` writes no mark. `LastWriteTimeUnixNanoseconds` counts from
1970-01-01 UTC until `Std.Time` gives `DateTime`. `Open` refuses what .NET refuses with
`ArgumentException` as illegal behavior: `CreateNew`, `Create`, `Truncate` and `Append` without
write access, `Append` with read access, and a mode, access or origin outside its enum. `Seek` to a
position before the start of the file is `InvalidSeek`, and on a pipe or a terminal it is
`Unseekable` (on Windows, when `GetFileType` is not `FILE_TYPE_DISK`). A file opened with `Append`
writes each `Write` at the end the file has when the write happens, in one step with the other
processes that append to it (`O_APPEND`, and `FILE_APPEND_DATA` without `FILE_WRITE_DATA` on
Windows); a `Seek` of a file opened with `Append` to a position before its end is
`InvalidSeek`, as .NET refuses it, so the position a program sees is the one it writes at. `GetStatus(path)` and `Exists` follow symbolic links, as opening the path does:
they describe the target, and a link whose target is missing is `NotFound`, as opening it would be
(on Windows by opening the path without `FILE_FLAG_OPEN_REPARSE_POINT` and asking the handle). A
link itself is seen only as the `Kind` of a directory entry, which never follows it, so a recursive
`Delete` removes a link and not what it points to.

A path is copied with its terminator into a stack buffer of the platform's longest path, converted
to UTF-16 on Windows, so no call that takes one allocates; a longer path is `NameTooLong`, and one
that holds a NUL byte is `InvalidName`. Names that come from the OS are not validated, so they can
be passed back: on Windows UTF-16 converts to UTF-8 with a lone surrogate written as its three
bytes, which converts back to the same unit. The `Path` members find components without allocating
and give views of their argument; `\` and `/` both separate on Windows. The enumerator skips `.` and
`..`, gives its entries in the order of the OS, and an entry's `Name` is the bare name, valid until
the next `Next`, where .NET allocates a full path. Reading a directory can fail midway, so `Next`
returns a result, the entry or `null` at the end, as `ReadLine` does, and the walk is
`while (entries.Next().Try() is { } entry)`; it is not a `foreach` enumerator, which would drop the
error, so it has no `MoveNext` and no `Current`.

### `Std.Process`

```csharp
public struct ProcessStartInfo
{
    public string FileName;
    public string? WorkingDirectory;
    public bool RedirectStandardInput;
    public bool RedirectStandardOutput;
    public bool RedirectStandardError;
}

public struct Process : IDisposable
{
    public File StandardInput;
    public File StandardOutput;
    public File StandardError;
    public static ReadOnlySpan<string> Args();
    public static void Exit(int code);
    public static int Run(Func<Result> main);
    public static int Run(Func<Result<int>> main);
    public static Result<Process, IoError> Start(
        IAllocator allocator, in ProcessStartInfo startInfo, ReadOnlySpan<string> arguments);
    public int Id { get; }
    public Result<Void, IoError> WaitForExit();
    public int ExitCode { get; }
    public Result<Void, IoError> Kill();
    public void Dispose();
}

public static class Environment
{
    public static string? GetEnvironmentVariable(
        IAllocator allocator, string variable);
}
```

`Start` searches `FileName` in `PATH` when it holds no separator, as `execvp` and `CreateProcessW`
do, passes `arguments` after it as `argv` or as a command line quoted by the rules
`CommandLineToArgvW` reverses, and uses the allocator only for the duration of the call. A
redirected stream is a pipe in the matching field, and a stream that is not redirected is inherited
and its field is the default `File`. `ExitCode()` before `WaitForExit` has succeeded is illegal
behavior; a child ended by a signal has the exit code `128` plus the signal, as in .NET. `Dispose`
closes the pipes and the handle without waiting. `GetEnvironmentVariable` copies the value, `null`
when the variable is not set; there is no setter, since changing the environment of a running
process races with every thread that reads it, and a child gets its environment from its parent.

### `Std.Text`

```csharp
public static class Text
{
    public static Result<string, TextError> FromUtf8(ReadOnlySpan<byte> bytes);

    extension(string value)
    {
        public (string Before, string After)? SplitOnce(string separator);
        public StringSplitEnumerator Split(
            string separator, StringSplitOptions options = StringSplitOptions.None);
        public int Split(
            string separator, Span<string> parts,
            StringSplitOptions options = StringSplitOptions.None);
        public StringLineEnumerator EnumerateLines();
        public bool EqualsIgnoreCase(string other);
        public string ToUpper(IAllocator allocator);
        public string ToLower(IAllocator allocator);
        public static string Concat(
            IAllocator allocator, params ReadOnlySpan<string> values);
    }

    extension<T>(T) where T : INumber<T>
    {
        [CompileErrorAtCaller] public static Result<T, TextError> Parse(string s);
    }

    extension(bool)
    {
        public static Result<bool, TextError> Parse(string value);
    }

    extension<T>(T) where T : IBinaryInteger<T>
    {
        [CompileErrorAtCaller] public static Result<T, TextError> Parse(
            string s, NumberStyles style);
    }

    extension(string)
    {
        public static int CompareOrdinal(string a, string b);
    }

    extension(Rune)
    {
        public static bool IsDigit(Rune value);
        public static bool IsLetter(Rune value);
        public static bool IsLetterOrDigit(Rune value);
        public static bool IsWhiteSpace(Rune value);
    }
}

[Flags]
public enum NumberStyles
{
    None = 0,
    AllowLeadingWhite = 1,
    AllowTrailingWhite = 2,
    AllowLeadingSign = 4,
    Integer = AllowLeadingWhite | AllowTrailingWhite | AllowLeadingSign,
    AllowHexSpecifier = 512,
    HexNumber = AllowLeadingWhite | AllowTrailingWhite | AllowHexSpecifier,
}

public enum StringSplitOptions { None = 0, RemoveEmptyEntries = 1, TrimEntries = 2 }

public struct StringSplitEnumerator
{
    public StringSplitEnumerator GetEnumerator();
    public bool MoveNext();
    public string Current { get; }
}

public struct StringBuilder : IWriter, IDisposable
{
    public StringBuilder(IAllocator allocator);
    public int Length { get; }
    public int Capacity { get; }
    public string AsString();
    public int EnsureCapacity(int capacity);
    public Result<int, AllocError> TryEnsureCapacity(int capacity);
    [AllocationPanic] public void Append(string value);
    [AllocationPanic] public void Append(Rune value);
    [AllocationPanic] public void Append(
        [InterpolatedStringHandlerArgument("")] ref AppendInterpolatedStringHandler handler);
    [AllocationPanic] public void AppendLine();
    [AllocationPanic] public void AppendLine(string value);
    [AllocationPanic] public void Insert(int index, string value);
    [AllocationPanic] public void Replace(string oldValue, string newValue);
    public void Remove(int startIndex, int length);
    public void Clear();
    public Result Write(ReadOnlySpan<byte> buffer);
    public Result Flush();
    public void Dispose();
}
```

`FromUtf8` gives a `string` over the same bytes, or `InvalidUtf8`. `SplitOnce` splits at the first
occurrence of `separator`, giving views on both sides, or `null` when it does not occur. `Split`
gives the parts as views, in order, through an enumerator `foreach` takes, where .NET allocates an
array; an empty `separator` gives the whole text as one part, and `options` keeps .NET's meaning.
`Split` into `parts` writes the parts as views into the span the caller gives and returns how many
it wrote; when there are more parts than room, the last element holds the rest of the text unsplit,
as .NET's split into a span of ranges does, which CΔ cannot use since a `Range` does not index a
`string` (D156). `EnumerateLines` gives each line as a view, ending at `\n`, `\r\n` or `\r` without
the ending, as .NET's `EnumerateLines` does, with no empty line after a final ending.
`EqualsIgnoreCase` compares rune by rune after the simple uppercase mapping of each, as .NET's
`OrdinalIgnoreCase` does; `Ascii.EqualsIgnoreCase` maps ASCII only. `ToUpper` and `ToLower` apply
the simple mappings of `UnicodeData.txt` except those of U+0130 and U+0131, which stay unchanged, as
.NET's `ToUpperInvariant` and `ToLowerInvariant` leave them, so `EqualsIgnoreCase` does not equate
`"ı"` with `"I"` nor `"İ"` with `"i"`; they allocate exactly the length of the result, which a
mapping can change in UTF-8. `EnumerateRunes()` is not an extension: the corelib declares it on
`string` ([language/types.md](language/types.md#text)).

`StringBuilder` follows the rules [above](#derived-from-net): its `Append` members return `void`,
since a struct cannot return a reference to itself, so the chained calls of .NET do not compile;
`AsString()` gives its text as a view, valid until the next change, in place of `ToString()`, which
rule 5 leaves to `Object`; formatting is `Append($"...")`, and the numeric overloads of .NET's
`Append` are left out for it. As an `IWriter` it takes the output of `Fmt.Write` and of any
formatter, and its `Write` returns `OutOfMemory` instead of panicking, since it already returns a
result. `AppendLine` appends `\n` on every target, as `Console.WriteLine` does. The interpolated
`Append` panics, in every mode and naming the error, when a formatter returns an error: the
builder's own writes fail only by running out of memory, which is the allocation panic, so any other
error is the formatter's; code whose formatters can fail writes through `Fmt.Write`, which returns
it.

`int.Parse(s)` and the parsers of the other numeric types are one generic static extension, since C#
lowers every static extension member to a method of its class and parsers that differ only in their
return type would collide there. `T` is chosen at comptime by its `TypeInfo`; a `T` that is not an
integer or float type is a `CompileError` at the call. The parsers parse as .NET's `Parse` with the
invariant culture and the default styles: for integers leading and trailing white space (U+0009 to
U+000D and U+0020) and a leading `+` or `-`; for floats also a decimal point, an exponent and `,` as
the thousands separator, and `Infinity`, `-Infinity` and `NaN` with ASCII case ignored. They return
`InvalidFormat` for any other text, the empty text included, and `Overflow` for an integer out of
its range; a float out of range is an infinity, as in .NET. `bool.Parse` accepts `True` and `False`,
ASCII case ignored, with white space around them. So every text the formatting writes without
specifier or with `D`, `Fn` and `En` parses back.

`Parse(s, style)` parses an integer type as .NET's `Parse(string, NumberStyles)` does with the
invariant culture. `NumberStyles` holds the members of .NET's with these values; the others,
binary, the decimal point, the exponent, the thousands separator and currency among them, wait for
the BCL parity arc, so a program that names one does not compile. With `AllowHexSpecifier` the
digits are hexadecimal of either case, with no `0x` prefix and no sign, and the bits fill the type
as in .NET, so `"FF"` is `-1` as an `sbyte`.

`string.CompareOrdinal` orders two texts as .NET's does, by their UTF-16 code units, computed from
the UTF-8 without converting it: bytes compare in code point order, except that a code point from
U+10000 sorts before one from U+E000 to U+FFFF, as its surrogates do in UTF-16. It returns a
negative number, zero or a positive number. `Rune.IsDigit`, `IsLetter`, `IsLetterOrDigit` and
`IsWhiteSpace` are .NET's members of `Rune`, over the general categories of `UnicodeData.txt` in
`lib/std/Unicode/`; white space is the separators `Zs`, `Zl` and `Zp` and the controls U+0009 to
U+000D and U+0085, as in .NET.

### `Std.Math`

```csharp
public static class Checked
{
    public static Result<T, MathError> Add<T>(T left, T right) where T : IBinaryInteger<T>;
    public static Result<T, MathError> Subtract<T>(T left, T right) where T : IBinaryInteger<T>;
    public static Result<T, MathError> Multiply<T>(T left, T right) where T : IBinaryInteger<T>;
    public static Result<T, MathError> Negate<T>(T value) where T : IBinaryInteger<T>;
    public static Result<TResult, MathError> Convert<TResult, T>(T value)
        where TResult : IBinaryInteger<TResult> where T : IBinaryInteger<T>;
}
```

Each gives the exact result or `Overflow` when it does not fit, through the compiler's overflow
builtins. Division keeps the panic of its operator, since dividing by zero is a defect, not an
outcome.

### `Std.Debug`

```csharp
public static class Debug
{
    public static void Print(ReadOnlySpan<byte> text);
    public static void Print(ref DebugHandler handler);
    [Conditional("DEBUG")] public static void Assert(bool condition);
    [Conditional("DEBUG")] public static void Assert(bool condition, string message);
}
```

`Print` writes to standard error with one write and drops its error, since it reports other
failures. `Assert` is `[Conditional("DEBUG")]`, as in .NET: in Debug a false
condition panics with `assertion failed`, followed by `: ` and the message when there is one, and in
any other mode the call and its arguments are removed. `Assert` carries
`[StackTraceHidden]`.

### `Std.C`

```csharp
public struct CString
{
    public ReadOnlySpan<byte> AsSpan();
    public void Free(IAllocator allocator);
    public static implicit operator CString(string constant);
    public static implicit operator string(CString value);
}

public static class CInterop
{
    public static ref int Errno();
    public static Span<TElement> Flexible<TStruct, TElement>(ref TStruct value, int length)
        where TStruct : unmanaged where TElement : unmanaged;

    extension(string value)
    {
        public CString ToCString(IAllocator allocator);
    }
}
```

A constant `string` converts to `CString` as it does to `byte*`, and a run-time one is `CD1032`.
A `CString` converts implicitly to `string`, a view of its bytes up to the NUL, with no copy.
`ToCString` copies the bytes and a terminator into memory from the allocator, and `Free` gives a
`CString` made so back to it. `Errno()` is the C `errno` of the calling thread as a reference, read
and written as in C. `Flexible` gives the `length` elements of the flexible array member of
`value`, which start at the first offset after the last field of `TStruct` aligned for `TElement`,
as C places them. It is CΔ over `TypeInfo`, which describes that member as the last of the `Fields`
([language/comptime.md](language/comptime.md#comptime-only-values)); a `TStruct` without one, or
with another element type, is `CompileError`.

### `Std.Crypto`

The SHA-2 of the table of [Later](#later), as .NET's `System.Security.Cryptography` names them, over
BearSSL, compiled with the std's own C (D349):

```csharp
public static class SHA256
{
    public const int HashSizeInBytes = 32;
    public static int HashData(ReadOnlySpan<byte> source, Span<byte> destination);
}
```

`SHA384` and `SHA512` have the same members with `HashSizeInBytes` of `48` and `64`. `HashData`
writes the digest to the start of `destination` and returns `HashSizeInBytes`; a `destination`
shorter than that is illegal behavior, as an index out of range is. Nothing allocates. An
incremental hash enters when a program needs one.

### `Std.Json`

The reading and writing of `System.Text.Json`, over yyjson, compiled with the std's own C as
BearSSL is. A document is read whole into memory from its
allocator; a mutable tree, as `JsonNode`, and reading into structs through `TypeInfo` enter when a
program needs them, and the ported compiler builds its messages with the writer.

```csharp
public struct JsonDocument : IDisposable
{
    public static Result<JsonDocument, JsonError> Parse(IAllocator allocator, ReadOnlySpan<byte> utf8Json);
    public JsonElement RootElement { get; }
    public void Dispose();
}

public readonly struct JsonElement
{
    public JsonValueKind ValueKind { get; }
    public JsonElement GetProperty(ReadOnlySpan<byte> propertyName);
    public bool TryGetProperty(ReadOnlySpan<byte> propertyName, out JsonElement value);
    public int GetArrayLength();
    public JsonElement this[int index] { get; }
    public ReadOnlySpan<byte> GetString();
    public bool GetBoolean();
    public Result<int, JsonError> GetInt32();
    public Result<long, JsonError> GetInt64();
    public Result<double, JsonError> GetDouble();
    public ArrayEnumerator EnumerateArray();
    public ObjectEnumerator EnumerateObject();
}

public ref struct JsonProperty
{
    public ReadOnlySpan<byte> Name;
    public JsonElement Value;
}

public enum JsonValueKind { Undefined, Object, Array, String, Number, True, False, Null }

public struct JsonWriterOptions
{
    public bool Indented;
}

public struct Utf8JsonWriter : IDisposable
{
    public Utf8JsonWriter(IAllocator allocator, JsonWriterOptions options = default);
    public ReadOnlySpan<byte> WrittenSpan { get; }
    public void Reset();
    public void WriteStartObject();
    public void WriteStartObject(ReadOnlySpan<byte> propertyName);
    public void WriteEndObject();
    public void WriteStartArray();
    public void WriteStartArray(ReadOnlySpan<byte> propertyName);
    public void WriteEndArray();
    public void WritePropertyName(ReadOnlySpan<byte> propertyName);
    public void WriteString(ReadOnlySpan<byte> propertyName, ReadOnlySpan<byte> value);
    public void WriteStringValue(ReadOnlySpan<byte> value);
    public void WriteNumber(ReadOnlySpan<byte> propertyName, long value);
    public void WriteNumber(ReadOnlySpan<byte> propertyName, double value);
    public void WriteNumberValue(long value);
    public void WriteNumberValue(double value);
    public void WriteBoolean(ReadOnlySpan<byte> propertyName, bool value);
    public void WriteBooleanValue(bool value);
    public void WriteNull(ReadOnlySpan<byte> propertyName);
    public void WriteNullValue();
    public void Dispose();
}
```

`ArrayEnumerator` and `ObjectEnumerator` are nested in `JsonElement`, their `Current` a `JsonElement`
and a `JsonProperty`. A `JsonElement` and every span it gives point into its document and are valid
until the document is disposed. Text is UTF-8 with its escapes decoded, as yyjson leaves it in the
document. Malformed JSON is `InvalidJson` and a number that does not fit is `Overflow`. Asking an
element of another kind than it is, `GetProperty` of a name it lacks, and an index out of range are
illegal behavior, as .NET's `InvalidOperationException` and `KeyNotFoundException` are mistakes of
the caller. The writer is CΔ: it writes into memory from its allocator, its writes carry
`[AllocationPanic]`, `WrittenSpan` is what it has written, and a write that breaks the structure, as
an end without its start or a value where a name is due, is illegal behavior. Strings are escaped as
.NET's default encoder escapes them, and `Indented` writes two spaces per level and `\n` between
lines.

### The baseline

The public surface of the std and of the corelib is listed in `lib/std/PublicApi.txt` and
`lib/corelib/PublicApi.txt`: one line per public type and member in C# declaration syntax, sorted
ordinally. A test compares each with what the compilation declares, as golden files are compared, so
every change to the surface shows in the diff of the file and is reviewed as design.

## First version

The first version holds what the samples and the compiler of M10 need: the modules above except
`Std.Linq`, `Std.Time`, `Std.Random`, `Std.Threading` and `Std.NativeLibrary`, and without
`VirtualArenaAllocator`, `Queue<T>`, `Stack<T>`, `Pool<T>` and `Testing.Executable`. `IAllocator` is in the corelib
([language/memory.md](language/memory.md#allocators)), so `Std.Mem` adds only its helpers. The rest
follow in the BCL parity arc ([roadmap.md](roadmap.md#bcl-parity)).

## The MVP subset

The MVP ([roadmap.md](roadmap.md#mvp)) ships only what needs no generics of its own, no interfaces
and no formatting:

| Member | Signature |
|---|---|
| `Std.C.CString` | `struct CString { public ReadOnlySpan<byte> AsSpan(); }`, the bytes before the NUL |
| `Std.Process.Args` | `static ReadOnlySpan<CString> Args()`, `argv` as stored by the entry point; from M4 it returns `ReadOnlySpan<string>` |
| `Std.Process.Exit` | `static void Exit(int code)`, never returns |
| `Std.Debug.Print` | `static void Print(ReadOnlySpan<byte> text)`, to standard error |
| `Std.Mem.Eql` | `static bool Eql(ReadOnlySpan<byte> a, ReadOnlySpan<byte> b)` |
| `Std.Mem.Copy` | `static void Copy(Span<byte> destination, ReadOnlySpan<byte> source)`, lengths must be equal |
| `Std.Mem.Set` | `static void Set(Span<byte> destination, byte value)` |

Pointer types cannot be type arguments in C#, which is why `Args` returns `CString` values. Each
of these becomes generic or gains overloads in the first version without changing its behavior on
bytes.

Freestanding builds get `Std.Mem`, `FixedBufferAllocator` of `Std.Heap`, `Std.Collections`,
`Std.Text`, `Std.Fmt`, `Std.Math` and `Std.Testing` (without `Executable` and `TempDir`); modules
that need an OS fail to compile with `CompileError` when used.

## Formatting

```csharp
Console.Write($"{name}: {count} items, {ratio:F2}\n").Try();
```

`Console.Write` takes a handler type of `Std.Fmt`. Roslyn lowers the interpolation into
`AppendLiteral` and `AppendFormatted<T>(T value, ReadOnlySpan<byte> format)` calls on the handler,
which writes into a fixed stack buffer and flushes to the writer: no allocation.
`AppendFormatted<T>` dispatches on the `TypeInfo` of `T` at comptime, and so does every value it
reaches inside another, a field or the member of a union: a type that implements `IFormattable`
formats itself, found with `type.Implements(typeof(IFormattable))` and called through
`type.Implementation(typeof(IFormattable))`
([language/comptime.md](language/comptime.md#comptime-only-values)), and every other kind writes the
text of the table below.

The format of an interpolation hole is always literal, so the `format` parameter of
`AppendFormatted<T>` is `[Comptime]` (D022): a specifier `T` does not accept is `CD4004` at the
hole, since `AppendFormatted<T>` and the std functions it reaches carry `[CompileErrorAtCaller]`,
and the specifier is parsed by comptime, never at run time. For a `T` that implements
`IFormattable`, comptime runs its `IsValidFormat(format)`, and `false` is that `CD4004`. A value
written inside a struct, a tuple, a union, an optional or a span is written without specifier, so
its formatter receives the empty span.

| Value | Without specifier | Specifiers |
|---|---|---|
| integers, `nint`, `nuint` | decimal, `-` for a negative | `D` and `Dn` (at least `n` digits), `X`, `x`, `Xn`, `xn` (hexadecimal), `B`, `Bn` (binary) |
| `float`, `double`, `Half` | the shortest decimal that parses back to the same value, below | `Fn` (`n` digits after the point), `En`, `en` (scientific, `n` digits after the point) |
| `bool` | `True`, `False`, as .NET writes them | |
| `string`, a span of `byte`, a `char`, a `Rune` | the text itself, without quotes | |
| enums | the member name, or the number when no member matches; a `[Flags]` enum the names of its set members in declaration order joined by `, `, or the number when bits remain | `D` |
| a record struct | `Name { Member = value, ... }` with the type's `Name` and its public fields and properties in declaration order, as C# writes a record; `Name { }` without any | |
| a struct, record or not, that overrides `ToString()` | what it returns | |
| another struct | the full name of its type, as C# writes a struct that does not override `ToString` | |
| a tuple | `(value, ...)`, as .NET writes a `ValueTuple` | |
| a `[Union]` value | the text of the struct it holds, or nothing when it holds none | |
| an optional | the text of its value, or nothing when it is absent, as .NET writes a null `Nullable<T>` | |
| a span of another element, an inline array, a fixed buffer | `[value, ...]`, the elements as a collection expression lists them, `[]` when empty | |
| a `Result`, an error, an interface value, a delegate, a closure, a function pointer | `CD4004`: a result is handled before it is written, an error by its `Name`, and a value with identity has no text | |

A float without specifier is written as .NET's invariant culture writes it: the shortest digits that
parse back to the same value, in positional notation when the decimal exponent of its first digit is
at least `-4` and below `17` for `double`, `9` for `float` and `5` for `Half`, the most digits each
round trip needs, and otherwise in scientific notation as `1.5E+17` or `1E-05`, with a sign and at least two exponent digits; zero is
`0`, negative zero `-0`, and the others are `Infinity`, `-Infinity` and `NaN`.

An alignment `{value,n}` pads with spaces to `n` characters, on the left when `n` is positive and on
the right when it is negative. `Fn` and `En` round the exact binary value to `n` digits, ties away
from zero, as .NET does. The numeric parsers of `Std.Text` accept what these specifiers write, and
parsing a float rounds correctly to the nearest value, ties to even.

A formatter is any type that implements `IFormattable`: it writes text to `writer` with the `format`
of the hole, the empty span when the hole has none, usually through `Fmt.Write(writer, $"...")`, and
it is called through the constant delegate of its method, never through an interface value. A data
type may be its own formatter, which replaces its formatting field by field everywhere. Any other
text is a separate formatter that holds the value, which gives one value several texts and formats a
type its package does not own:

```csharp
public readonly struct Vec3Csv(Vec3 value) : IFormattable
{
    public Result Format(IWriter writer, ReadOnlySpan<byte> format) =>
        Fmt.Write(writer, $"{value.X} {value.Y} {value.Z}");

    public static bool IsValidFormat(ReadOnlySpan<byte> format) => format.Length == 0;
}

Console.WriteLine($"{new Vec3Csv(position)}");
```

With an alignment, the handler first calls `Format` with a writer that only counts the bytes, pads
by that count, and calls it again, so `Format` must write the same bytes both times; an alignment
counts bytes for a formatter, since only it knows its text.

### Hashing

Hashing of `Dictionary` and `HashSet` without an `IEqualityComparer<T>` is
`EqualityComparer<T>.Default.GetHashCode`, fixed and never seeded, so a table built at comptime
stays valid at run time. It computes a 64-bit value `h(v)`, with every operation modulo 2^64, and
returns `(int)(uint)(h ^ (h >> 32))`:

| Value | `h(v)` |
|---|---|
| `string`, a span of `byte` | FNV-1a over the bytes: start at `0xcbf29ce484222325`, and for each byte xor it in and multiply by `0x100000001b3` |
| `bool`, an integer up to 64 bits, `char`, `Rune`, an enum, a pointer, a function pointer | `mix` of its bits zero-extended to 64: the underlying value of an enum, the address of a pointer |
| `Half`, `float`, `double` | `mix` of its bits zero-extended to 64, with `-0.0` taken as `0.0` |
| `Int128`, `UInt128` | `combine` of the low and then the high 64 bits |
| another span | `combine` of the address and the length |
| an interface value, a delegate, a closure | `combine` of the address of the target and then of the function or table |
| an optional | `combine(0)` when absent, `combine(1, h(value))` when present |
| a `[Union]` value | `combine(0)` when it holds no member (D364), else `combine` of its tag, from 1 in declaration order, and `h(value)` |
| a struct that overrides `GetHashCode()` | the `int` it returns, zero-extended from its 32 bits |
| another struct, a tuple, an inline array, a fixed buffer | `combine` of `h` of each field in declaration order, or of each element |

`mix(x)` is
`x ^= x >> 33; x *= 0xff51afd7ed558ccd; x ^= x >> 33; x *= 0xc4ceb9fe1a85ec53; x ^= x >> 33`.
`combine(p1, ..., pn)` starts at `0xcbf29ce484222325` and takes each part in order as
`h = mix(h ^ p)`, so a struct without fields hashes to the start value. Keys are equal by the std's
[equality](#equality), never by their bytes, so padding does not count; a `NaN` key is never found
again, as in .NET. Addresses differ between comptime and run time, so a table built at comptime
holds no key that hashes one. The hash does not resist chosen collisions; a table filled from
untrusted keys takes a seeded `IEqualityComparer<T>`.

The Unicode tables of `Std.Text` (general category, case mapping, display width) are
`static readonly` data that comptime computes from the Unicode data files in `lib/std/Unicode/`,
`UnicodeData.txt` and `EastAsianWidth.txt` of the Unicode version of the .NET the frontend targets,
kept with the Unicode license file, read with `Embed`, under a raised `[ComptimeQuota]` (D022).

### General allocator

`GeneralAllocator` is the general purpose allocator of the std, written in CΔ, with the same
behavior on every target. It takes memory in segments of 4 MiB aligned to their size, from the OS
(`mmap`, `VirtualAlloc`) or, with `GeneralAllocator(region)`, from a region the program gives, which
is how it runs on a freestanding target.

- A segment holds pages of one kind: 64 KiB pages for blocks up to 8 KiB, 512 KiB pages for blocks
  up to 64 KiB, 4 MiB pages for blocks up to 1 MiB. A larger block has a segment of its own, sized
  to it.
- A page holds blocks of one size class. There are 8 classes of word steps up to 64 bytes, then
  four for each power of two, so a block wastes less than a fifth of its size. A block of up to
  64 KiB whose size is a multiple of the alignment asked for is aligned by its place in the page;
  a larger alignment takes the class above the size that leaves room for it.
- Each page keeps three lists of free blocks, their links stored in the blocks: `free`, from which
  `Alloc` takes; `local`, onto which `Free` puts; and `remote`, for blocks freed by another thread.
  `Alloc` pops `free`, and only when it is empty moves `local` and `remote` to it or looks for
  another page, so the common `Alloc` and `Free` are a pop and a push.
- A fresh page links its blocks lazily, at most 4 KiB of them at a time, so memory never used is
  never touched.
- `Free` finds the segment by masking the block's address, and the page by the block's offset in
  the segment. The span's length gives the size class, so a free of a different size is caught in
  safe builds, and a span larger than 1 MiB frees its own segment without a lookup.
- `Resize` keeps the block when the new size fits its class, and otherwise allocates, copies and
  frees. A segment of its own grows or shrinks in place where the OS allows.
- A page left with no live block is kept for a few slow paths, in case the program allocates again,
  and then given back: its memory is released to the OS (`madvise`, `MEM_RESET`) and its range kept
  for the next page. A segment with no page in use is returned, except one kept for reuse.
- All state is in the `GeneralAllocator` value, its heap: one queue of pages per class and a table
  from small sizes to a page with free blocks. Each page and segment names the heap that owns it.

A `GeneralAllocator` value is one heap, and sharing it between threads is illegal behavior.
`Heap.General` is shared by every thread, also by threads the program did not start, such as
those of a host that calls a CΔ library: a thread gets a heap of its own at its first `Alloc`,
held in a `[ThreadStatic]` slot; a `Free` from another thread pushes the block onto the page's
`remote` list by an atomic operation, which the owning heap moves to `free` on its slow path; and
when a thread ends, through the OS's callback at thread exit, its heap's segments are abandoned and
taken over by the next heap that needs one, their `remote` lists included. Without libc there is
no thread-local storage and `Heap.General` is one heap. The layout above does not change (D350).
`Dispose` returns every segment to its source.

### Debug allocator

`DebugAllocator` finds the misuses of memory a program makes through it, and turns each into a
panic at the instruction that makes it, or, in the cheap mode, at the call that finds it.

```csharp
public struct DebugAllocator : IAllocator, IDisposable
{
    public const int Frames = 8;
    public DebugAllocator(IAllocator backing);
    public static DebugAllocator Pages();
    public int LiveCount { get; }
    public nuint LiveBytes();
    public nuint PeakBytes();
    public int CheckLeaks();
    public void Dispose();
}
```

Every block has a header that holds a mark only this allocator writes, the size asked for, the
state of the block, live or freed, and two sets of up to `Frames` return addresses captured with
`StackTrace.Capture` ([language/errors.md](language/errors.md#stack-traces)): those of the `Alloc`
that made it and those of the `Free` that freed it, none where stack traces are off. Both modes
fill a block with `0xAA` when it is allocated and with `0xDD` when it is freed, and never hand a
freed block's address out again before `Dispose`.

- **Cheap mode**, `new DebugAllocator(backing)`: the header sits ahead of the block, with a guard
  zone of 16 bytes filled with `0xFD` on each side, all taken from the backing allocator. A freed
  block stays in quarantine; a write into a guard zone or into a freed block is found at the next
  `Free` of that block or at `Dispose`, and a read after free reads `0xDD`.
- **Page mode**, `DebugAllocator.Pages()`: each block gets pages of its own from the OS, laid out
  so the block ends where a page with no access begins; the bytes alignment leaves between the
  block's end and that page, and the 16 bytes before the block, are a guard zone as in cheap mode.
  The header lives in a page apart. `Free` takes away all access to the block's pages until
  `Dispose`. A read or a write past the end, or after free, faults at its instruction, and the
  runtime turns the fault into this allocator's panic
  ([language/errors.md](language/errors.md#access-faults)). It costs at least two pages a block,
  and the address space of every freed block until `Dispose`.

| Call | What it does and checks |
|---|---|
| `Alloc` | fills the block with `0xAA`, the fill of uninitialized memory |
| `Resize` | allocates anew, copies, and frees the old block as `Free` does, so a resized block always moves and a pointer kept to the old one is a use after free |
| `Free` | panics with `free of memory this allocator did not give` when the header has no mark, `double free` when the block is already freed, `free of a different size` when the span's length is not the size asked for, and `write before the start of a block` or `write past the end of a block` when a guard zone changed; then fills the block with `0xDD`, records the frames of the call, and keeps the block, freed, until `Dispose` |
| `LiveCount()`, `LiveBytes()`, `PeakBytes()` | the live blocks, the bytes they hold, and the most bytes live at once |
| `CheckLeaks()` | for each live block, writes `leak: <size> bytes` with the frames of its `Alloc`; returns the number of live blocks |
| `Dispose` | checks the guard zones of every block and the `0xDD` of every freed block, reporting each change it finds, then panics if it found one; gives every block back |

A page mode fault on a freed block panics with `use after free`, one past the end of a block with
`access past the end of a block`. Every report gives the frames that tell the story, each block in
the format of a panic's stack ([compiler/backend-c.md](compiler/backend-c.md#output-of-a-panic)) so
`cdc run` and `cdc test` resolve them to lines, after a line that names it:

| Report | Frames, in order |
|---|---|
| `double free` | `allocated at`, `first freed at`, then the panic's own, the second free |
| `free of a different size` | `allocated at`, then the panic's own; the message gives both sizes |
| `use after free`, `write after free` | `allocated at`, `freed at`, then the panic's own, the access where page mode caught it |
| `access past the end of a block`, `write before the start of a block`, `write past the end of a block` | `allocated at`, then the panic's own |
| `leak: <size> bytes` | `allocated at` |

The allocator holds no state outside its fields. Each of its operations holds a lock of its own, so
one `DebugAllocator`, `Testing.Allocator` included, may be shared between threads, and its counts
and leak check cover every thread that used it (D350).

### Virtual arena

`VirtualArenaAllocator` reserves a range of address space once and commits pages as its top
grows (D174). Memory is never moved, so pointers into it stay valid, and nothing is mapped until
it is used, so a reservation of gigabytes costs nothing.

| Member | Behavior |
|---|---|
| `static Result<VirtualArenaAllocator> Reserve(nuint bytes)` | reserves `bytes` rounded up to the page size (`mmap` with `PROT_NONE`, `VirtualAlloc` with `MEM_RESERVE`); failure is `AllocError.OutOfMemory` |
| `IAllocator` allocation | bumps the top by the aligned size, committing the pages it crosses (`mprotect`, `VirtualAlloc` with `MEM_COMMIT`); past the reservation or a failed commit is `AllocError.OutOfMemory` |
| `IAllocator` resize | grows or shrinks the most recent allocation in place; another allocation is moved by copy, as in `ArenaAllocator` |
| `IAllocator` free | moves the top back when it frees the most recent allocation, otherwise nothing |
| `VirtualArenaMark Mark()`, `Release(VirtualArenaMark mark)` | saves the top and moves it back to a saved one, freeing everything allocated since, in one store |
| `Reset()` | `Release` to the start; pages stay committed |
| `Trim()` | decommits the pages above the top (`madvise` with `MADV_DONTNEED`, `VirtualFree` with `MEM_DECOMMIT`) |
| `Dispose()` | releases the reservation |

It exists where `PageAllocator` does, except `wasm32-wasi-musl`, which has no address space to
reserve. `Mark` and `Release` with `Defer` give memory freed at the end of a scope; one arena per
growing buffer gives a buffer that grows without copying.

## Concurrency

The model is in [language/concurrency.md](language/concurrency.md). Its modules follow D152 in
order: the primitives, then the `IIo` backends that need no compiler work, then `EventedIo`.

| Module | Contents | Built on |
|---|---|---|
| `Std.Threading` | the primitives of the table above; `Mutex.EnterScope()` and the other locks give a scope struct released by `Dispose` | pthreads and Win32 threads; futex on Linux, `WaitOnAddress` on Windows, `__ulock` on macOS for waiting |
| `Std.Io` | `IIo`, `BlockingIo`, `ThreadedIo`, then `EventedIo`; the file, network and time operations of the std take an `IIo` | the OS; io_uring on Linux, IOCP on Windows, kqueue on macOS and FreeBSD for `EventedIo` |
| `Std.Threading.Tasks` | `Task<T>`, `Task.Run`, `RunConcurrent`, `Spawn`, `Wait`, `WhenAll`, `WhenAny`, `Parallel.For`, `Parallel.ForEach`, `Parallel.Invoke`, `ThreadPool` (work stealing, the number of workers given at construction), `Timer` | itself |
| `Std.Threading.Channels` | `Channel<T>` bounded and unbounded, `Channel.Select` | itself |
| `Std.Collections.Concurrent` | `ConcurrentQueue<T>` (many producers and consumers), `ConcurrentStack<T>`, `ConcurrentDictionary<TKey, TValue>`, `ObjectPool<T>` | itself |

The work-stealing deques, channels and lock-free queues are written in CΔ: they are small, known
algorithms that a C library would only wrap. The context switch of `EventedIo` is minicoro, which
takes an allocator per coroutine; its stacks come from reservations of address space as
[language/concurrency.md](language/concurrency.md#evented-stacks) describes. libuv does not
qualify, because its allocator hook is global to the process.

## Later

Automatic memory management is not part of the language or the std (D142). The std's answer to
"I do not want to free each object" is `ArenaAllocator` for memory freed together and `Pool<T>`
with handles for graphs and cycles; a shared owner that is truly needed is reference counted by
hand. A conservative collector may exist as a package outside the std, as an `IAllocator` over a
C library.

Flat data: `Std.Mem.Rel<T>`, a 32-bit byte offset into a buffer resolved with a bounds check, so a
structure of nodes and their links is one copyable, position independent block that is written or
read with one copy; and a reader that checks such a block from untrusted bytes through `TypeInfo`
before handing it out.

Checked views as `ref struct` types (a scoped span over stack or arena memory), and the memory lints
of [language/memory.md](language/memory.md#lifetimes), rules of the compiler a project turns on.

Projected modules that close the largest BCL gaps, each over a library that meets the criteria
above:

| Module | Contents | Built on |
|---|---|---|
| `Std.Json` | reading into a document, writing, and reading into structs through `TypeInfo` | yyjson, with its per-document allocator |
| `Std.Compress` | deflate, gzip and zlib streams; zstd | zlib (`zalloc` and `zfree` per stream), zstd (custom memory per context) |
| `Std.Hash` | xxHash, CRC-32 | xxHash (one-shot and caller-owned states), zlib |
| `Std.Crypto` | SHA-2, BLAKE2b, HMAC, ChaCha20-Poly1305, X25519, Ed25519, secure random from the OS | BearSSL and Monocypher, neither of which allocates |
| `Std.Net` | sockets, addresses, name resolution; TLS client and server | POSIX sockets and Winsock; BearSSL |
| `Std.Regex` | compiled patterns, matching and captures | PCRE2, with a general context per pattern carrying its allocator |
| `Std.Xml` | a reader of elements, attributes, text and comments, with the predefined entities and no DTD | Expat, with a memory suite per parser |
| `Std.Net.Http` | an HTTP/1.1 client: `GET` with redirects, chunked and gzip bodies, over TLS | itself, over `Std.Net` and `Std.Compress`, with the trust anchors of the system |

`Std.Build` for build steps in CΔ and SIMD vectors are CΔ. Each library is a
[source reference](language/modules-build.md#source-references) of the std, whose content the SDK
carries (D370). A module enters the std when a real
program needs it, in the order of the table unless a program asks otherwise; a library is
replaced only by a decision. The compiler ported in M10 is the first such program: its
`Toolchain`, `Driver` and `Cli` read JSON, hash with SHA-256, download packages over HTTPS, open
their zip archives and read project files, so `Std.Json`, `Std.Compress` with the reading of zip
archives, the SHA-2 of `Std.Crypto`, `Std.Net` with its TLS client, `Std.Net.Http` and `Std.Xml`
enter the std in M10, before those projects are ported (D344).

Asset files as declarations: a [compilation hook](language/comptime.md#compilation-hooks) of the std
that turns the files a project marks as assets into a static class with a member per file, its path
or its `Embed` contents, under a name derived from the file name.
