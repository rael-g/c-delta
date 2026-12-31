# Delta IR

Delta IR is the only thing the core sees and the only thing a backend or a projection receives. It must carry a
whole CΔ program, the declarations of any C header, and later other source languages, so it is
defined by what systems languages share, not by C# or by C.

## Design choices

| Choice | Decision | Reason |
|---|---|---|
| Form | typed control-flow graph of basic blocks over named local slots, **not SSA** | maps directly to C, is trivial to interpret at comptime, and keeps every source variable visible for debugging; SSA would be rebuilt by the C compiler anyway |
| Calls | ordinary statements, not terminators | there is no unwinding |
| Memory | explicit places: locals, globals, fields, dereferences, elements | the C backend writes them as lvalues; the interpreter as addresses |
| Generics | type parameters and comptime parameters exist in the IR until instantiation | the frontend lowers each generic body once |
| Safety | explicit `check` statements, inserted by the core | the build mode is a core decision, not a frontend or backend one |
| Layout | computed by the core, stored on types | backends and the interpreter read it; nobody recomputes it |
| Attributes | open list of named, typed constant arguments on every declaration | carries C# attributes, C doc tags and projection hints without changing the model |
| Serialization | one textual format, printed and parsed, round-trip exact; a binary format from M10 | text for golden tests, dumps, and tests of the core and backends without a frontend; binary for the call from the host to the native core |

### Growth

C is the floor of the IR, not its ceiling: the IR already keeps generics, results, slices,
optionals, unions, interface values and closures as what they are, so the comptime interpreter
runs them, projections see them and the core checks them (D171). It grows by three rules:

1. A construct enters when a real frontend needs it, never in anticipation.
2. Every construct has a lowering to C11 and a meaning in the comptime interpreter, because the C
   backend is the universal backend.
3. A construct that serves one language lives in that language's dialect: attributes and
   intrinsics in its namespace, lowered by its frontend into the common IR before the core runs.
   It moves into the common IR only when more than one frontend needs it or backends and
   projections need its meaning.

## Stages

One model, three stages. The verifier knows which constructs each stage allows.

| Stage | Produced by | Contains | Does not contain |
|---|---|---|---|
| `Lowered` | frontends | type parameters, comptime parameters, `default` arithmetic mode, constrained calls, comptime regions and initializers, `Try` already expanded, defers already placed | layouts, error codes, safety checks |
| `Instantiated` | core | concrete types only, comptime results as constants, resolved calls, vtables and union layouts | type parameters, comptime regions and initializers, constrained calls |
| `Final` | core | layouts, error codes, explicit `check` statements, resolved arithmetic modes, only reachable declarations | `default` mode |

## Module

```
Module
  Name
  Stage
  Target            (Final only: triple, data layout)
  Packages          id -> PackageName; 0 is the package being built, the module's Name
  SourceFiles       id -> full path and display path, for spans
  CImports          header sets: headers, defines, include dirs; referenced by declarations
  Types             struct, enum, union, interface and opaque declarations
  Globals
  Functions
  Impls             (struct, interface) -> method table
  ErrorNames        Final only: name -> code
  Attributes        on the module
```

Every declaration has an id (its index in its table), a `Package`, a `Key`, a `Name`, a `Span`, a
list of `Attributes`, and an `Origin`. A declaration of `Source` origin belongs to the package whose
compilation declared it; a corelib declaration belongs to the corelib, which is in the table under
its assembly name `CDelta.Corelib` like any other package. A declaration whose identity is its
structure, such as a tuple struct, belongs to no package, so every package that names the same
structure names one declaration; so do C and synthetic declarations, since C has one namespace and
the core creates them for the whole module.

- `Key` is unique among the declarations of its kind in its package, and with the package is how the
  text format and every lookup refer to it. The C# frontend uses the documentation comment ID
  without its kind prefix (`Hello.Program.Count(System.Int32)`, ``Std.List`1``), the C frontend the
  C name prefixed with `c:` (`c:fopen`), and the core `synthetic:` followed by a description
  (`synthetic:main`). A declaration of a package other than `0` is referred to as
  `<PackageName>::<Key>` (`CDelta.Std::Std.Mem.Eql(...)`); `::` occurs in no key and no package
  name, while keys do contain `/` (`<method key>/lambda0`). Every identity that leaves the module, a
  C name or a cache key, uses this qualified form for every package, `0` included, so it does not
  depend on which package is being built.
- `Name` is the path used for display and for C names (`Hello.Program.Count`). Two functions may
  share a `Name`; only the qualified key is unique.

| Origin | Meaning |
|---|---|
| `Source(language)` | defined by a frontend from source; the backend emits its definition |
| `CHeader(importId, cName)` | declared by a C header; the backend includes the header and never redefines it |
| `CLibrary(library, cName)` | declared by hand for a C library (`[DllImport]`); the backend writes a prototype |
| `Synthetic` | created by the core (thunks, vtables, the test runner, `main`) |

## Types

| Type | Notes |
|---|---|
| `void`, `noreturn` | |
| `bool` | |
| `i8 i16 i32 i64 i128`, `u8 u16 u32 u64 u128` | |
| `isize`, `usize` | pointer-sized |
| `f16 f32 f64` | |
| `c.char c.schar c.uchar c.short c.ushort c.int c.uint c.long c.ulong c.longlong c.ulonglong` | C types whose spelling matters to the backend; sizes come from the target |
| `ptr<T>` with flags `nullable`, `const`, `volatile`, `many` | `ref T` is `ptr<T>` not nullable, not many; `T*` is nullable and many |
| `slice<T>` with flag `const` | pointer and `i32` length; `slice<u8> const text` is a `string`, the same value marked as text for projections and diagnostics |
| `array<T, N>` | value array |
| `fn(sig)` | function pointer; `sig` = calling convention, parameters, return, variadic |
| `closure(sig)` | function pointer and a context of two words, the second a `u64` |
| `dyn<I>` | self pointer and table pointer; one pointer when `I` is `thin` |
| `optional<T>` | |
| `result<T, E>` | `E` is an error set or `anyerror`; `T` may be `void` |
| `errorset{names}`, `anyerror` | |
| `errorset(param E)` | the error set of a type parameter constrained to `struct, Enum`; `Lowered` only, instantiation replaces it by the `errorset` of its argument's member names |
| `struct S<args>`, `enum E`, `union U`, `opaque O` | references to declarations |
| `param T` | a type parameter; `Lowered` only |
| `unknown "Name"` | a type the binding could not resolve, with the name written in the source; only in a hook view ([below](#compilation-hooks)) |
| `comptime.type`, `comptime.typeinfo` | comptime-only handles to a type: `System.Type` and `TypeInfo`; laid out with the size and alignment of a pointer ([below](#comptime)) |

Parameter passing modes are part of the signature: `value`, `ref`, `ref.readonly`, `out`. A
parameter with a mode other than `value` has a pointer type in the IR: `ref T` and `out T` are
`ptr<T>`, `ref readonly T` and `in T` are `ptr<T> const`, never nullable or many. The body reads
and writes through it with a deref place (`(*%0)`), and a caller passes `addr` of the argument's
place. The mode is kept beside the type for diagnostics, for `out` definite assignment, and for
projections; the C backend ignores it.

- `this` of an instance method is the first parameter, named `this`, with mode `ref` and type
  `ptr<S>`, or mode `ref.readonly` and type `ptr<S> const` for a `readonly` method or a member of a
  `readonly struct`.
- A `ref` local is a local of type `ptr<T>` (`const` for `ref readonly`) assigned with `addr`.
- A `ref` return has a return mode in the signature, `ref` or `ref.readonly`, and returns
  `ptr<T>`.

Pointer operations:

| Source | IR |
|---|---|
| `p + n`, `p - n`, `n + p` on `T*` | `binop add` or `sub` with the pointer first and an `isize` operand (the frontend converts `n` with `cast int.int wrap`), scaled by the element size as in C |
| `p - q` | `binop sub` of two pointers of the same type, giving `isize` elements |
| `p == q`, `!=`, `<`, `<=`, `>`, `>=` | `binop eq ne lt le gt ge` on two pointers of the same type, or a pointer and `const null` |
| `p[i]` | the pointer `p + i` into a temp, then the place `(*%t)` |
| `p->f` | the place `(*%p).field(n)` |
| `sizeof(T)`, `Unsafe.SizeOf<T>()` | `sizeof T`, of type `i32` |
| `typeof(X)` | the constant `const comptime.type type X` |
| `typeof(A) == typeof(B)`, `!=` | `binop eq` or `ne` on the two type constants |
| `Unsafe.SkipInit(out x)` | `x = undef T`, an assignment the C backend writes as nothing |
| `Unsafe.BitCast<TFrom, TTo>(v)` | `cast bitcast` to `TTo`; types of different sizes are `CD2012`, reported by instantiation once both are concrete |
| `new T()` on a type parameter with `new()` | `call new(param T)`, of type `param T`: instantiation calls the parameterless constructor `T` declares, as the frontend lowers `new S()`, or writes the zero constant of `T` when it declares none |

Pointer operations have no mode and no safety check: an offset outside the object is illegal
behavior that is not detected.

Slices, stack memory and optionals:

| Source | IR |
|---|---|
| `new Span<T>(p, n)`, `new ReadOnlySpan<T>(p, n)` | `aggregate slice<T>(p, n)` (`slice<T> const` for a read-only span): the pointer as `ptr<T> nullable many` and the `i32` length |
| `default(Span<T>)`, `[]` to a span | `const slice<T> {null, 0}` |
| `s[a..b]`, `s[a..]`, `s[..b]`, `s[^k..]`, `s.Slice(a, n)`, `s.Slice(a)` on a slice or array place | `slice(place, start, end)`, `start` and `end` as `i32`: `^k` is `len place` minus `k`, an omitted start is `0`, an omitted end is `len place`, `Slice(a, n)` ends at `a + n` (`binop add default`) |
| `s[^k]` | the place `place[len place - k]` |
| a static array or inline array converted to `Span<T>` or `ReadOnlySpan<T>` | `slice(place, 0, N)` over the array's place, so the slice points at its storage |
| a collection expression converted to `Span<T>` or `ReadOnlySpan<T>` | a `temp` local of type `array<T, N>` assigned an `aggregate` of the elements (a constant when every element is constant), then `slice(%arr, 0, N)` |
| `fixed (T* p = s)` over a span | `cast slice.ptr` |
| a `string` converted to `ReadOnlySpan<byte>`, or back | `cast bitcast` between `slice<u8> const text` and `slice<u8> const` |
| `a == b`, `a != b` on strings, and a string constant pattern | `intrinsic text.eql(a, b)` of type `bool`, negated by `unop not` for `!=` |
| `s.Bytes` | `cast bitcast` to `slice<u8> const` |
| `s.Slice(start, count)` | `slice(s, start, start + count)` with `binop add default` |
| a switch expression whose arms match nothing | `panic` with "no switch arm matched", where Roslyn's graph throws |
| `foreach (var r in s)` over a string | an `i32` offset local from `0`; while `offset < len s`, `intrinsic utf8.next(s, addr.mut %offset)` gives the scalar as `i32` and advances the offset; the `Rune` is `aggregate struct System.Text.Rune(scalar)` |
| `foreach` over a value whose `GetEnumerator()` gives an enumerator | `call` of `GetEnumerator` into a `temp`; a loop that leaves when `call MoveNext` gives `false` and assigns the loop variable from `call get_Current`; when the enumerator implements `IDisposable`, its `Dispose` is a deferred body of the loop, as for `using` |
| `fixed (T* p = a)` over a static array | `addr.mut a[0]` then `cast ptr.ptr` |
| `stackalloc T[N]` with a constant `N` outside every loop, with or without an initializer | a `temp` local of type `array<T, N>` assigned the zero constant of its type, the initializer's `aggregate`, or `undef` under `[SkipLocalsInit]`, as `Unsafe.SkipInit` is; then `addr.mut %arr[0]` and `cast ptr.ptr` to `T*` |
| `stackalloc T[n]` with a run-time `n`, or any `stackalloc` inside a loop | `alloca T, n, init`: `n` converted to `usize` with `cast int.int default`, `init` `zero`, or `undef` under `[SkipLocalsInit]` |
| `x.HasValue`, `x != null`, `x is not null` | `haspayload x`, negated by `unop not` for `== null` and `is null` |
| `x.Value`, and a cast from `T?` to `T` | the place `x.payload(0)` |
| `x.GetValueOrDefault()`, `x.GetValueOrDefault(d)` | `branch` on `haspayload x`: one block copies `x.payload(0)`, the other the zero constant of `T` or `d` |
| `new T?(v)`, a conversion from `T` to `T?` | `optional.some v` |
| `null` or `default` of `T?` | `optional.none T` |

- The payload of an optional is variant `0`. `?.` and `??` reach the IR already expanded by
  Roslyn into these forms; lifted operators are expanded by the frontend
  ([frontend-csharp.md](frontend-csharp.md#lowering-bodies)).
- `slice` takes a slice or array place and gives a slice of the same element type (`const` when
  the place's slice is `const` or the destination is a read-only span) over the elements
  `start` to `end` excluded.
- `alloca` gives `ptr<T> nullable many` to `count` elements of fresh stack memory that lives
  until the function returns. `init` is `zero`, `undef` or `fill`; only the core writes `fill`
  ([core-passes.md](core-passes.md#8-debug-instrumentation)).
- The array local of a collection expression lives for the whole body, with no `live` and
  `dead`: one storage per source expression, reused by every evaluation of it, as in C#. A
  constant `stackalloc` outside every loop is such a local too; inside a loop it is `alloca`, so
  each evaluation gets new memory as in C#.

### Declarations of types

```
Struct   name, namespace, partial, declaring, type params,
         fields (name, type, attributes, [Bits n]),
         layout: c | c.packed(n) | auto | explicit(offsets), min size, export name,
         computed: size, alignment, field offsets (Final)
Enum     name, namespace, partial, declaring, backing integer type,
         members (name, value, attributes), exhaustive flag, export name
Union    name, namespace, declaring, interface, members (struct types),
         computed: tag type, payload size, alignment, member tags
Interface name, namespace, partial, declaring, type params, methods (signature, has default body),
         static members, extends, thin flag: the `dyn` of the interface is one pointer, as the
         form of a C table says ([projection.md](projection.md#tables))
Opaque   name
```

The member tags of a `Union` are numbered from 1 in the order of its members; tag 0 is the zero
value, which holds no member (D364).

Untagged C unions are structs with explicit layout and every offset `0`.

`namespace` is the namespace that declares a source type, dotted, empty for the global namespace and
for a declaration with no source, and that of the outermost type for a nested one. `partial` marks a
type declared `partial`, and `declaring` names the struct or interface declaration a nested type is
declared in. The `Span` of a type declaration is where its name is written, in the first file of a
partial type. They answer `Namespace`, `Partial`, `DeclaringType` and `Location` of `TypeInfo`
([../language/comptime.md](../language/comptime.md#comptime-only-values)), which the `Key` cannot: a
nested type's key does not say where the namespace ends.

## Globals

```
Global   name, type params, type, mutable, thread-local,
         initializer (constant | comptime Function<args> | none),
         linkage (internal | export(name, weak?) | extern), section, alignment
```

An `extern` global has no initializer and is defined elsewhere (C or the linker). Every other
global has a constant initializer in `Instantiated` and later. A comptime initializer, `Lowered`
only, names a function without parameters that returns the global's value; the core replaces it
by the constant of the result.

The static field of a generic struct exists once per type arguments, as in C#: its global declares
the struct's type parameters, a place names it with arguments (`global Cache.Size<param T>`), and
instantiation makes one global per list of arguments, as it does for functions. Its initializer
function declares the same type parameters and is named with them. A `weak` export, of a global or a
function, is a definition that a strong one of the same name replaces.

## Functions

```
Function  name, type params, params (name, type, mode, noalias, comptime, attributes), return type,
          calling convention, linkage (internal | export(name, weak?) | extern | c.macro(text, template?)),
          section, inline (default | always | never), safety override, attributes,
          body (optional)
Body      locals, blocks; the entry is the first block
Local     id, name (optional), type, kind (param | user | temp), span
Block     id, statements, terminator
```

### Places, operands and values

```
Place    := local | global<args> | Place.field(i) | *Operand | Place[Operand] | Place.payload(variant)
Operand  := copy Place | const Constant | fnref Function<args> | undef Type
Rvalue   := Operand
          | binop(op, mode, Operand, Operand)
          | unop(op, mode, Operand)
          | cast(kind, mode, Operand, Type)
          | addr(Place, mutable?)
          | aggregate(Type, Operand...)
          | optional.some(Operand) | optional.none(Type)
          | result.ok(Type, Operand) | result.err(Type, Operand)
          | union.make(Type, member, Operand)
          | closure.make(Function<args>, Operand context)
          | dyn.make(Impl, Operand self)
          | len(Place) | tag(Place) | haspayload(Place) | err(Place) | errcode(Operand)
          | slice(Place, Operand start, Operand end)
          | alloca(Type, Operand count, init)
          | sizeof(Type) | alignof(Type) | offsetof(Type, field)
          | call(Callee, Operand...)
          | intrinsic(name, Operand...)
          | comptime(Function<args>, Operand...)   Lowered only
```

- `op` on integers: `add sub mul div rem shl shr and or xor eq ne lt le gt ge neg not bitnot`;
  signedness comes from the operand type. On floats: `fadd fsub fmul fdiv frem fneg feq fne flt
  fle fgt fge`. `not` is on `bool` only.
- `mode` for integer `add sub mul neg` and the casts `int.int` and `float.int`:
  `default` (Lowered and Instantiated only), `trap` (always checked; what a C# `checked` context
  gives), `wrap` (what `unchecked` gives; saturating for `float.int`), `assume` (illegal behavior
  assumed impossible, never written by the core for arithmetic). The core rewrites `default` to `trap` or `wrap` by build mode and safety
  overrides. Other operations have no mode.
- `cast kind`: `int.int`, `int.float`, `float.int`, `float.float`, `int.enum`, `enum.int`,
  `ptr.int`, `int.ptr`, `ptr.ptr`, `bitcast`, `slice.ptr`, `enum.error`, `error.enum`,
  `error.error`, `dyn.up`. `dyn.up` turns an interface value into one of an interface its interface
  extends by loading, from the table the value holds, the pointer that table keeps to the same
  implementation's table for the extended interface. `slice.ptr` gives the pointer a slice
  holds, as `ptr<T> nullable many` (`const` for a `const` slice). `ptr.ptr`, `ptr.int` and
  `int.ptr` also take a `fn(sig)` on either side, as C# casts `delegate*` to another `delegate*`,
  to `void*` and to `nint` and back, so a function loaded at run time gets its type.
- `closure.make` names its function with type arguments, as `call` does: the lambda of a generic
  method declares the method's type parameters and is given them as `param` types. The function's
  first two parameters receive the two words of the context. A pointer operand is the first word
  and the second is zero; an operand of a struct of two fields, as a `Handle<T>`, gives one word
  from each.
- `Callee`: `direct(Function<args>)`, `indirect(Operand)` for function pointers, `new(param T)`
  (Lowered only, resolved by instantiation),
  `closure(Operand)`, `dyn(Operand, method)`, `union(Operand, method)` (Lowered only, lowered by
  the core into a `switch` on the tag), `constrained(param T, Interface.method, mode)` (Lowered
  only, resolved by instantiation), where `mode` is given only for an operator or conversion method
  of an operator interface: when instantiation resolves the call to a primitive's implementation,
  it writes the `binop`, `unop` or `cast` of that primitive with this mode, and for any other
  implementation it drops the mode and calls it.
- A function with linkage `c.macro` has no body; `text` is the macro's name, or with `template`
  its template. A `direct` call of it is written by the backend as the macro, with the C spelling
  of the instance's type arguments.
- Constants: integers (128 bits of two's complement with a type, the widest IR integer), floats (bit pattern), `bool`, `null`,
  bytes (static data, with or without NUL), aggregates, pointers to globals with an offset,
  function references, error codes, `undef`, and types: `type X`, of type `comptime.type` or
  `comptime.typeinfo`, whose `X` instantiation substitutes like any type.
- `binop eq` and `ne` on two `comptime.type` or two `comptime.typeinfo` operands compare the types;
  once both are concrete, instantiation folds them to a `bool` constant. A `cast bitcast` from a
  `param T` value is verified only in `Instantiated`, after the branches folded away are gone.

Errors and results:

- A value of type `errorset{names}` or `anyerror` is one error. The frontend writes
  `errorset(E)` for an enum `E` used as a set: `errorset` of its member names, sorted ordinally.
  `error.Name` constants are symbolic (`const errorset{A, B} error A`) in every stage; the
  numbers come from the `errorname` items the core adds in `Final`
  ([core-passes.md](core-passes.md#4-error-codes)). An error value is never the success code `0`.
- `cast enum.error` turns a value of an enum `E` into the error of the same member name, typed
  `errorset(E)`; `cast error.enum` turns an `errorset(E)` value back into the member of `E` with
  that name. Neither looks at the enum's declared values. A value of a non-exhaustive `E` that
  names no member gets a `check enum` before `enum.error`.
- `cast error.error` changes the set of an error value to a set that contains all its names, or
  to `anyerror`; the core rejects any other target. It changes no bits.
- `errcode` gives the `u16` code of an error value; it is valid only in `Final`.

| Source | IR |
|---|---|
| a `T` converted to `Result<T>` or `Result<T, E>` | `result.ok type v` |
| `default` of a result type, `return default;` | `result.ok type` with the zero constant of `T`; `result.ok type` with no operand when `T` is `void` |
| an `E` converted to `Result<T, E>` | `cast enum.error`, then `result.err type e`; a constant member folds to an `error` constant |
| `Fail(e)` | `cast enum.error`, then `cast error.error` to `anyerror`: the corelib `Error` is `anyerror` |
| `Error` converted to `Result` or `Result<T>` | `result.err type e` |
| `r.IsError` | `haspayload r`, then `unop not` |
| `r.Value` | the place `r.payload(0)` |
| `r.Error` on `Result<T, E>` | `err r`, then `cast error.enum` to `E` |
| `r.Error` on `Result` or `Result<T>` | `err r`, which is already `anyerror` |
| `r.TryGet(out v, out e)` | `trace.save`; `branch` on `haspayload r`; success: `v` gets `r.payload(0)`, the result is `true`; error: `v` gets the zero constant of `T`, `e` gets `r.Error` as above, `trace.restore`, the result is `false` |
| `r.Catch(d)` | `trace.save`; `branch` on `haspayload r`; success: `r.payload(0)`; error: `trace.restore`, then `d` |
| `r.Try()` in a function returning `result<U, F>` | `branch` on `haspayload r`; success: `r.payload(0)`; error: `err r`, `cast error.error` to `F` (or `anyerror`), the deferred bodies, `trace.push`, `return result.err` |
| `error.Name` | `intrinsic error.name(e)`, of type `slice<u8> const`; the core replaces it by an index into the name table |
| `PrintErrorTrace()` | the statement `intrinsic trace.print()` |
| `StackTrace.Capture(frames)` | `intrinsic stack.capture(frames)` of type `i32`, the return addresses of the caller written to the span as a panic records them, and the count; `0` where stack traces are off |
| a cast between pointers to types of different alignment | `intrinsic ptr.aligned(pointer, alignment)` of type `bool` and a `check` that panics with `incorrect alignment`; at comptime the pointer counts as aligned |
| `value == null` and `value != null` on an interface value, a delegate or a function pointer | `intrinsic dyn.isnull(value)` of type `bool`, true when the table, the function or the pointer is null, negated for `!=`; a call through one is preceded by it and a `check` that panics with `null call` |
| `StackTrace.BuildId()` | `intrinsic stack.buildid()` of type `u128`, the build identifier, which only the C backend knows |
| `EqualityComparer<T>.Default.Equals(x, y)` | `intrinsic value.eql(x, y)` of type `bool`; `EqualityComparer<T>.Default` itself is the empty aggregate |
| `EqualityComparer<T>.Default.GetHashCode(obj)` | `intrinsic value.hash(obj)` of type `i32` |
| an error from `Main`, in the synthetic entry point only | the statement `intrinsic error.report(name)`, with `name` a `slice<u8> const`: writes `error: <name>` and the trace block to standard error ([backend-c.md](backend-c.md#output-of-an-error-from-main)) |

- On a `result` place, `haspayload` is true on success and `payload(0)` is the `T`; `err` gives
  the error, typed with the result's error set. A `result` of one type never converts to another
  except through these reads, as `Try` does.

### Statements and terminators

```
Statement   := Place = Rvalue
             | call(Callee, Operand...)                 result discarded
             | intrinsic(name, Operand...)               an intrinsic of type void
             | check(kind, Operand condition, message)  Final only
             | live(local) | dead(local)                scope of a local's storage
             | fill.undef(Place)                        Debug 0xAA fill
             | trace.push                               record the statement's span in the error return trace
             | trace.save(local) | trace.restore(local)  save and restore the trace length around handled errors
Terminator  := goto Block
             | branch Operand ? Block : Block
             | switch Operand [constant -> Block]... default Block
             | return Operand?
             | unreachable(mode)                        default (Lowered and Instantiated), trap or assume
             | panic(Operand message)
```

Every statement and terminator has a span. `check` kinds are listed in
[core-passes.md](core-passes.md#7-safety).

`Defer`, `ErrDefer`, `using` and `Try` do not exist in the IR: the frontend copies deferred bodies
onto every exit edge of their scope and expands `Try` into a test, the error-path deferred
bodies, and a `return`. Each backend and the interpreter therefore never deal with them.

### Comptime

- A parameter flagged `comptime` is a `[Comptime]` parameter: an ordinary parameter, read by the
  body like any other, whose argument must be a constant once the caller's instance is folded
  (`CD4003`). Instantiation removes it from the instance's signature, starts the entry block with
  `local = const value`, and folds through it; the call drops the argument. The instance key
  holds the constants after the type arguments, in the order of the parameters, and so does
  `cdelta.TypeArgs`.
- `comptime(Function<args>, Operand...)` is a comptime region. Its function declares the type
  parameters of the function it sits in, given explicitly as `args`, and takes as parameters
  exactly the `[Comptime]` parameters it reads, passed as operands. Instantiation evaluates it
  and replaces it by the constant of its result.
- A `comptime.typeinfo` value is a handle to the type it describes, the constant
  `const comptime.typeinfo type X`; `TypeInfo.Of<T>()` is that constant with `param T`. Its members
  are intrinsics, folded by instantiation when the handle is a constant and run by the
  interpreter otherwise:

| Intrinsic | Result |
|---|---|
| `typeinfo.kind(t)` | `enum TypeKind` |
| `typeinfo.name(t)`, `typeinfo.namespace(t)` | `slice<u8> const` |
| `typeinfo.partial(t)` | `bool` |
| `typeinfo.declaring(t)` | `optional<comptime.typeinfo>` |
| `typeinfo.location(t)` | `struct SourceLocation` |
| `typeinfo.size(t)`, `typeinfo.alignment(t)` | `i32` |
| `typeinfo.signed(t)`, `typeinfo.flags(t)` | `bool` |
| `typeinfo.length(t)` | `i32` |
| `typeinfo.fields(t)`, `typeinfo.members(t)`, `typeinfo.attributes(t)`, `typeinfo.methods(t)` | `slice` of `FieldInfo`, `EnumMemberInfo`, `AttributeInfo` or `MethodInfo`, `const` |
| `typeinfo.typeargs(t)` | `slice<comptime.typeinfo> const` |
| `typeinfo.element(t)` | `comptime.typeinfo` |
| `typeinfo.implements(t, i)` | `bool`, with `i` the `type` of an interface |
| `typeinfo.implementation(t, i)` | `slice` of `MethodInfo`, `const` |
| `methodinfo.as(m, type D)` | the delegate constant of `MethodInfo.As<D>()` |
| `attribute.is(a, type A)` | `bool`, with `a` an `AttributeInfo` and `A` the type of its class; a generic struct named without type arguments matches every construction of it |

- `FieldInfo`, `EnumMemberInfo`, `AttributeInfo`, `ArgumentInfo`, `ParameterInfo` and
  `MethodInfo` are ordinary corelib structs, whose `Type` fields are `comptime.typeinfo`; a
  `MethodInfo` also holds the `TypeInfo` that declares it and its index in that type's `Methods`,
  and an `ArgumentInfo` a pointer to its constant in comptime memory, which `Value<T>()` reads
  after comparing `T` with its `Type`.
- `Builtin.*`, `Embed` and `CompileError` are intrinsics, folded by instantiation and answered the
  same way by the interpreter:

| Intrinsic | Result |
|---|---|
| `builtin.os`, `builtin.arch`, `builtin.abi`, `builtin.mode`, `builtin.endian` | `enum Os`, `enum Arch`, `enum Abi`, `enum BuildMode`, `enum Endian` |
| `builtin.pointersize` | `i32` |
| `builtin.linklibc`, `builtin.istest`, `builtin.safetychecks` | `bool`; `safetychecks` for the function it is in |
| `builtin.option(type T, name)` | `T`, with `name` a `slice<u8> const` |
| `builtin.comptimeallocator` | `dyn<interface IAllocator>`, interpreter only |
| `embed(path)` | `slice<u8> const` over an internal global holding the file's bytes |
| `compile.error(message)`, `compile.error(message, location)` | `void`, a statement; `location` is a `struct SourceLocation` |

- `Interlocked` and `Volatile` lower to intrinsics over the address of the value, all sequentially
  consistent: `atomic.load(p)`, `atomic.store(p, v)`, `atomic.exchange(p, v)`,
  `atomic.cas(p, comparand, v)`, `atomic.add(p, v)`, `atomic.sub(p, v)`, `atomic.and(p, v)`,
  `atomic.or(p, v)` and `atomic.fence()`. `add` and `sub` give the new value, `exchange`, `cas`,
  `and` and `or` the value before, as `Interlocked` gives them; the interpreter refuses them
  (`CD4010`).
- A type is comptime-only when it is `comptime.type` or `comptime.typeinfo`, or contains one.
- The `Location` of a declaration, a field or a method is its `Span`, as a `SourceLocation` whose
  `Path` is the display path of its source file, and is empty for a declaration with no span.

### Compilation hooks

A compilation hook is a function with the attribute `cdelta.CompilationHook`. The core runs it in
the interpreter like a comptime initializer, with arguments it builds itself:

- `Compilation` is a corelib struct. Its `Types` is a constant slice of `comptime.typeinfo`, one
  per struct, enum, union and interface declaration of package `0` with `Source` origin, so a
  delegate, which declares no type in the IR, is not listed, in the order of its source files and
  then of their spans, nested types after the type that holds them. Its `Inputs` is a constant
  slice of `InputInfo` whose `Path` is the item as written in the project and whose `Contents` is
  an internal global holding the file's bytes, as `embed` makes.
- `SourceOutput` and `DiagnosticOutput` are corelib structs with no fields, comptime-only like
  `comptime.typeinfo`, so no run-time code holds one.

| Intrinsic | Result |
|---|---|
| `compilation.references(t)`, `compilation.references(m)` | `slice` of `ReferenceInfo`, `const`, with `t` a `comptime.typeinfo` and `m` a `MethodInfo` |
| `hook.add(name, source)` | `void`, a statement; `name` and `source` are `slice<u8> const` |
| `hook.report(id, severity, location, message)` | `void`, a statement; `severity` is `enum Severity`, `location` a `struct SourceLocation` |
| `input.at(input, line, column)` | `struct SourceLocation`, with `input` a `struct InputInfo` and `line` and `column` `i32` |

`References` of `Compilation` lowers to `compilation.references`, `Add` of `SourceOutput` to
`hook.add`, `Report` of `DiagnosticOutput` to `hook.report`, and `At` of `InputInfo` to `input.at`.
The interpreter collects what `hook.add` and `hook.report` give, in order, as the output of the hook;
anywhere but under a hook the three are `CD4010`, and in code that runs they are `CD4005`. A line or a
column below 1, or past the end of the input or of its line, is illegal behavior, a panic of the
evaluation.

A hook with a `SourceOutput` runs over a **hook view**: a `Lowered` module with the module attribute
`cdelta.HookView`, which the frontend lowers from the first binding, before the hooks' sources
exist ([frontend-csharp.md](frontend-csharp.md#hook-view)). It holds every type declaration of
package `0`, the methods comptime reflection lists for them, the bodies of the hooks and of what
they reach, and the modules of the packages it references, as a build of it would. `unknown` is
valid only in a hook view, as a field, parameter or return type; it has the kind `Unknown`, its
name is its `Name`, and reading any other member of its `TypeInfo` is `CD4010`. A hook with only a
`DiagnosticOutput` runs over the ordinary `Lowered` module of the package, where no `unknown`
remains.

## Impls and dispatch

```
Impl     struct S<args>, interface I<args>, method -> Function
```

`dyn.make(Impl, self)` takes the table of an `Impl`; the constant `dyn Impl, &global` is the same
value over a global, as comptime results need. The core emits one table global per `Impl`
used by a `dyn`. `[Union]` interfaces do not use tables. Each member of a `union` has an `Impl` of
the union's interface, and a call on a union value uses the callee `union(p, method)`: `p` is a
`ptr<union U>` (`const` for a `readonly` method), `method` the index in the interface as for
`dyn`. The core lowers it into a `switch` on `tag (*p)` whose case for member `k` calls the
`Impl` method of that member with `this` set to `addr (*p).payload(k)`.

A default method body of `I<T...>` is a function generic over the interface's type parameters and
the implementer: `fn I.M<type T..., type Self: I<T...>>(this: ptr<param Self>, ...)`, named by the
`default` of the interface method. A call on `this` inside it is `constrained(param Self,
I.method)`. An `Impl` of `struct S` for `I<A...>` that does not override `M` lists `M = I.M<A...,
struct S>`.

The receiver passed to a default method depends on how the call reaches it, as in C#, where a
generic call on a struct reaching a default method boxes a copy:

| Call | `this` | A mutation persists in |
|---|---|---|
| `constrained` on a value, resolved to a default | `addr` of a `temp` copy of the receiver | nothing |
| `constrained` on the `this` of a default function | that `this` | the same copy |
| `dyn` | the object the `dyn` points at, through the table's thunk | the object |
| `union` | `addr (*p).payload(k)` | the union |

Instantiation inserts the copy when it resolves a `constrained` callee to a default method.

## Attributes

```
Attribute  name (namespaced: cs.Obsolete, cdelta.Export, ann.out, proj.cs.name), type,
           arguments (positional and named constants)
```

The type is present when the attribute class is declared outside the corelib: a `struct` with no
fields named by the class, with the attribute's type arguments, which comptime reflection reads as
`AttributeInfo.Type`. It is printed after the name: `#[cs.Game.OnAttribute : struct
Game.OnAttribute<struct Game.Hit>]`. The struct is never used as a value, so no backend emits it.

An argument is printed as an optional `name=` and a typed constant; a string is a `bytes`
constant of type `slice<u8> const`: `#[cdelta.Doc(slice<u8> const bytes "Opens a file.")]`.

The IR never interprets an attribute it does not own; the namespace says who does. This is how
annotations travel from any frontend to the projections without new IR constructs
([annotations](#annotations)).

## Text format

```
module Hello stage final target x86_64-linux-gnu

source 1 "$ROOT/samples/hello/src/Program.csz" "src/Program.csz"

struct Hello.Vec2 layout c size 8 align 4 @1:3:8 {
  X: f32 @0
  Y: f32 @4
}

fn "Hello.Vec2.Dot(Hello.Vec2)"(this: ref.readonly ptr<struct Hello.Vec2> const, other: struct Hello.Vec2) -> f32 @1:7:27 {
  local %0 this: ptr<struct Hello.Vec2> const param
  local %1 other: struct Hello.Vec2 param
  local %2: f32 temp
  local %3: f32 temp
  local %4: f32 temp
bb0:
  %2 = binop fmul copy (*%0).field(0), copy %1.field(0)  @1:7:47
  %3 = binop fmul copy (*%0).field(1), copy %1.field(1)  @1:7:47
  %4 = binop fadd copy %2, copy %3                       @1:7:47
  return copy %4                                         @1:7:47
}
```

The invariant `Parse(Print(m))` equals `m` is tested on every golden file, and
`Print(Parse(text))` equals `text` for every text the printer produced.

### Lexical rules

- One declaration header, field, local, statement or terminator per line. `//` starts a comment
  to the end of the line; the printer writes none.
- Indentation is two spaces per level; the parser ignores whitespace other than line ends.
- A **reference** (a key) is written bare when it matches
  `[A-Za-z_][A-Za-z0-9_]*(\.[A-Za-z_][A-Za-z0-9_]*)*` and is not a keyword of this grammar,
  otherwise as a string.
- A **string** is `"..."` with the escapes `\"`, `\\`, `\n`, `\t` and `\xHH`; every byte
  outside printable ASCII is written `\xHH`. Strings hold UTF-8 bytes.
- Integers are decimal with an optional `-`; float constants are bit patterns in hexadecimal.
- A **span** is `@file:line:column` and ends the line it belongs to.
- A declaration whose name differs from its key carries ` name "<name>"` after its key, so the
  text keeps both.
- Locals are `%n`, blocks `bbn`, both numbered from `0` by their index.

### Grammar

```
module      = "module" ref "stage" stage ["target" triple] NL {mattr} {item}
stage       = "lowered" | "instantiated" | "final"
mattr       = "#![" attr "]" NL
attrs       = {"#[" attr "]" NL}
attr        = ref [":" type] ["(" [aarg {"," aarg}] ")"]
aarg        = [ident "="] constant

item        = source | package | cimport | struct | enum | union | interface | opaque | global
            | function | impl | errorname
source      = "source" int string string NL
package     = "package" int string NL
cimport     = "cimport" int "{" NL {("header" | "define" | "include") string NL} "}" NL
origin      = "origin" ( "source" "(" ident ")" | "cheader" "(" int "," string ")"
                       | "clibrary" "(" string "," string ")" | "synthetic" )

struct      = attrs "struct" ref [tparams] [nspace] [layout] ["size" int "align" int] ["minsize" int]
              ["export" "(" string ")"]
              [origin] span "{" NL {field} "}" NL
nspace      = "namespace" string ["partial"] ["in" type] | "partial" ["in" type] | "in" type
layout      = "layout" ("c" | "c.packed" "(" int ")" | "auto" | "explicit")
field       = attrs ident ":" type ["bits" int ["at" int]] ["@" int] [span] NL
enum        = attrs "enum" ref [nspace] ":" type ["exhaustive"] ["export" "(" string ")"] [origin] span "{" NL {attrs ident "=" int NL} "}" NL
union       = attrs "union" ref [nspace] "of" type ["tag" type "size" int "align" int] span "{" NL {type ["=" int] NL} "}" NL
interface   = attrs "interface" ref [tparams] [nspace] ["thin"] ["extends" type {"," type}] span "{" NL {imethod} "}" NL
imethod     = ["static"] "fn" ident sig ["default" ref] NL
opaque      = attrs "opaque" ref [origin] span NL
global      = attrs "global" ref [tparams] ":" type {gflag} ["=" (constant | "comptime" ref [targs])]
              [origin] span NL
gflag       = "mutable" | "threadlocal" | linkage | "section" string | "align" int
function    = attrs "fn" ref [tparams] "(" [param {"," param}] ["," "..."] ")" "->" [pmode] type
              {fflag} [origin] span (body | NL)
param       = {"#[" attr "]"} ident ":" ["comptime"] ["noalias"] [pmode] type
pmode       = "ref" | "ref.readonly" | "out"
fflag       = "cc" conv | linkage | "section" string | "inline" ("always" | "never")
            | "safety" ("on" | "off")
linkage     = "internal" | "export" "(" string ")" ["weak"] | "extern" | "c.macro" ["template"] string
conv        = "default" | "cdecl" | "stdcall" | "fastcall" | "thiscall" | "vectorcall"
impl        = "impl" ref "=" type ":" type "{" NL {ident "=" ref [targs] NL} "}" NL
errorname   = "error" ident "=" int NL

tparams     = "<" tparam {"," tparam} ">"
tparam      = "type" ident [":" constraint {"," constraint}]
constraint  = type | "struct" | "unmanaged" | "new" | "refstruct"
targs       = "<" targ {"," targ} ">"
targ        = type | constant

type        = "void" | "noreturn" | "bool" | int-type | "isize" | "usize" | "f16" | "f32" | "f64"
            | "c." ident
            | "ptr" "<" type ">" {"nullable" | "const" | "volatile" | "many"}
            | "slice" "<" type ">" ["const" ["text"]]
            | "array" "<" type "," int ">"
            | "fn" sig | "closure" sig
            | "dyn" "<" type ">"
            | "optional" "<" type ">"
            | "result" "<" type "," type ">"
            | "errorset" "{" ident {"," ident} "}" | "errorset" "(" "param" ident ")" | "anyerror"
            | ("struct" | "interface") ref [targs] | ("enum" | "union" | "opaque") ref
            | "param" ident | "comptime.type" | "comptime.typeinfo" | "unknown" string
int-type    = "i8" | "i16" | "i32" | "i64" | "i128" | "u8" | "u16" | "u32" | "u64" | "u128"
sig         = "(" [[pmode] type {"," [pmode] type}] ["," "..."] ")" "->" [pmode] type ["cc" conv]

body        = "{" NL {local} block {block} "}" NL
local       = "local" lref [ident] ":" type ("param" | "user" | "temp") [span] NL
block       = bref ":" NL {stmt} term
stmt        = ( place "=" rvalue
              | "call" callee "(" [operand {"," operand}] ")"
              | "intrinsic" ident "(" [operand {"," operand}] ")"
              | "check" ckind operand string
              | "live" lref | "dead" lref
              | "fill.undef" place
              | "trace.push" | "trace.save" lref | "trace.restore" lref ) span NL
term        = ( "goto" bref
              | "branch" operand "?" bref ":" bref
              | "switch" operand "[" {constant "->" bref} "]" "default" bref
              | "return" [operand]
              | "unreachable" ("default" | "trap" | "assume")
              | "panic" operand ) span NL
ckind       = "bounds" | "null" | "optional" | "result.value" | "result.error" | "enum"
            | "align" | "divzero" | "overlap" | "argument"

place       = base {"." "field" "(" int ")" | "[" operand "]" | "." "payload" "(" int ")"}
base        = lref | "global" ref [targs] | "(" "*" lref ")"
operand     = "copy" place | "const" constant | "fnref" ref [targs] | "undef" type
constant    = type value
value       = int | "bits" hex | "true" | "false" | "null" | "undef" | "bytes" string
            | "{" [value {"," value}] "}" | "&" ref ["+" int] | "fn" ref [targs] | "error" ident
            | "type" type | "dyn" ref "," value
rvalue      = operand
            | "binop" op [mode] operand "," operand
            | "unop" op [mode] operand
            | "cast" castkind [mode] operand "to" type
            | ("addr" | "addr.mut") place
            | "aggregate" type "(" [operand {"," operand}] ")"
            | "optional.some" operand | "optional.none" type
            | "result.ok" type [operand] | "result.err" type operand
            | "union.make" type int operand
            | "closure.make" ref [targs] "," operand
            | "dyn.make" ref "," operand
            | ("len" | "tag" | "haspayload" | "err") place | "errcode" operand
            | "slice" place "," operand "," operand
            | "alloca" type "," operand "," ("zero" | "undef" | "fill")
            | ("sizeof" | "alignof") type | "offsetof" type int
            | "call" callee "(" [operand {"," operand}] ")"
            | "intrinsic" ident "(" [operand {"," operand}] ")"
            | "comptime" ref [targs] "(" [operand {"," operand}] ")"
callee      = "direct" ref [targs] | "indirect" operand | "closure" operand
            | "dyn" operand int | "union" operand int
            | "constrained" "param" ident type ident [mode] | "new" "param" ident
mode        = "default" | "trap" | "wrap" | "assume"
castkind    = "int.int" | "int.float" | "float.int" | "float.float" | "int.enum" | "enum.int"
            | "ptr.int" | "int.ptr" | "ptr.ptr" | "bitcast" | "slice.ptr" | "enum.error"
            | "error.enum" | "error.error" | "dyn.up"
```

- A field written `@n` has byte offset `n`: required for `layout explicit`, printed for every field
  that is not a bit-field in `Final`.
- A bit-field is written `bits w at b`: width `w` and offset `b` in bits from the start of the
  struct. `at` is printed for every bit-field in `Final` and never with `@`. In memory a field has
  a byte offset and, for a bit-field, a width and a bit offset.
- `bytes` constants have type `slice<u8> const` (the length excludes the terminating NUL),
  `ptr<u8> const nullable many`, whose data carries a terminating NUL, or `array<u8, N>`, which
  holds exactly its `N` bytes and no NUL, as the initializer of a global holding a file's bytes is.
- An aggregate constant lists the values of the fields, elements, `{ptr, len}` or `{value, has}` of its type in
  order; nested aggregates nest braces.
- The deref base takes a local only: a pointer held anywhere else is first copied into a temp.
- `dyn` and `union` callees name the method by its index in the interface, methods inherited
  through `extends` included; `union.make` names the member by its index in the union.
- The methods of an interface are indexed bases first: each base in `extends` order, with its own
  bases before it, depth first; a base reached twice keeps only its first position; then the
  interface's own methods in declaration order. A dispatch table follows the same order, so the
  table of an interface begins with the table of its first base.
- A `source` line gives the full path, then the display path: the path relative to its package
  root with `/` separators (with `..` segments for a file outside the root), prefixed with `<PackageName>/` for packages other than the one being
  built. Panic messages and traces use the display path; `#line` uses the full path. Golden tests
  replace the repository root in full paths with `$ROOT` before comparing.
- Declarations are printed in this order: sources, packages, cimports, then each table (structs,
  enums, unions, interfaces, opaques, globals, functions, impls, error names) sorted ordinally by
  reference as printed.

## Annotations

An annotation is an IR attribute in the `ann.` namespace that states a fact about a declaration
which its source language does not express: a pointer written back, a pointer and a count forming
one sequence, an owner, a borrowed or optional value, an error convention (D170). The vocabulary is
defined on IR concepts, never on the syntax of a language, so annotations of any frontend reach
every projection and plugin. An annotation adds only what the source cannot say, states a fact about
a declaration and never names a consumer; what the source already says is read from it, never
restated. A fact enters the vocabulary only when it also means something in C#, checked by writing
the C# form beside the CΔ one. The vocabulary below comes from the clean room, projections of real C
APIs written by hand, and holds facts only: how a language shows a fact is policy of its projection,
never IR (D170, D267).

The text of a doc comment is not an annotation: every frontend carries it as the attribute
`cdelta.Doc("text")`, which the export header writes as a C comment and the import stubs as a C#
doc comment.

Annotations come from three sources:

- comments of the source language, such as the doc tags of a C header;
- attributes in CΔ, where a CΔ type does not already say it, which is rare, since spans,
  `Result` and optionals carry most of these facts;
- an annotation manifest, a file beside the project that names declarations by their IR key
  (`sqlite3_open`, `MyLib.Parser.Parse(string)`) and so serves a header that cannot be edited and
  any language alike. A key of the package's own manifest that names no declaration is `CD6017`,
  so a manifest never goes stale silently; a manifest inherited from a dependency is checked by
  the dependency's build, and its keys that name nothing the consumer imports are skipped.

An annotation sits on a function, which covers its return, on a parameter, on a field or on a type.
Its arguments are named constants, never positional: a parameter or field as a string of its name,
or as an integer of its zero-based position when it has no name; a function as a function reference;
an enum as its type; a member as its value; a number as its integer or floating literal, so
`ann.default(value: 0.5)`; a null pointer as `null`; and a word of the table, such as `always`,
`next` or `nonzero`, as a string. In a doc tag or a manifest, names and words are written bare and a
string that is a value of its own, such as the prefix `type` of `ann.status`, in double quotes
(`ann.status(type: "Z_", success: zero)`). Only `success` of `ann.status` and `callback` of `ann.context` may be given more than
once, and its values form a list. Only what the declaration's types do not say is annotated: `const`
already says a pointer is read only, and an attribute the source language has, such as
`warn_unused_result`, is read from it.

| Annotation | On | Fact | In C# |
|---|---|---|---|
| `ann.out(when)` | pointer parameter | the callee writes it and never reads it; `when` is `success`, the default, or `always` | `out` |
| `ann.inout` | pointer parameter | the callee reads it, then writes it | `ref` |
| `ann.optional` | pointer parameter, field, return | null is allowed and means absent; on the receiver of a slot, the implementation is not called (D353) | `T?` |
| `ann.required` | pointer parameter, field, return | never null | a non-nullable reference |
| `ann.sequence(count, written)` | pointer parameter, field or return | the pointer and `count` are one sequence of elements of the pointee, bytes for `void`; `count` names a parameter or field, and for a return a parameter, its value after the call when it is `ann.out` (D352); when it names an `ann.inout` pointer, it goes in as the capacity and comes out as the count produced; `written`, optional, names an `ann.out` pointer that receives the count produced | `Span<T>`, `ReadOnlySpan<T>`, an array |
| `ann.enumerate(count, items, incomplete)` | function | called with `items` null, it writes the count to `count`; called again with room, it fills `items`; `incomplete`, optional, is the status returned when the room was too small | a method returning an array |
| `ann.text(depth)` | `char` pointer or array, field | UTF-8 text ending at the first NUL, or of the length of its `ann.sequence` with no NUL required; `depth` 1 says it of the elements of a pointer to pointers | `string` |
| `ann.enum(type)` | integer parameter, field, return | the integer holds one member of the enum `type` | that enum |
| `ann.bool` | integer parameter, field, return | the integer is a boolean, zero false | `bool` |
| `ann.id` | integer parameter, field, return | the integer identifies something and is never computed with | a struct of its own |
| `ann.default(value)` | parameter, field | the value a caller passes when it has no reason to choose | a default argument or initializer |
| `ann.flags(type)` | integer parameter, field, return; enum | the integer holds bits of the members of `type`; on an enum, its members are bits | a `[Flags]` enum |
| `ann.chain(tag, next)` | struct | the struct begins a chain of structs that extend it: `tag`, a field, identifies each struct of the chain, and `next`, a pointer field, links the following one | a builder or a chained interface |
| `ann.tag(value)` | struct | the value its chain's `tag` field holds | a constant of the struct |
| `ann.size(field)` | struct | the integer field `field` holds the size of the struct in bytes, so a newer version of the library knows which of its fields the caller has | a field the type fills itself |
| `ann.owned(release)` | return, `ann.out` parameter, field | the caller owns the value and ends it once with the function `release`, or, on a slot of a table, with the slot `release` of the same table value that gave it (D352) | `IDisposable` |
| `ann.owner(value, release)` | struct | the struct pairs `value` with `release`, a function pointer field that ends it | `IDisposable` |
| `ann.consumes` | pointer parameter | the call ends the argument, which is not used after it | `Dispose`, or a method that invalidates the object |
| `ann.parent(param)` | function | the value it creates must be ended before the argument `param`; a `release` of that value may take the parent too | the child holding a reference to its parent |
| `ann.borrowed(scope, param)` | return, `ann.out` parameter, field, parameter of a callback | another owns the pointee, valid for `scope`: `static` for the whole program, `call` during the call that hands it over, `owner` while the argument named by `param` lives, `next` until the next call taking that argument | a copy, or a view valid for that scope; a handle for a pointer to an opaque type (D354) |
| `ann.kept(release, key)` | pointer parameter | the callee keeps the pointer after it returns, until `release` is called with the argument `key`, a parameter of this function | a reference held alive until released |
| `ann.lent(until)` | pointer parameter | C uses the memory after the call returns, until the callback `until`, a function pointer parameter whose context has `scope: once`, has returned (D374) | a buffer pinned until a completion |
| `ann.pinned` | struct | an initialized value must not move, since it holds its own address or is held by address | a class, or a pinned value |
| `ann.status(type, success, mask)` | function, enum | the return is a status, `type` naming an enum, or, as a string, the prefix of the integer constants that are its members: `success` is `zero`, `nonnegative` or one or more members of `type`, every other value is an error named by a member of `type`, an unknown one included; `mask`, optional, keeps the bits that select the member; on an enum, it holds for every return of that enum | an exception, or a `Try` method |
| `ann.context(callback, index, scope, last, size)` | `void` pointer parameter or field | the pointer is handed back unchanged to the function pointer `callback` as its parameter `index`; a field may give `callback` once per function pointer field it is handed to, with `index` the same for all, a field of the element of a sequence field named by its path (`handlers.on`, D372); so the two are one closure, which lives for `scope`: `call`, `once` when, once the function has succeeded, the callback `last` names, the only one when one is given, is called exactly once, also when the work is cancelled, from the call on and on any thread, every other callback being called only before it, and no callback is called when the function fails (D351), `owner`, `kept` as the `ann.kept` of the same parameter says, `copied` when C copies the `size` bytes of the context, `size` a parameter, and hands the copy to the callback once, or `replaced` when the callback is kept until the next call of the same function, a null callback removing it (D373) | a delegate capturing state |
| `ann.stop(when)` | function pointer parameter, field or type | the callback's return asks to stop when it is `nonzero` or `true` | a `bool` returned by the delegate |
| `ann.table(self, context, object, size)` | struct of function pointers | the struct is a table, and each slot finds its object by one of `self`, the parameter that takes a pointer to the table itself; `context`, the parameter that takes a context pointer given beside the table, by the parameter or field with `ann.context` naming the table, or in a field of the table with `ann.context`; `object`, the parameter that takes a pointer to a struct whose first field points to the table; `size`, optional, names the field holding the table's size in bytes, and a slot that ends past it is absent | an interface |
| `ann.slot(self, context, object)` | function pointer field of an `ann.table` struct | written by the reader, never by hand: the zero-based position of the slot's parameter that the table names, `-1` when the slot has none | a method of the interface |
| `ann.typed` | `void` pointer return or parameter, or `void` pointer to pointer `ann.out` parameter (D352) | the pointee is one value of a type the caller chose, not the declaration | a generic method over the value's type; bytes on a slot or a parameter of a callback (D352, D353) |
| `ann.typed(table)` | `void` pointer return, parameter or `ann.out` parameter | the pointer is a value of a table of the `self` or `object` form that the caller chose, as a run-time name may decide | a generic method over the table's interface |
| `ann.hidden` | field | state of the implementation that the caller never reads | a private field |

The column "In C#" is the check of D170 that admitted each fact to the vocabulary, a meaning the
fact has in C#; it is not the C# projection, whose forms are those of
[projection.md](projection.md#forms).

An annotation on a C typedef, from a tag in its doc comment or a manifest line keyed by it, holds
for every parameter, field and return of that typedef where the annotation applies, and for what a
`ann.out` or `ann.inout` pointer to that typedef points to (D358), and is skipped where it does not; the typedef name is kept as `c.typedef`. A C function or constant global declared `static` carries
`c.static`: it has no symbol to link, and a projection reaches it through its shim. One line gives `VkBool32` `ann.bool`,
and one `VkInstanceCreateFlags` `ann.flags(type: VkInstanceCreateFlagBits)`.

An annotation written on a declaration, from either source, replaces one of the same name derived
from its typedef; on one declaration, a manifest annotation replaces a doc tag of the same name; and
one name twice on one declaration in one source is `CD6017`.

The clean room also met facts that are not annotations: a version packed into an integer and the
value types of a settings bag, written only in a specification; which threads may call a function,
which no projection shows; a function loaded by name at run time, whose type its caller states;
and a parameter that must be a `sizeof` or a version, which a call-like macro of the header already
supplies.

In a C header an annotation is a doc tag: `@param[out]` and `@param[in,out]` give `ann.out` and
`ann.inout`, as many headers already write them, and a line `@ann name(arguments)` gives any other,
for a parameter as `@ann param: name(arguments)`, with the name written without `ann.`. A field
takes its tags in its own comment. An annotation manifest is a text file `<name>.ann` beside the
project, one declaration per line: its IR key, a `.` and a parameter or field name, or the position
of a parameter, named or not, when the annotation is theirs, then one or more annotations written
with `ann.` and separated by spaces; `#` starts a comment. A parameter of a callback is keyed by
the key of the function pointer, a `.` and the callback parameter's name or position, as
`sqlite3_exec.callback.2`; one of a function pointer typedef by the typedef, a `.` and the
position. The lines below fit the parameters of
`sqlite3.h`, two of which are unnamed.

```text
sqlite3_open.ppDb ann.out(when: always) ann.owned(release: sqlite3_close)
sqlite3_prepare_v2 ann.parent(param: db)
sqlite3_errmsg ann.borrowed(scope: next, param: 0) ann.text
sqlite3_exec.callback ann.stop(when: nonzero)
sqlite3_exec.3 ann.context(callback: callback, index: 0, scope: call)
sqlite3_exec.callback.2 ann.text(depth: 1) ann.sequence(count: 1) ann.borrowed(scope: call)
sqlite3_exec.callback.3 ann.text(depth: 1) ann.sequence(count: 1) ann.borrowed(scope: call)
sqlite3_exec.errmsg ann.out ann.owned(release: sqlite3_free) ann.text ann.default(value: null)
```

## Stability

The IR has two layers with different promises (D168):

| Layer | What | Promise |
|---|---|---|
| declarations | types, globals, function signatures, impls, attributes, annotations, error names | what projections and plugins consume; from 1.0 it changes only by addition, and every external format of it carries a format version that `cdc` keeps reading |
| bodies | locals, blocks, statements, terminators, the stages | internal; no promise until a frontend outside the compiler exists, which is then a decision |

The external formats are the plugin protocol of projections and the binary format of M10. A plugin,
run by `cdc project --plugin`, reads on standard input one request with the declaration layer of the
IR, the analyses of `CDelta.Projection` and its options, and writes on standard output the files and
diagnostics, as JSON with a format version whose schema is published with the compiler (D167). The
text format of this document gains a `format <n>` line in its header when it becomes one of them.

### Binary format

A message starts with the four bytes `CDIR` and a format version, then holds the tables of the
[in-memory representation](#in-memory-representation) in their order, each a count followed by its
records. Integers are little-endian of the width of the field, a count or a length is 32 bits, and a
string or a byte array is its length followed by its bytes. A message of the C API of
[frontend-csharp.md](frontend-csharp.md) adds its kind and arguments after the version, and the
tables it carries are those its kind needs: a response to `Lower` carries what the request added to
the module and the optional `Body`. The version changes with any change of a record, and `cdc` reads
only its own.

The version is a `u32`, starting at 1. A module writes the fields of `Module` in declaration order, without the
dictionaries a reader rebuilds, and `ErrorNames` as name and `i32` code pairs in ordinal order of
the name. A record writes its fields in declaration order: ids, `int` and enums in 4 bytes, `bool`
in 1, `Int128` in 16, a range as start then count. An optional value is a byte, `0` absent or `1`
present, then the value, so absent and an id of `None` stay distinct. A body writes its tables in
declaration order (`Locals`, `Blocks`, `Statements`, `Places`, `Projections`, `Operands`, `Rvalues`,
`Args`, `SwitchCases`), a block as its statement ids then its optional terminator, and a module's
bodies are a count of optional bodies. The declaration order of the C# model and of its CΔ port is
the same, and is the layout: a change of either changes the version.

`cdelta-stages write-ir <text> <binary>` and `read-ir <binary>` convert between the two formats, so
the CΔ writer is compared on the bytes the C# writer gives. The conformance suite writes
`<dump>.cdir` beside each stage dump it keeps, and the unit tests of the IR round-trip the golden
files.

### Record of the body provider

The C# pipeline records, beside the dumps of a build, the requests the core makes to its body
provider and the answers, as [messages](frontend-csharp.md#messages-of-the-body-provider) of the
binary format, and the CΔ instantiation answers its provider from that record. The record is
`ir/provider.cdrec`, written only when every stage is dumped and with the comptime cache off, for the
main pipeline run. It is a sequence of entries, each preceded by its `u32` length: the build facts
(mode, target, `LinkLibC`, test, build options, package and dependency roots), the lowered module
before the core ran as a binary message, then each request and its response in the order made,
repeats included.

With every stage dumped, each hook run is recorded with the same messages as
`ir/hooks-generate.cdrec` and `ir/hooks-check.cdrec` of the package's intermediate directory, one of
a dependency under its `packages/<name>/ir/`, written only when a hook of that kind is declared and
with the cache off. The facts entry of such a record has an optional part with the hook kind, the
`CDeltaInput` files (path and bytes) and the hash of the sources.

A replay answers the core strictly in the recorded order and fails on any other request, so a stage
that asks differently is caught. `cdelta-stages rewrite-record` reads and writes a record, and the
comparison requires the C# bytes; the conformance suite replays each record and requires the same
`Instantiated` text and diagnostics. `cdelta-stages hooks <record>` prints `hooks-<kind>.output`, for
each hook its key, directory name, sources (name and bytes) and the diagnostics it reported, and
`hooks-<kind>.diagnostics`, the compiler's own; both must equal the C# ones byte for byte. The replay
of each record in the conformance suite fills a fresh cache directory kept beside the record, with
the identity texts: the CΔ replay must write the same file names and bytes, and a second CΔ run over
the C# directory gives the same output and adds no entry.

## In-memory representation

The IR is a portable project, so the model is tables of structs and integer ids, never a graph of
objects. These rules are the representation; class names follow them.

- **Ids.** Each table has an id type, `readonly record struct StructId(int Index)` and so on for
  `EnumId`, `UnionId`, `InterfaceId`, `OpaqueId`, `GlobalId`, `FunctionId`, `ImplId`, `TypeId`,
  `SigId`, `TypeListId`, `ConstId`, `BytesId`, `StringId`, `SourceId`; inside a body `LocalId`,
  `BlockId`, `StatementId`, `PlaceId`, `OperandId`, `RvalueId`. `Index` is the position in the
  table; `None` is `-1`.
- **Module tables.** `Module` owns one `List<T>` per declaration kind, plus `Strings` (interned
  UTF-8 strings; keys and names are `StringId`), `Types`, `Sigs`, `TypeLists`, `Constants` and
  `Bytes`. A dictionary from key to id exists per declaration kind.
- **Interning.** `Types`, `Sigs`, `TypeLists` and `Constants` are interned: building a value that
  already exists returns the existing id, so equal ids mean structurally equal values and type
  equality is id equality. A type node is `{ TypeKind Kind; TypeFlags Flags; int A; int B; }`,
  where `A` and `B` are, by kind, a declaration id, an element `TypeId`, an array length, a `SigId`,
  or a `TypeListId` of type arguments. An error set type stores its member names as a sorted
  `TypeListId` of `StringId` values.
- **Declarations** are record structs whose list-valued members (fields, enum members, union
  members, interface methods, parameters, attributes) are ranges `{ int Start; int Count; }` into
  per-kind side tables of the module (`Fields`, `EnumMembers`, ...), appended when the declaration
  is built and never shared.
- **Bodies.** A `Body` owns `Locals`, `Blocks`, `Statements`, `Places`, `Projections`, `Operands`,
  `Rvalues`, `Args` and `SwitchCases`. A `Block` holds a `List<StatementId>` and a terminator; a pass that inserts
  statements appends them to `Statements` and rewrites the block's list. A `Place` is a base (local,
  global, or deref of a local) and a range of `Projections`. Operand and argument lists are ranges
  of `Operands`.
- **Spans** are `{ SourceId File; int Line; int Column; }`, 1-based; the column counts UTF-16 code
  units for C# sources (what Roslyn reports) and bytes for C headers (what clang reports).
- **Stages.** The core builds the `Instantiated` module as a new `Module` from the `Lowered` one;
  every later pass mutates the module in place and then sets `Stage`.
- **No behavior on the model.** Types and declarations carry data only. Algorithms live in the
  builder, the verifier, the printer, the parser and the passes.

## Verifier

The verifier checks, at the stage the module claims:

- every reference resolves (types, functions, globals, locals, blocks);
- every operand and place is typed consistently with its use;
- every block ends in exactly one terminator and is reachable from the entry, or is removed;
- no construct appears outside the stages that allow it, and `unknown` only in a hook view;
- every local is assigned before use on every path (`undef` counts as assigned);
- `Final`: every struct has a layout, every `dyn` has a table, every error has a code, no
  `default` mode remains, and every extern declaration has an origin;
- spans exist on every statement.

A failure is always a compiler bug (`CD9002`).

## API

- `ModuleBuilder`, `FunctionBuilder` (block cursor, local allocation, emission helpers), over the
  representation above.
- `IrPrinter`, `IrParser`.
- `IrBinaryWriter`, `IrBinaryReader`: a module or a body in the [binary format](#binary-format); the
  reader returns null for bytes that are not a message of its version.
- `ProviderRecordWriter`, `ProviderRecordReader`, `RecordingBodyProvider`, `ReplayBodyProvider`: the
  messages of the body provider and the record of a build; the replay answers the requests in the
  recorded order and fails on any other.
- `IrVerifier.Verify(module, stage)`.
- `IBodyProvider`: implemented by frontends; `Body? Lower(FunctionId)` is how the core asks for the
  generic body of a function the first time an instantiation reaches it. The core substitutes type
  and comptime arguments itself, so a frontend lowers each body once. `ImmutableArray<FunctionId>
  Methods(StructId)` declares, the first time it is asked, the methods comptime reflection lists
  for a struct, in declaration order; their bodies are still lowered only when reached.
  `ImmutableArray<Reference> References(StructId or FunctionId)` gives the uses of a declaration in
  the sources of package `0`, each with the type declaration that holds it and its span, for
  `compilation.references`.
- `Target`: triple, pointer size, endianness, C type sizes and alignments, and the C ABI rules for
  struct layout.
