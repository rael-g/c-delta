# Core passes

`CDelta.Core` takes `Lowered` IR from the frontends and produces `Final` IR for the backends. It
knows no source and no target language. Optimization is deliberately minimal: the C compiler
optimizes; the core only does what the language semantics require and what keeps the output
small.

## Order

| # | Pass | Stage after |
|---|---|---|
| 1 | Roots | Lowered |
| 2 | Instantiation, with comptime and folding interleaved | Instantiated |
| 3 | Unions and dispatch tables | Instantiated |
| 4 | Error codes | Instantiated |
| 5 | Entry point and test runner | Instantiated |
| 6 | Layout | Instantiated |
| 7 | Safety | Final |
| 8 | Debug instrumentation | Final |
| 9 | Reachability cleanup | Final |
| 10 | Verify | Final |

In compiler Debug builds the verifier also runs between every pair of passes.

## 1. Roots

The roots of a build are: `Main` (executables), every `[Export]`, every `[Test]` and `[Theory]` of
the root package (test builds), the `[PanicHandler]`, and the initializers of globals reached from
them. A library with no exports and no tests compiles nothing beyond type checking. In a build that
is not a test build, a function reached from the roots that refers to a declaration of a `Test`
reference is `CD0014`. A `weak` export whose name a strong export also has is replaced by it before
the roots are taken: every reference to the weak one refers to the strong one, and the weak one is
removed.

## 2. Instantiation

A worklist of **instances**. An instance key is a function and its type arguments and comptime
arguments, or a global and its type arguments; two keys are equal when their arguments are
structurally equal. For each new instance:

1. Get the generic body from the frontend (`IBodyProvider.Lower`, once per function).
2. Substitute type parameters, and bind each `[Comptime]` parameter: it leaves the signature and
   the entry block starts with `local = const value` ([ir.md](ir.md#comptime)). A call whose
   `[Comptime]` argument is not a constant after folding is `CD4003`; otherwise it drops the
   argument and names the instance.
3. Resolve `constrained` callees through the `Impl` of the concrete type. A callee resolved to a
   default method gets a copy of its receiver unless the receiver is the `this` of a default
   function ([ir.md](ir.md#impls-and-dispatch)). A callee with a mode resolved to a primitive's
   operator or conversion becomes that primitive's `binop`, `unop` or `cast` with the mode.
4. Evaluate comptime regions and intrinsics whose operands are now known (section 2a). Replace
   `intrinsic value.eql` and `value.hash` by calls to `synthetic:eql<T>` and `synthetic:hash<T>` of
   the concrete operand type, made once per type: the equality and the hash of
   [../std.md](../std.md#equality), calling `Equals` through the `Impl` of a type that implements
   `IEquatable<T>`, `CD5008` for the hash of a type that does or of one that holds such a type, and
   `CD5009` for a type whose fields overlap.
5. Fold constants, then remove branches whose condition is a constant. Calls in removed branches
   are never instantiated, which is what makes platform code and `CompileError` work. An instance
   the worklist reaches that still holds `compile.error` is `CD4004`, and one that still holds
   `builtin.comptimeallocator` is `CD4005`; the interpreter reports `CD4004` when it executes one.
   In a function with `cdelta.CompileErrorAtCaller`, the code is reported at each call that reached
   the instance, walking out through callers with the attribute, with a note at the `compile.error`.
   A `compile.error` with a non-empty location is reported there instead, with a note at each place
   it would otherwise have been reported; its location is a constant (`CD4003`).
   A loop with a comptime-known count that reads a comptime-only value is unrolled here, each
   iteration counted against the instance's branch quota, the function's `cdelta.ComptimeQuota`
   or the default; exceeding it is `CD4002`.
6. Enqueue every callee instance and every global reached, a global of a generic struct with its
   type arguments.

Depth of nested generic instantiation is limited to 64 (`CD5005`).

### 2a. Comptime interpreter

An interpreter over IR, inside the core, used for comptime regions, static initializers and
`[Comptime]` arguments.

- **Globals.** Comptime code reads a global by its initial value, running the global's
  initializer first, once; a cycle between initializers is `CD4006`. Comptime code never writes
  a global (`CD4010`), and reading an `extern` global is `CD4001`.
- **Initializers.** A global's comptime initializer is run with no arguments, and its result is
  materialized into the global's constant.

- **Memory.** Every allocation (a global, a stack frame local, a comptime heap block) is a byte
  array laid out with the target's layout. A pointer is an allocation and an offset, never an
  integer. A `comptime.type` or `comptime.typeinfo` value takes the size of a pointer and is stored
  as pointers are, a tagged value that written bytes cannot forge. Reading bytes never written gives
  `undef`, and using `undef` is `CD4007`.
- **Execution form.** The first call of a function instance in a build decodes its body once into
  a linear form that executing never looks past: blocks laid end to end with branch targets
  resolved, each statement an operation specialized by its kind and scalar type, with the checks
  of that type inline, and each operand a frame offset or a constant pool index, with field
  offsets and sizes taken from layouts at decode. Executing a statement asks nothing of the module
  and allocates nothing managed. Comptime code is never compiled to native code, which would be a
  second execution of the semantics to keep equal.
- **Frames.** A call takes one frame from a stack of bytes, every local at an offset fixed at
  decode. A local whose address is never taken and whose places project only constant fields is
  split into one slot per scalar field, each with a single written flag; only the other locals,
  globals and heap blocks keep a record of written bytes, since only they are reached through
  pointers or indexed.
- **Layout on demand.** The interpreter asks the layout pass (6) for the layout of any concrete
  type it touches; layouts are memoized, so pass 6 reuses them.
- **Semantics.** Arithmetic in every mode behaves as at run time on the target. Every check of
  the safety pass applies regardless of build mode, and failing it is `CD4007`.
- **Limits.** The branch quota of [../language/comptime.md](../language/comptime.md) counts
  backward branches and calls. Calls to `extern` functions, `volatile`, atomics, thread-local
  storage and pointer to integer casts are `CD4001` or `CD4010`.
- **Memoization.** A comptime call with the same function and argument values returns the
  memoized result, as comptime functions are pure with respect to run-time state. A pointer to a
  global in an argument is compared by the global and the offset, never by the global's contents,
  since comptime code never writes a global.
- **Materialization.** A result is converted to an IR constant by walking the memory reachable
  from it. Comptime heap blocks become new internal globals; pointers into a frame are `CD4009`;
  comptime-only values are `CD4005`. An interface value over the comptime allocator becomes the
  constant `dyn synthetic:StaticAllocator, &synthetic:StaticAllocator.Instance`
  ([../language/comptime.md](../language/comptime.md#results-of-comptime)). The core declares, once
  and only when used, the struct `synthetic:StaticAllocator` with no fields, its global `.Instance`,
  the functions `.Alloc`, `.Resize` and `.Free`, and the `Impl` of `IAllocator` named
  `synthetic:StaticAllocator`; `Alloc` returns the error `OutOfMemory`.
- **Reflection.** The `typeinfo.*` intrinsics ([ir.md](ir.md#comptime)) are answered from IR type
  declarations and layouts, attribute arguments from IR attributes, and `typeinfo.methods` from
  `IBodyProvider.Methods`, asked once per struct. `MethodInfo.As<TDelegate>()`
  yields a delegate constant over the method, or over a thunk when a `void*` parameter stands for a
  parameter passed by reference.
- **Embed.** `Embed(path)` takes a constant path (`CD4003`) and reads the file once per build,
  relative to the source file of the call, refusing paths outside the package root (`CD4008`).
  Each file becomes one internal global of type `array<u8, N>`, initialized by one `bytes`
  constant and shared by every `embed` of it; the interpreter reads that constant's bytes in place.
- **Quota.** An evaluation starts with the quota of the function it was started from, and entering
  a function with `cdelta.ComptimeQuota(n)` raises it to `n` if lower
  ([../language/comptime.md](../language/comptime.md#what-comptime-code-can-do)).

### 2b. Compilation hooks

The core runs the hooks of a module on request, outside the order above, through
`Core.RunHooks(module, kind)`: the hooks with a `SourceOutput` over a hook view, those with only a
`DiagnosticOutput` over the `Lowered` module of the package, before the passes run on it. A hook is
a static method that is not generic, returns `void`, and takes `Compilation`, `SourceOutput` and
`DiagnosticOutput` or only the first and the last, in that order; any other is `CD4019`. Each hook
is a root of its own: the core instantiates it and what it reaches as pass 2 does, builds its
arguments ([ir.md](ir.md#compilation-hooks)) and interprets it with the rules of section 2a and the
quota of its function. Hooks run in the order of their qualified keys and share nothing: no memoized
call, no global initialized by one is seen by another.

- `compilation.references` asks `IBodyProvider.References` once per declaration and makes each use
  a `ReferenceInfo`.
- The output of a hook is the list of its `hook.add` and `hook.report` calls in order. The name of
  `hook.add` is checked here (`CD4018`), and so is the `id` of `hook.report` (`CD4016`).
- An error of the interpreter in a hook (`CD4001` to `CD4010`) is reported at its call with the
  chain of calls from the hook as notes, and that hook's output is dropped.

The output is cached by the driver ([architecture.md](architecture.md#caching)).

## 3. Unions and dispatch tables

- Each `Union` gets its tag type (the smallest unsigned integer that counts its members), its
  payload size and alignment.
- Each `union` callee becomes a `switch` on the tag whose case for each member calls the method
  of that member's `Impl` with `this` pointing at the payload
  ([ir.md](ir.md#impls-and-dispatch)).
- Each `Impl` used by `dyn.make` gets a table global: one function pointer per interface method,
  in the index order of [ir.md](ir.md#grammar) (bases first), with thunks adapting `this` to
  `void*`.

## 4. Error codes

Collect the member names of every reachable `errorset` type and `error` constant; sort them
ordinally; number them from `1`; add one `errorname` item per name. More than 65535 names is
`CD3010`. If an `intrinsic error.name` is reachable or `Main` returns a `Result` type, emit the
name table, the internal global `synthetic:error_names` of type `array<slice<u8> const, N + 1>`
with index `0` an empty slice, and replace each `error.name(e)` with the element at
`errcode e`. Every `cast error.error` is checked here: a target set that lacks a name
of the source set is a compiler bug, since `CD3002` already rejected it in the source.

## 5. Entry point and test runner

- An executable gets a synthetic C `main(int argc, char** argv)`: it stores `argc` and `argv` in
  the synthetic globals `synthetic:argc` and `synthetic:argv`, which the intrinsics
  `Startup.ArgCount()` and `Startup.ArgValues()` read and `Std.Process.Args()` wraps. When
  `Startup.Args()` is reachable, it also measures each argument once into a stack array of
  `argc` strings (`alloca`) held by `synthetic:args`, which `Startup.Args()` returns as a slice; calls `Main`, and converts its result into the exit code
  of [../language/errors.md](../language/errors.md#main). A freestanding target gets no `main`.
- For a `Main` returning `Result` or `Result<int>`, the synthetic `main` branches on
  `haspayload`. The success edge returns `0` or the payload. The error edge reads `err`, copies
  `global synthetic:error_names[errcode e]` into a temp, runs `intrinsic error.report(name)`, and
  returns `1`. This pass runs after pass 4, so it writes the index itself.
- A test build gets a synthetic `Main`. With `--run <name>` it runs that test alone and exits `0`
  when it passes and `1` when it returns an error, after writing `error: <name>` to standard error;
  a panic exits as panics do, and an unknown name exits `2`. With `--list` it prints the names, one
  per line. With no argument it runs every test and prints the lines of `cdc test`
  ([../language/modules-build.md](../language/modules-build.md#tests)), exiting `1` if any failed,
  which is how a target without processes runs them. Tests are in ordinal order of their names.
  It calls no libc function: it compares the argument with the names by `text.eql` over the
  measured arguments, formats counts itself, and writes through `cd_<P>_libc_write_stdout` and
  `cd_<P>_libc_write_stderr` ([backend-c.md](backend-c.md#output)), which it declares as synthetic
  `extern` functions.

## 6. Layout

For every concrete struct, union, optional, result, slice, closure and dyn type:

| Layout | Rule |
|---|---|
| `c` | the target C ABI rules: fields in order, each at the next multiple of its alignment, size rounded to the struct alignment; a field's `align n` and the struct's `minalign n` raise those alignments to at least `n` |
| `c.packed(n)` | the same with alignments capped at `n` |
| `auto` | fields sorted by decreasing alignment, stable, then the `c` rule |
| `explicit` | the given offsets; size is the maximum end rounded to the maximum alignment |
| no fields | size 1, alignment 1, as in C#; `void` fields count as none |
| bit-fields | the target ABI's bit-field rules (SysV or Microsoft), both implemented |

### Target data

The core describes each target with a fixed table in `CDelta.Core`; nothing is queried from a C
compiler. Every primitive has its size as alignment except where stated.

| Target | Pointer | `long` | `wchar_t` | `char` | `i128`, `u128` | `f16` | Bit-fields |
|---|---|---|---|---|---|---|---|
| `x86_64-linux-gnu`, `x86_64-linux-musl`, `x86_64-freestanding-none` | 8 | 8 | `i32` | signed | native, align 16 | native | SysV |
| `aarch64-linux-gnu`, `aarch64-freestanding-none` | 8 | 8 | `u32` | unsigned | native, align 16 | native | SysV |
| `aarch64-macos-none` | 8 | 8 | `i32` | signed | native, align 16 | native | SysV |
| `x86_64-windows-gnu` | 8 | 4 | `u16` | signed | native, align 16 | native | Microsoft |
| `x86_64-windows-msvc` | 8 | 4 | `u16` | signed | struct of two `u64`, align 8 | struct of `u16` | Microsoft |
| `wasm32-wasi-musl` | 4 | 4 | `i32` | signed | struct of two `u64`, align 8 | struct of `u16` | SysV |
| `thumbv6m-none-eabi`, `thumbv7em-none-eabi`, `thumbv7em-none-eabihf` | 4 | 4 | `u32` | unsigned | struct of two `u64`, align 8 | struct of `u16` | SysV |
| `riscv32imac-none-elf` | 4 | 4 | `i32` | unsigned | struct of two `u64`, align 8 | struct of `u16` | SysV |

All targets are little endian. The layout catalog test of [testing.md](testing.md#layouts) checks
this table against clang; a difference is a bug in the table.

Imported C types keep clang's layout. Every computed layout is asserted against the C compiler by
the backend, so a mistake here fails the C build instead of corrupting memory.

## 7. Safety

The build mode and `[Safety]` overrides decide, per function, whether checks are on. Then:

- `default` arithmetic and conversion modes become `trap` when checks are on, `wrap` when off.
  The core never writes `assume` for arithmetic.
  `checked` stays `trap`; `wrap` stays `wrap`.
- `check` statements are inserted:

| Check kind | Before |
|---|---|
| `bounds` | element access of slices and arrays (`0 <= i < len`); `slice` rvalues (`0 <= start <= end <= len`); an `aggregate` of a slice type (`len >= 0`) |
| `null` | dereference of a nullable pointer; calls through function pointers, closures and dyn values |
| `optional` | every read of `payload(0)` of an optional, `haspayload` true; none is elided |
| `result.value`, `result.error` | every read of `payload(0)` of a result (success) and every `err` (error), including those `Try`, `Catch` and `TryGet` emit after their own branch; the C compiler folds the repeated test |
| `enum` | `cast enum.error` of a non-exhaustive enum value that names no member |
| `align` | pointer casts to a type of larger alignment |
| `divzero` | integer division and remainder, in every mode, checks on or off |
| `overlap` | `Std.Mem.Copy` (an intrinsic of the std) |
| `argument` | a call whose arguments the callee excludes, as `Math.Clamp` with its minimum above its maximum or `Math.Sign` of a NaN |

- `unreachable` becomes `trap` with checks on and `assume` with checks off.

## 8. Debug instrumentation

With checks on: `fill.undef` after every assignment of `undef`, which is how `Unsafe.SkipInit`
and the array local of a constant `stackalloc` under `[SkipLocalsInit]` lower, and `alloca` with
`undef` becomes `alloca` with `fill`. The frontend emits every `trace.push`, `trace.save` and `trace.restore`; this pass keeps them when
`ErrorReturnTrace` is enabled and removes them otherwise; with the trace kept, an `[Interrupt]`
handler gets a `trace.save` on entry and a `trace.restore` on every exit, with every `intrinsic trace.print`,
which is also removed without libc.

## 9. Reachability cleanup

Remove every function, global, type, table and constant not reachable from the roots after all
the passes above. The output contains only what the program uses.

## What the core does not do

No inlining, no loop optimization, no register allocation, no instruction selection, no escape
analysis beyond the frontend's checks. These belong to the C compiler or to a future backend.
