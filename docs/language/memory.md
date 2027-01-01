# Memory

## Where memory comes from

| Storage | How | Lifetime |
|---|---|---|
| Static | `static` fields, `static readonly` arrays, literals | the whole program |
| Thread-local | `[ThreadStatic] static` fields | the thread |
| Stack | locals, `stackalloc`, `new T[n]` converted to a span, collection expressions targeting spans | the enclosing function |
| Allocator | an `IAllocator` passed explicitly | until freed through the same allocator |

There is no other source. The language never allocates on its own: no construct, intrinsic or
conversion allocates, and a function of the std that allocates takes an `IAllocator` parameter.

Running out of memory panics (D308), and a member of the std whose purpose is to allocate or to
reserve has a `Try` twin that returns it as a `Result` instead. The panic goes through the program's
`[PanicHandler]`, which on bare metal can reset or log and on wasm can tell the host before the
trap. Code that must not panic reserves with `TryEnsureCapacity` and stays within it, and
`AllocationPanics`, a property of the program, turns the remaining risk into compile errors:

| `AllocationPanics` | Effect |
|---|---|
| `Allow` | a call carrying `[AllocationPanic]` panics when memory runs out |
| `Deny` | reaching such a method is `CD2011`; the fallible forms remain: `TryEnsureCapacity`, `AddWithinCapacity` and the allocator itself |

The value of the root package applies to all the code the program reaches, its dependencies and the
std included, after instantiation, so the guarantee covers the whole program. A method is reached
when it is called, made into a delegate or a function pointer, put in the table of an interface
value or of a `[Union]` interface, or exported. A call inside a method that itself carries
`[AllocationPanic]` is not reported, since reaching that method is, so user code passes the risk to
its callers by carrying the attribute too. The subset analyzer reports the direct calls of a package
whose own value is `Deny` as they are written.

## Allocators

`IAllocator` is the corelib interface every allocator implements, so that
`Builtin.ComptimeAllocator` can be one:

```csharp
public interface IAllocator
{
    Result<Span<byte>> Alloc(nuint size, nuint alignment);
    Result<Span<byte>> Resize(Span<byte> memory, nuint size, nuint alignment);
    void Free(ReadOnlySpan<byte> memory);
}
```

The std provides generic helpers on top (`AllocSpan<T>`, `FreeSpan<T>`, `Dupe<T>`)
and the allocators listed in [std.md](../std.md). An allocator is passed as an interface value
(`Interface<IAllocator>.Of(ref arena)`), so allocating code is not generic over it; code that wants
static dispatch takes a type parameter `TAlloc : IAllocator` instead.

An allocator reports failure as a `Result` error (`Std.AllocError.OutOfMemory`), never a panic;
the std's members decide whether it panics or returns (D308). An alignment
is a power of two; passing another to any allocator is illegal behavior.

`Free` takes a read-only span because giving memory back does not write it, so whatever the
allocation is seen as converts to it: a `Span<byte>`, and a `string` the allocator owns, freed with
`allocator.Free(text)`. The span must be exactly what `Alloc` or `Resize` gave, its start and its
length; any other span is illegal behavior. Every member of the std that returns allocated memory,
as a span or a `string`, returns exactly its allocation.

## Defer

```csharp
var file = File.OpenRead(path).Try();
Defer(() => file.Dispose());
```

- `Defer(() => body)` schedules `body` to run when the enclosing block exits: falling off its end,
  `break`, `continue`, `goto` out of it, `return`, or `Try` returning an error.
- Bodies run in reverse order of their `Defer` calls in that block, and a block's bodies run before
  those of the enclosing block.
- `ErrDefer` bodies take part in the same order and run only on an error exit
  ([errors.md](errors.md#errdefer)).
- A body cannot leave itself with `return`, `break`, `continue` or `goto`; C# lambda rules already
  forbid it. A body may not call `Try` (`CD3009`).
- A body sees variables as they are when it runs, not when `Defer` was called, which is what both
  the C# capture rules and deferred execution mean.
- A panic runs no body.

### `using`

`using var x = expr;` and `using (expr) { }` call `Dispose` at scope exit and are exactly
`Defer(() => x.Dispose())` placed after the declaration. They are kept because they are C# and add
no behavior. `Dispose` is called on the variable, not on a copy.

## Lifetimes

CΔ does not track lifetimes beyond what Roslyn already does for `ref`, `ref struct` and `scoped`,
plus two checks of obvious mistakes:

- returning `stackalloc` memory, a span over `new T[n]` or the address of a local (`CD2006`);
- a capturing lambda escaping its frame (`CD2002`,
  [generics-interfaces-delegates.md](generics-interfaces-delegates.md#lambdas-and-closures)).

Everything else (use after free, double free, dangling pointers into a freed buffer) is the
programmer's responsibility. CΔ promises no full memory safety; it offers help in three opt-in
layers (D146):

- **Checked views.** `ref struct` types of the std, such as a scoped span, get Roslyn's ref
  safety analysis: the compiler proves they never outlive the memory they view. Plain spans stay
  unchecked ordinary structs.
- **Lints.** Rules of the compiler, off by default and turned on per id, warn about likely mistakes
  inside a function: a use after `Free`, an allocation with no `Free` or `Defer` on some exit path,
  stack memory stored in a field or global. They are a heuristic, not a proof.
- **Run time.** `Std.Heap.DebugAllocator` reports leaks with where each block was allocated, and
  turns a double free, a free of foreign memory, an access past a block and a use after free into
  panics with where the block was allocated and freed; in page mode, the mode of every test, an
  access past the end or after free stops at its instruction
  ([../std.md](../std.md#debug-allocator)); a [handle](#handles) turns a use after free of its slot into a
  panic.

## Handles

A `Handle<T>` is a reference that outlives the function that took it: it can be kept in a field, a
list or the context of a delegate. It holds the address of a slot of a `Pool<T>` of the std and the
generation of that slot, 16 bytes on every target, and reaches the slot without the pool (D380). A
struct marked `[Handled]` is used through a handle as through its own value:

```csharp
[Handled]
public struct Enemy
{
    public int Health;
    public void TakeDamage(int amount) => Health -= amount;
}

using var enemies = new Pool<Enemy>(allocator);
Handle<Enemy> boss = enemies.Add(new Enemy { Health = 500 });

boss.Health -= 10;
boss.TakeDamage(10);
enemies.Remove(boss);
boss.Health -= 10;          // panic: stale handle
```

A compilation hook in the package of the struct declares on `Handle<T>` a property returning `ref`
for each public field and property, and a method for each public method; the compiler implements
them, so that every access checks the generation:

- A write through a member of a handle checks the generation when it writes, after its right side,
  so `boss.Health -= KillBoss()` panics if `KillBoss` removed the boss.
- A `ref` taken from a member of a handle is not assigned to a `ref` local, passed to a `ref` or
  `out` parameter, returned by a member that returns by `ref` or `ref readonly`, nor iterated into a
  `ref` loop variable (`CD2016`), since it would not be checked again. Passing it to an `in`
  parameter is accepted.
- A method called through a handle borrows the slot for the call; removing a borrowed slot, as a
  method that removes its own receiver, panics with `handle in use`.

`pool.Contains(handle)` asks whether a handle is still live. A live slot never has generation 0,
and a slot never moves: the pool grows by blocks, and a slot whose generation reaches its maximum
is retired. `Dispose` panics with `handle in use` when a slot is borrowed, as a method called
through a handle that disposes its own pool would leave it. After `Dispose`, on a target with virtual memory, the blocks are remapped to one shared
read-only page of zeros, so a handle that outlived its pool reads generation 0 and panics; on any
other target the blocks go to a cache that keeps their generations for later pools.

A lambda that captures a handle may be stored, as it captures one variable that is not written
after the capture ([generics-interfaces-delegates.md](generics-interfaces-delegates.md#lambdas-and-closures)).
A delegate of CΔ is a function pointer and a context of two words, and holds both words of the
handle in its context, so it never allocates.

## Uninitialized memory

C# requires definite assignment and zeroes `stackalloc`, `new` and `default`. To skip it:

| Need | CΔ |
|---|---|
| An uninitialized local | `Unsafe.SkipInit(out T x);` |
| Uninitialized `stackalloc` in a method | `[SkipLocalsInit]` on the method, struct or module |

Reading uninitialized memory is illegal behavior. In Debug, uninitialized memory is filled with
`0xAA` bytes so that reads show up.

## Build modes and illegal behavior

| Mode | Optimization | Safety checks | Debug info |
|---|---|---|---|
| `Debug` | none | all | full |
| `ReleaseSafe` | speed | all | full |
| `ReleaseFast` | speed | none | none by default |
| `ReleaseSmall` | size | none | none by default |

Each kind of illegal behavior, and how safe modes detect it:

| Illegal behavior | Check in safe modes |
|---|---|
| Integer overflow in the default context | panic "integer overflow"; with checks off it wraps, as C# without overflow checking, and is not illegal |
| Integer conversion out of range in the default context | panic "integer cast truncated bits"; with checks off it truncates |
| Float to integer out of range or `NaN` in the default context | panic "float cast out of range"; with checks off it saturates, `NaN` to `0` |
| Division or remainder by zero, `MinValue / -1` | panic "division by zero" or "integer overflow" (every mode, `checked` or not) |
| Span or inline array index out of bounds, invalid slice | panic "index out of bounds" |
| Dereference of a null pointer | panic "null pointer dereference" |
| Call through a null delegate, function pointer or interface value, or of a method of a `[Union]` value that holds no member | panic "null call" |
| `Nullable<T>.Value` on `null` | panic "attempt to use null value" |
| `Result.Value` on an error, `Result.Error` on a success | panic "attempt to unwrap error" or "attempt to read error of success" |
| A switch expression with no matching arm | panic "no switch arm matched" (every mode, as C# throws) |
| Reaching `Unreachable()` | panic "reached unreachable code" |
| An allocator given an alignment that is not a power of two | panic "alignment is not a power of two" |
| A key that the indexer of a `Dictionary` does not find | panic "key not found" |
| Adding to, removing from or clearing a collection of the std while one of its enumerators is in use | panic "collection modified during enumeration" |
| Misaligned pointer cast | panic "incorrect alignment" |
| Overlapping `Std.Mem.Copy` | panic "overlapping copy" |
| Reading uninitialized memory | not detected; `0xAA` fill in Debug |
| Use after free, double free | not detected by the language; through `DebugAllocator`, a double free panics, and a use after free panics at its instruction in page mode and reads `0xDD` or is found at `Dispose` in cheap mode |
| Data race | not detected |

In ReleaseFast and ReleaseSmall the compiler and the C compiler assume the others never happen.
Each of them is a place where C# would throw, so a C# program correct in C# stays correct.

A function or block can override the mode's checks:

| Attribute | Effect |
|---|---|
| `[Safety(true)]` | all checks on, in every mode |
| `[Safety(false)]` | all checks off, in every mode |

## Threads and atomics

Threads come from the std (`Std.Threading`, over the OS API), and tasks, channels and the `IIo`
model from [concurrency.md](concurrency.md). Shared memory follows the C11 memory model.

- `volatile` fields keep their C# meaning and map to C `volatile`.
- `Interlocked` and `Volatile` (corelib, the C# names) are sequentially consistent operations of
  the C11 memory model, written with the compiler's atomic builtins
  ([../compiler/backend-c.md](../compiler/backend-c.md)), never `<stdatomic.h>`. `Std.Atomic<T>` adds explicit orderings.
- `[ThreadStatic]` maps to `_Thread_local`.
