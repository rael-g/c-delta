# C# frontend

The C# frontend turns CΔ sources into `Lowered` Delta IR. Roslyn does parsing, binding, type
checking, overload resolution, definite assignment, ref safety, flow analysis and control flow
lowering. The frontend adds the subset rules and the translation to IR.

It is the one part of the compiler written in C#, and from M10 it is `cdelta-roslyn`: a library
published with NativeAOT, with Roslyn inside, that `cdc` calls through a C API (D245). The API keeps
a session per package: `cdc` reads the project and passes its evaluation, and asks for what the
core needs when it needs it, so a body is lowered only when the core asks for it. The session keeps
Roslyn's compilation and replaces only the syntax tree of a changed document, so a change rebinds
only what it touches. The library loads no assembly at run time and never reads a project file.

| Function | Meaning |
|---|---|
| `void* cdr_open(const uint8_t* plan, size_t length)` | a session over one package: the evaluation of [driver-toolchain-sdk.md](driver-toolchain-sdk.md#the-evaluation) for it, the target, the mode and the paths of its references, the corelib and the std, as JSON |
| `int cdr_request(void* session, const uint8_t* request, size_t length, uint8_t** response, size_t* response_length)` | answers one request, below; returns `0`, or `1` with a response that is the message of an internal error |
| `void cdr_free(uint8_t* response)` | frees a response |
| `void cdr_close(void* session)` | ends the session |

A request and its response are messages of the [binary IR format](ir.md#binary-format): a request
kind, then its arguments. The kinds are one per member of the core's body provider, which asks for
the methods, constructors, interfaces, generic methods, references and lowered body of a
declaration, and one for each of: the declarations of the package, its diagnostics or a document's,
adding, changing or removing a document, the hook view, the reference assembly, the code fixes of a
diagnostic, and the cache verdict of a body. A response that holds diagnostics carries them as
records of code, severity, span, construct, notes and message.

### Messages of the body provider

A request is the header (`CDIR` and the version), a `u32` kind and its declaration id. The kinds of
the body provider are, from 1: `Lower`, `Methods` of a struct, `Methods` of an interface,
`Interfaces`, `GenericMethods` of a struct, `Constructors`, `GenericMethods` of an interface,
`HasErrors`, and `References` of a struct, an enum, a union, an interface and a function (9 to 13).
The operations of a session take the kinds after them.

A response is the header, the same kind, the additions to the module, the result, and the
diagnostics. The additions are every table of `Module` in declaration order, each a count and only
the records the request appended; `Name`, `Stage` and `Target` are not among them. `Lower` answers
an optional `Body`; a list is a count and its ids; `HasErrors` a `bool`; a `Reference` its fields in
declaration order.

A diagnostic is its code as a string, a severity byte (0 error, 1 warning), its path, line and
column, its construct, its notes (each an optional location and a text), and its rendered message,
so a code of the registry rebuilds the diagnostic and a foreign one still has its text.

Paths are UTF-8. The trimming warnings NativeAOT reports inside Roslyn are accepted: CI compares the
library's diagnostics and IR with the managed frontend's over the conformance sources.

## Roslyn compilation

One `CSharpCompilation` per package, created by the driver in dependency order.

| Setting | Value |
|---|---|
| `OutputKind` | `DynamicallyLinkedLibrary` always: the entry point is a CΔ concept, so Roslyn's own entry point rules (`CS5001`) never apply |
| `LanguageVersion` | the one of the package's edition; each package is its own compilation |
| `AllowUnsafe` | `true` |
| `CheckOverflow` | `false`: explicit `checked` and `unchecked` are read from syntax, see below |
| `NullableContextOptions` | `Disable` |
| `Deterministic` | `true` |
| Features | `FileBasedProgram` when the driver builds files instead of a project ([driver-toolchain-sdk.md](driver-toolchain-sdk.md#file-based-programs)) |
| Preprocessor symbols | the build symbols of [../language/modules-build.md](../language/modules-build.md#conditional-compilation) |
| References | the corelib, and `ToMetadataReference()` of each dependency's compilation; never the BCL |
| Specific diagnostic options | the promotions and suppressions of [../language/subset.md](../language/subset.md) |
| Syntax trees | the package's sources, the generated import stubs, the sources of its [compilation hooks](../language/comptime.md#compilation-hooks) from the second binding on, and the SDK's global usings file |

The global usings file contains:

```csharp
global using System;
global using System.Runtime.CompilerServices;
global using System.Runtime.InteropServices;
global using CDelta;
global using static CDelta.Intrinsics;
```

## The corelib

`lib/corelib` is C# compiled by Roslyn with no standard library, producing a reference assembly.
It declares only what Roslyn requires or what CΔ exposes, and every body is empty or `throw
null`; nothing in it is ever executed.

| Group | Contents |
|---|---|
| Required by Roslyn | `Object`, `ValueType`, `Enum`, `Void`, `Boolean`, `Char`, the integer and float types, `IntPtr`, `UIntPtr`, `String`, `Array`, `Attribute`, `AttributeUsageAttribute`, `AttributeTargets`, `Delegate`, `MulticastDelegate`, `Exception`, `Type`, `RuntimeTypeHandle`, `RuntimeFieldHandle`, `RuntimeMethodHandle`, `Nullable<T>`, `ParamArrayAttribute`, `FlagsAttribute`, `IDisposable`, `ValueTuple<...>` |
| Spans and ranges | `Span<T>`, `ReadOnlySpan<T>` (ordinary structs, with intrinsic `Length`, indexers, slicing, enumerators), `Index`, `Range` and its enumerator extension |
| Compiler services | `InlineArrayAttribute`, `IsExternalInit`, `InterpolatedStringHandlerAttribute`, `InterpolatedStringHandlerArgumentAttribute`, `MethodImplAttribute`, `SkipLocalsInitAttribute`, `CallerFilePathAttribute`, `CallerLineNumberAttribute`, `StackTraceHiddenAttribute`, `StackTrace` with `BuildId()`, `RuntimeHelpers` members collection expressions need, `Unsafe`, `CallConv*` types, `UnmanagedCallersOnlyAttribute`, `IsUnmanagedAttribute`, `ScopedRefAttribute`, `RefSafetyRulesAttribute` |
| Interop | `StructLayoutAttribute`, `LayoutKind`, `FieldOffsetAttribute`, `DllImportAttribute`, `CallingConvention`, `CLong`, `CULong`, `NFloat`, `MemoryMarshal` subset |
| Equality | `IEquatable<T>`, `IEqualityComparer<T>`, and `EqualityComparer<T>` as a struct whose `Default` and members the core lowers ([../std.md](../std.md#equality)) |
| Numerics | `INumber<T>`, `IBinaryInteger<T>`, `IFloatingPoint<T>`, the operator interfaces, `Int128`, `UInt128`, `Half`, and `Math` and `MathF` with every member of .NET's that a C99 `<math.h>` function or a compiler builtin computes, `Min`, `Max`, `Clamp`, `Abs` and `Sign` of every primitive number included; an integer `Abs` of the type's minimum overflows as the arithmetic of its context does, and what .NET makes throw for its arguments, a `Clamp` whose minimum exceeds its maximum or the `Sign` of a NaN, is illegal behavior; `IsNaN`, `IsInfinity`, `IsFinite` and `IsNegative` of the floating types |
| Threading | `Interlocked`, `Volatile`, `ThreadStaticAttribute` |
| Generic delegates | `Action<...>`, `Func<...>` up to 16 parameters |
| CΔ | everything in [../language/intrinsics-attributes.md](../language/intrinsics-attributes.md), and `IAllocator` ([../language/memory.md](../language/memory.md#allocators)) |

### Binding support

Some members exist only because Roslyn requires them to bind a construct the subset keeps. They
carry the exact BCL signature, are never called by lowering, and are listed here:

| Construct | Members |
|---|---|
| `foreach` over a static array | `System.Collections.IEnumerable`, `System.Collections.IEnumerator` |
| extension methods | `System.Runtime.CompilerServices.ExtensionAttribute` |
| inline array element access | `Unsafe.As<TFrom, TTo>(ref TFrom)`, `Unsafe.Add<T>(ref T, int)`, `Unsafe.AsRef<T>(scoped ref readonly T)`, `Unsafe.AsRef<T>(void*)`, `MemoryMarshal.CreateSpan<T>(ref T, int)`, `MemoryMarshal.CreateReadOnlySpan<T>(ref readonly T, int)` |
| `fixed` over a span | `Span<T>.GetPinnableReference()`, `ReadOnlySpan<T>.GetPinnableReference()` |
| a static array converted to a span | the implicit conversions `T[]` to `Span<T>` and to `ReadOnlySpan<T>` |
| `x.GetValueOrDefault()` | `Nullable<T>.GetValueOrDefault()`, `Nullable<T>.GetValueOrDefault(T)` |
| `where T : unmanaged` | `System.Runtime.InteropServices.UnmanagedType` |
| `foreach` over a string | `String.GetEnumerator()` returning `System.Text.StringRuneEnumerator` with `Current` and `MoveNext()` |

When Roslyn needs another member to bind a kept construct, adding it with its BCL signature and a
row here is implementation, not design: the same commit adds the member, the row and a probe that
binds the construct. A member that would make Roslyn accept a removed construct is design.

Roslyn decides from fields whether a struct is unmanaged, which decides where `T*` is allowed. The
corelib declares these private fields, never read by the compiler, which takes layouts from the
IR:

| Type | Fields |
|---|---|
| `Span<T>`, `ReadOnlySpan<T>` | `nint _pointer; int _length;` |
| `Nullable<T>` | `T _value; bool _hasValue;` |
| `String` | `nint _pointer; int _length;` (a `readonly struct`) |
| `System.Text.Rune` | `int _value;` |
| `Result` | `ushort _code;` |
| `Result<T>`, `Result<T, E>` | `T _value; ushort _code;` |
| `Error` | `ushort _code;` |
| `Void` | none |
| `Index`, `Range` | as in C#: `int _value;`, and two `Index` fields |
| `Int128`, `UInt128` | `ulong _lower; ulong _upper;` |
| `Half` | `ushort _value;` |
| `CLong`, `CULong`, `NFloat` | `nint _value;`, `nuint _value;`, `nint _value;` |

So a span is unmanaged whatever its element type, and a `Result` is unmanaged exactly when its
payload is.

The frontend recognizes corelib members by their documentation comment ID
(`M:CDelta.Intrinsics.Defer(System.Action)`) in a table built once per compilation, and checks
the corelib's assembly identity against the compiler's (`CD0008`).

## Subset checker

`CDelta.Frontend.CSharp.Rules` is part of the frontend and is never loaded by an IDE, which gets its
diagnostics from `cdc lsp`. It contains:

- `SubsetAnalyzer`, a `DiagnosticAnalyzer` that registers syntax node actions for the syntactic
  rules and operation actions for the semantic ones;
- the allowlists of `SyntaxKind` and `OperationKind`; anything outside them is `CD1000`.

The compiler runs the analyzer through `CompilationWithAnalyzers` over the compilation that includes
the hooks' sources, and `cdc lsp` publishes what `cdc` reports, so the diagnostics of `cdc` and of
the IDE are the same by construction. Every `CD1xxx`, `CD2xxx`, `CD3xxx` and `CD5xxx` code is
produced here, except those that need instantiation (`CD5005`) or comptime; those come from the
core. Each rule is a small class with its code, its registration and its tests.

## Reachability

The frontend does not lower everything. The core starts from the roots (`Main`, `[Export]`,
`[Test]` in test builds, `[PanicHandler]`, static initializers of reachable globals) and asks for
bodies through `IBodyProvider`. The subset checker still covers all code, so an unused function
with a violation is still an error, which keeps the IDE and the build consistent.

- The entry point Roslyn synthesizes for top-level statements (`Compilation.GetEntryPoint`) is the
  `Main` of the executable. It is declared without its `string[] args` parameter, which no code
  can read (`CD1033`).
- Before the core runs, the frontend declares the root functions and marks them with the
  attributes `cdelta.EntryPoint` (the `Main` of an executable), `cdelta.Export`, `cdelta.Test` and
  `cdelta.PanicHandler`. The core's roots pass collects the functions that carry them.
- Every other type, function and global is declared the first time a lowered body or a declared
  signature refers to it. Its body is lowered only when the core asks.
- The frontend keeps the map from each `FunctionId` it declared to its Roslyn symbol.

## Hook view

A [compilation hook](../language/comptime.md#compilation-hooks) is a method with
`[CompilationHook]`, declared with the attribute `cdelta.CompilationHook`. When package `0` declares
or references a hook with a `SourceOutput`, the driver binds it first without the hooks' sources,
and the frontend lowers from that binding a hook view ([ir.md](ir.md#compilation-hooks)):

- Every type declaration of package `0`, with its fields, and the methods reflection lists when the
  core asks, even where the binding has errors. A type the binding could not resolve is
  `unknown "Name"`, with the name as written and no type arguments.
- The hooks of package `0` and the functions they reach, lowered only when the core asks, as in a
  build. A hook whose reach holds an error of the first binding does not run in it; its errors are
  those of the second binding, where a reach into a generated source is `CD4017`.
- The hooks of referenced packages, from their own modules, which already hold their generated
  sources.

The other errors of the first binding are not reported. `IBodyProvider.References` walks the syntax
trees of package `0` with their semantic models and returns every use of the symbol in source
order, with the type declaration that encloses it.

## Symbols to IR

| Roslyn | IR |
|---|---|
| namespace and static class | path segments of member names; no IR type |
| struct | `Struct`; a `T[]` field initialized with a constant length becomes an `array<T, n>` field (D316) |
| enum | `Enum`, exhaustive unless `[Flags]`, `[NonExhaustive]` or imported |
| `[Union]` interface and its implementers | `Interface`, and a `Union` naming it with the implementers in declaration order, then by file path; one `Impl` per implementer |
| other interface | `Interface`, and one `Impl` per implementing struct |
| default interface method body | one function generic over the interface's type parameters and `Self` ([ir.md](ir.md#impls-and-dispatch)), named by the method's `default` |
| delegate type | `closure(sig)`; the delegate's name is kept as an attribute |
| function pointer type | `fn(sig)` |
| tuple | a canonical anonymous struct per element type list |
| `Nullable<T>` | `optional<T>` |
| `Result`, `Result<T>`, `Result<T, E>` | `result<void, anyerror>`, `result<T, anyerror>`, `result<T, errorset(E)>` |
| `Error` | `anyerror` |
| `Span<T>`, `ReadOnlySpan<T>` | `slice<T>`, `slice<T> const` |
| `string` | `slice<u8> const text` |
| `T*`, `ref T`, `in T` | `ptr<T>` with the matching flags; a `ref`, `in` or `out` parameter also has its mode |
| method | `Function`; instance methods get `this` as the first parameter ([ir.md](ir.md#functions)) |
| static field | `Global` |
| attribute application | `Attribute` in the `cs.` namespace, or the owning namespace for CΔ attributes; for a class declared outside the corelib, with its type ([ir.md](ir.md#attributes)) |
| attribute class declared outside the corelib | `Struct` with no fields, declared when an application is lowered |

A symbol of a generated import stub is not lowered from Roslyn: its IR declaration, a struct, union,
enum, function, global or the type of a field, is the one the C frontend read for its import set,
found by its C name. Roslyn's view of it serves binding only, so the header's types, `const`, the
signedness of `char` and the typedef names kept as `c.typedef`, reach the backend unchanged, and
every place a value, a reference or an address crosses between the two views, a read, a write,
an argument, a `ref` return or local, is lowered against that declaration. Comptime reflection
still describes an imported type as the C# type of its stub, `int` for a C `int` and `CLong` for a
C `long`, so `TypeInfo` equality is the equality the program's source sees.

IR names are the fully qualified C# names. Keys ([ir.md](ir.md#module)) are documentation
comment IDs without the kind prefix; constructs without one get keys derived from their method:

| Construct | Key |
|---|---|
| lambda or anonymous method | `<method key>/lambda<n>`, `n` counting from `0` in source order within the method |
| local function | `<method key>/<name>` |
| closure frame struct | `<method key>/frame` |
| `Comptime(...)` region | `<method key>/comptime<n>` |
| static initializer of a global | `<global key>/init` |
| tuple struct | `tuple<T1,T2,...>` with the element types in the text format |

## Lowering bodies

For each requested method the frontend takes `IMethodBodyOperation` from the semantic model and
builds Roslyn's `ControlFlowGraph`. Roslyn has already lowered short-circuit operators, `?:`,
`??`, `?.`, loops, `switch` statements and expressions, `using` and `foreach` into blocks and
branches, with explicit flow captures for evaluation order. The translation is then:

| Roslyn CFG | IR |
|---|---|
| `BasicBlock` | `Block` |
| `ConditionalSuccessor`, `FallThroughSuccessor` | `branch`, `goto` |
| `IFlowCaptureOperation`, `IFlowCaptureReferenceOperation` | a temp local |
| `ControlFlowRegion` of kind `LocalLifetime` | `live` and `dead` |
| `TryAndFinally` region (only from `using`) | the finally body copied on each exit edge, like `Defer` |
| invocations, operators, conversions, member references | the corresponding rvalues and statements |
| `T.P` for a static abstract property, and a user static property | `call` of its getter: `constrained` in `Lowered`, `direct` after instantiation |
| a method call on a `[Union]` value | `call union` with `addr` of the value's place (`addr.mut` unless the method is `readonly`) and the method's index in the interface |
| a `[CMacro]` method | a function with linkage `c.macro` and the macro's name, or `c.macro template` and the attribute's template; calls are `call direct` with the type arguments |
| a `[CMacro] static readonly` field | a function with no parameters, linkage `c.macro template` and the macro's name as the template, returning the field's type; each read is a `call direct` of it, and taking the field's address or a `ref` to it is `CD6012` |
| `new CLong(v)`, `new CULong(v)` | `cast int.int` of `v` to `c.long` or `c.ulong`: `wrap` from `int` and `uint`, `trap` from `nint` and `nuint` |
| `x.Value` of a `CLong` or a `CULong` | `cast int.int wrap` to `isize` or `usize` |
| a user indexer access | `call direct` of the getter; a `ref` getter returns `ptr<T>`, copied into a temp and used as the place `(*%t)`, so `x[i] = v` and `x[i].F++` write through it |
| an operator or conversion whose `OperatorMethod` is a user method | `call direct` of that method; Roslyn has already chosen the `checked` form in a checked context |
| an operator or conversion on a type parameter, whose `OperatorMethod` is a method of an operator interface | `call constrained` of that method with the mode of its checked context |
| a lifted operator (`IsLifted`) on optionals | expanded as C# defines it: arithmetic gives `optional.none` unless both operands have a payload; `==` is true when both have none and compares payloads when both have one; `< > <= >=` are false unless both have a payload |
| `IIsPatternOperation` | pattern lowering, below |
| enumerator calls of corelib spans and ranges | an index loop |
| `IFlowAnonymousFunctionOperation` | closure conversion, below |

### Checked context

Each arithmetic and conversion operation looks at its syntax ancestors: the nearest
`checked(...)`, `checked { }`, `unchecked(...)` or `unchecked { }` gives the mode `trap` or
`wrap`; none gives `default`. A `constrained` call of an operator or conversion method takes its
mode the same way.

### `Defer`, `ErrDefer`, `using`

1. Each `Defer` or `ErrDefer` invocation is recorded with its block, its enclosing local lifetime
   region, and the CFG of its lambda (`GetAnonymousFunctionControlFlowGraph`).
2. For every branch that leaves regions (`ControlFlowBranch.LeavingRegions`), the active deferred
   bodies are those in the left regions whose invocation block dominates the branch source.
   Dominators are computed on the Roslyn CFG.
3. The bodies are inlined on that edge in reverse order of their invocations. `ErrDefer` bodies are
   placed under a test of the returned value when the edge ends in a `return`, and unconditionally
   on the error edge of a `Try`.

Because the bodies are inlined, captured variables are the enclosing locals themselves, which is
exactly the semantics of [../language/memory.md](../language/memory.md#defer).

### `Try`

`r.Try()` splits its block: evaluate `r` into a temp, `branch haspayload`. The success edge reads
the payload. The error edge reads `err`, casts it with `error.error` to the error set of the
method's return type, runs every active deferred body up to the method's outermost region, then
returns `result.err` of the method's return type. Whether the error sets are compatible was
already checked by `CD3002`. The other result forms are in [ir.md](ir.md#places-operands-and-values).

### Error return trace

- `trace.push` is emitted on every `Try` error edge, after the deferred bodies and before the
  `return`, and before every `return` whose value is built by `result.err` or by an implicit
  conversion from an error.
- `Catch` and `TryGet` save the trace length into a temp (`trace.save`) before evaluating their
  operand, and restore it (`trace.restore`) on the edge where the error is handled, so a handled
  error leaves no entries.

### Patterns

Each pattern lowers to a sequence of tests and binds:

| Pattern | Lowering |
|---|---|
| constant, relational | comparison |
| `and`, `or`, `not` | branches |
| declaration, `var` | assignment to the declared local |
| type on a `[Union]` value | `tag` comparison, then a copy of `payload(member)` |
| type on a type parameter, against a concrete type `X` | `branch` on `binop eq` of `type T` and `type X`; the taken side binds with `cast bitcast` to `X`, and instantiation folds the branch. Against an interface or a `[Union]`, `CD1000` |
| property (on fields), positional (tuples) | recursion on each field |
| list (on spans) | `len` test, then element patterns |
| discard | nothing |

No decision tree is built: the C compiler optimizes chains of comparisons.

### Lambdas and closures

- `DataFlowAnalysis` gives the captured variables of each lambda and local function.
- The captured locals of a method move into one frame struct local, declared at method entry;
  every access to them becomes a field access of the frame.
- Each lambda becomes an IR function whose first parameter is a pointer to the frame. Its delegate
  value is `closure.make(function, addr(frame))`.
- A lambda or local function is itself a function with a frame when it holds captured locals of its
  own. A nested function that reaches locals of more than one enclosing function gets them through
  a chain: each frame whose function is nested holds, as its first field, the pointer to the frame
  of the function that encloses it, and an access walks that chain as far as the local's frame.
- In a generic method, the frame struct and every lambda declare the method's type parameters, and
  the frame and `closure.make` name them with the method's `param` types.
- A lambda that captures nothing becomes a function with an ignored context parameter, and its
  delegate has a null context; converted to a function pointer it is used directly.
- `CD2002` looks at the operation that consumes a capturing delegate: `return`, assignment to a
  field, a static, or a `ref` or `out` parameter.

### Strings

A `string` constant becomes a `bytes` constant: the UTF-8 encoding of the C# string, with a NUL
after it, typed `slice<u8> const text`, or `ptr<u8> const nullable many` when converted to
`byte*`. Equal literals share one constant. `String` has no `Length` and no indexers (D156); its
forms are in
[ir.md](ir.md#places-operands-and-values).

The argument Roslyn supplies for a `[CallerFilePath]` parameter is replaced by the display path of
the source file ([ir.md](ir.md#grammar)), relative to its package, so no absolute path of the
build machine reaches the output and a failed assertion reads the same on every machine.

### Interpolated strings

Roslyn already lowers an interpolated string converted to a handler into a handler creation and
calls to `AppendLiteral` and `AppendFormatted`; the frontend lowers those calls like any other,
with literal parts as `bytes` constants.

### Comptime

| Source | IR |
|---|---|
| `Comptime(() => expr)` | a synthetic function returning `expr`, used through `comptime(function<args>, operands)`: it declares the enclosing function's type parameters and takes the `[Comptime]` parameters it reads |
| `Comptime(() => { ... })` | the same, returning `void`, in a statement |
| `[Comptime]` parameter | a parameter flagged `comptime`; a call passes its argument in place |
| static field initializer | the global's comptime initializer: a function without parameters returning the initializer's `Value`, with the type parameters of a generic struct |
| `TypeInfo`, and its members | `comptime.typeinfo` and the `typeinfo.*` intrinsics ([ir.md](ir.md#comptime)); `TypeInfo.Of<T>()` is the constant `type T`, and `==` is `binop eq` |
| `MethodInfo.As<TDelegate>()` | `intrinsic methodinfo.as` |
| `Builtin.X`, `Builtin.Option<T>(name)` | `intrinsic builtin.x`, `intrinsic builtin.option(type T, name)` ([ir.md](ir.md#comptime)) |
| `Embed(path)`, `CompileError(message)` | `intrinsic embed(path)`, the statement `intrinsic compile.error(message)` |
| `typeof(X)` | the constant `type X` ([ir.md](ir.md#places-operands-and-values)) |

## Spans

Every IR statement gets the Roslyn location of the operation it came from: file, line and column
of the start. Generated import stubs map back to the header location recorded by the C frontend.
