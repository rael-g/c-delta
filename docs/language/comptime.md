# Comptime

Comptime is CΔ code executed by the compiler. It replaces the preprocessor, static
initialization at run time, and most code generation.

## What runs at comptime

| Form | Meaning |
|---|---|
| `const` | A C# constant. Unchanged. |
| `static readonly` field initializers, and initializers of mutable `static` fields | Always evaluated at comptime. The result is stored as static data. A static initializer that cannot be evaluated is `CD4006`. |
| `Comptime(() => expr)` | Evaluates `expr` at comptime and yields it as a constant. |
| `Comptime(() => { ... })` | Runs a block at comptime, for checks. |
| `[Comptime]` parameter | The argument must be comptime-known (`CD4003`); the function is instantiated once per distinct value, like a generic. |
| Generic type arguments | Comptime type parameters. |
| `Builtin.*`, `TypeInfo.Of<T>()`, `sizeof(T)`, `typeof(T)`, `Embed(path)` | Comptime-known values. |
| A condition made only of comptime-known values | Folded; the branch not taken is not compiled. |

The static field of a generic struct exists once per type arguments, as in C#, and its initializer
runs once for each.

A table computed once by the compiler:

```csharp
[InlineArray(256)] struct Table256 { uint _e; }

static class Crc
{
    public static readonly Table256 Table = MakeTable();

    static Table256 MakeTable()
    {
        var table = new Table256();
        for (uint i = 0; i < 256; i++)
        {
            uint c = i;
            for (int k = 0; k < 8; k++)
                c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            table[(int)i] = c;
        }
        return table;
    }
}
```

## `[Comptime]` parameters

```csharp
static uint Rotate([Comptime] int bits, uint value) => (value << bits) | (value >> (32 - bits));
```

Within the function, `bits` is a constant: it can size a `stackalloc`, select a branch, or be
passed to another `[Comptime]` parameter. A `[Comptime]` parameter of a method of a generic struct
is part of the instantiation key together with the type arguments.

Since each value makes its own instance, a `[Comptime]` parameter is passed by value and never
assigned or passed by `ref`, and its method is never where only one function fits: converted to a
delegate or a function pointer, marked `[Export]`, or in an interface made into a value with
`Interface<I>.Of` (`CD4012`). A `[Union]` interface may have one, since its calls are direct.

A `Comptime(...)` lambda reads only constants, type parameters and the `[Comptime]` parameters of
the method it is in; capturing any other value is `CD4013`.

## What comptime code can do

Any CΔ code, executed by an interpreter over Delta IR with the target's sizes, alignment and
endianness, so that `sizeof`, layout and overflow behave exactly as at run time. In particular:
loops, recursion, structs, spans, pointers into comptime memory, generics, `Result`, `Try`,
delegates, and allocation through `Builtin.ComptimeAllocator`.

It cannot (`CD4010` unless stated):

- call an `extern` function, imported or `[DllImport]`, or read an `extern` global (`CD4001`);
- write a static field: it reads each one by its initial value, evaluating its initializer
  first, and initializers that read each other in a cycle are `CD4006`;
- use `volatile`, `Interlocked`, `Volatile`, thread-local storage, or threads;
- convert a pointer to an integer and back (pointers at comptime are not addresses);
- read or write files, except through `Embed`.

Illegal behavior during comptime is always a compile error, in every build mode (`CD4007`).

Evaluation is bounded by a branch quota: 1,000,000 backward branches and calls per top-level
evaluation (`CD4002`). `[ComptimeQuota(n)]` on a function raises it in two ways. An evaluation
started from its body, a `Comptime(...)` region or a `[Comptime]` argument, starts with `n`. And
entering the function during any evaluation raises that evaluation's quota to `n` if it is lower,
until the evaluation ends. A static initializer gets a raised quota by calling such a function.

## Results of comptime

A comptime result becomes static data. It may contain pointers into memory allocated with
`Builtin.ComptimeAllocator`; that memory becomes static data too. It may not contain pointers
into a comptime stack frame (`CD4009`), nor comptime-only values (`CD4005`).

An interface value over `Builtin.ComptimeAllocator` in a result, such as the allocator a
collection keeps, becomes one over the static allocator: allocating fails with `OutOfMemory`,
resizing succeeds only to the same size, and freeing does nothing. A collection built at comptime
is read and written in place at run time, and growing it fails as running out of memory does.

## Comptime-only values

`System.Type` (from `typeof`) and `TypeInfo` exist only at comptime. `TypeKind` is `Bool`, `Int`,
`Float`, `Pointer`, `Span`, `Array`, `Struct`, `Enum`, `Union`, `Optional`, `Result`, `Delegate`,
`FunctionPointer`, `Interface` or `Void`. Comparing them, reading them and branching on them is
fine; storing one into runtime state is `CD4005`. A struct that holds one, as `FieldInfo` holds the
`TypeInfo` of its field, is comptime-only too.

```csharp
public readonly struct TypeInfo
{
    public static TypeInfo Of<T>();
    public readonly TypeKind Kind;
    public readonly ReadOnlySpan<byte> Name;
    public readonly int Size;
    public readonly int Alignment;
    public readonly bool Signed;
    public readonly bool Flags;
    public readonly int Length;
    public readonly ReadOnlySpan<FieldInfo> Fields;
    public readonly ReadOnlySpan<EnumMemberInfo> Members;
    public readonly ReadOnlySpan<AttributeInfo> Attributes;
    public readonly ReadOnlySpan<MethodInfo> Methods;
    public readonly ReadOnlySpan<TypeInfo> TypeArguments;
    public TypeInfo Element();
    public bool Implements(Type interfaceType);
    public ReadOnlySpan<MethodInfo> Implementation(Type interfaceType);
}
```

```csharp
public readonly struct FieldInfo
{
    public readonly ReadOnlySpan<byte> Name;
    public readonly int Offset;
    public readonly TypeInfo Type;
    public readonly ReadOnlySpan<AttributeInfo> Attributes;
}

public readonly struct EnumMemberInfo
{
    public readonly ReadOnlySpan<byte> Name;
    public readonly long Value;
    public readonly ReadOnlySpan<AttributeInfo> Attributes;
}

public readonly struct AttributeInfo
{
    public readonly TypeInfo Type;
    public readonly ReadOnlySpan<ArgumentInfo> Arguments;
    public readonly ReadOnlySpan<ArgumentInfo> NamedArguments;
}

public readonly struct ArgumentInfo
{
    public readonly ReadOnlySpan<byte> Name;
    public readonly TypeInfo Type;
    public T Value<T>();
}
```

`Fields` are the instance fields in declaration order; a struct with `[CFlexible]` has its flexible
array member last, an `Array` of `Length` `0` of the attribute's element type, named by it, at the
first offset after the other fields aligned for the element, and not counted in `Size`. The `Value`
of an enum member is converted to `long`, so a `ulong` member above `long.MaxValue` reads as its
bits. `Arguments` are the constructor arguments in order, with an empty `Name`; `NamedArguments` are
the fields and properties set by name. The `Type` of an argument is that of its constant, where a
string is `ReadOnlySpan<byte>`, an array is `ReadOnlySpan<E>` and a `typeof` is `TypeInfo`;
`Value<T>()` with any other `T` is `CD4004`. `TypeArguments` are those of a constructed generic
struct, nullable or span, so the `T` of an attribute `On<T>` is read from its type; the `Name` of a
constructed type is that of its definition, `OnAttribute`. Reading the `TypeArguments` of a
`Result`, a delegate, an interface value or a union is `CD4010`.

`Element()` is the type a pointer points to, the element of a span or an array and the value of an
optional; on any other kind it is `CD4010`. An `Array` is a fixed buffer field, whose
`FieldInfo.Type` is an `Array` with an empty `Name`, or an `[InlineArray(n)]` struct, which keeps
its `Name`, `Methods` and interfaces and has no `Fields`. Its `Length` elements start at offset `0`,
each `Element().Size` bytes after the previous one; `Length` is `0` for every other kind. `Flags` is
`true` for an enum with `[Flags]`.

An optional and a union describe their layout as `Fields`, so they are read by offset like a struct,
and no document fixes where their parts lie. An optional has the fields `Value`, of its `Element()`,
and `HasValue`, a `bool`. A union has the field `Tag` first, of its tag's integer type, then one
field per member struct in declaration order, named by the struct's `Name` and all at the offset of
the payload; its `Members` give each member's `Name` and, as `Value`, its tag, in the same order, so
the member held is the one whose `Value` equals `Tag`.

`Attributes` lists the applications of attribute classes declared outside the corelib, in the
program and its dependencies. Those of the corelib, such as `[Obsolete]`, `[Flags]`,
`[StructLayout]` and CΔ's own, are read by the compiler and not listed. An attribute class is a
`TypeInfo` of kind `Struct` with no fields, never a value.

`Methods` lists the methods declared in the type, static and instance, of every visibility.
Constructors, local functions, operators and generic methods are not listed.

`Implements(typeof(I))` is `true` when the type implements the interface `I`, directly or through
another interface it implements. `Implementation(typeof(I))` gives, for each method of `I` in
declaration order, the method that implements it: the type's own, or the default body of `I` when
the type has none; on a type that does not implement `I` it is `CD4015`. They take the `Type` of a
`typeof` and not a `TypeInfo` because an interface with static abstract members cannot be the type
argument of `TypeInfo.Of<T>()`. This is how generic code reaches an interface of a type it knows
only as a `TypeInfo`, as the std's formatting does for `IFormattable`: by the interface the type
declares, never by a method's name.

```csharp
public readonly struct MethodInfo
{
    public readonly ReadOnlySpan<byte> Name;
    public readonly bool IsStatic;
    public readonly TypeInfo ReturnType;
    public readonly ReadOnlySpan<ParameterInfo> Parameters;
    public readonly ReadOnlySpan<AttributeInfo> Attributes;
    public TDelegate As<TDelegate>();
}
```

```csharp
public readonly struct ParameterInfo
{
    public readonly ReadOnlySpan<byte> Name;
    public readonly TypeInfo Type;
    public readonly Passing Passing;
    public readonly bool IsComptime;
    public readonly ReadOnlySpan<AttributeInfo> Attributes;
}
```

`Passing` is `Value`, `Ref`, `In` or `Out`, where `In` stands for `in` and `ref readonly` alike,
which differ only at the call site; the `Type` of a `ref int` parameter
is `int`. All these structs are comptime-only values.

`As<TDelegate>()` binds the method to a delegate type and yields a delegate value with no
context, a constant that may be stored at run time. The signatures must agree, or it is `CD4011`:

- the return types and the parameters are the same, in order, with the same passing;
- an instance method of a struct `T` takes its receiver as the delegate's first parameter, `ref T`,
  or `in T` for a `readonly` method;
- a `void*` parameter of the delegate accepts any parameter passed by reference, the receiver
  included; the compiler emits a thunk that converts the pointer;
- a method with a `[Comptime]` parameter does not bind.

```csharp
delegate void Behaviour<T>(ref T node);
delegate void Handler(void* node, void* evt);

static Behaviours Collect<T>()
{
    var behaviours = new Behaviours(Builtin.ComptimeAllocator);
    foreach (var method in TypeInfo.Of<T>().Methods)
    {
        if (Mem.Eql(method.Name, "Update"u8)) behaviours.Update = method.As<Behaviour<T>>();
        foreach (var attribute in method.Attributes)
            if (Mem.Eql(attribute.Type.Name, "OnAttribute"u8))
                behaviours.Add(EventId(attribute.Type.TypeArguments[0]), method.As<Handler>());
    }
    return behaviours;
}
```

Type checking is C#'s: comptime reflection reads descriptions of types, it does not create
expressions whose type depends on a comptime value. Accessing field `i` of a struct generically is
done by offset and `TypeInfo` (as the std formatter does), not by name.

## Walking a type

A `for` or `foreach` loop whose number of iterations is comptime-known and whose body reads a
comptime-only value is unrolled: each iteration is compiled on its own, with the loop variable a
constant in it. `break` and `continue` keep their meaning. Any other loop that reads a
comptime-only value in code that runs at run time is `CD4005`. Each unrolled iteration counts
against the branch quota of the function that holds the loop, 1,000,000 or its
`[ComptimeQuota(n)]`, and a loop that exceeds it is `CD4002`.

A `TypeInfo` can be the argument of a `[Comptime]` parameter; the function is instantiated once
per type it describes. Together with unrolling, this is how code walks a struct field by field:

```csharp
static Result WriteStruct<W>(ref W writer, [Comptime] TypeInfo type, ref byte value) where W : IWriter
{
    foreach (var field in type.Fields)
    {
        writer.Write(field.Name).Try();
        writer.Write(" = "u8).Try();
        WriteValue(ref writer, field.Type, ref Unsafe.Add(ref value, field.Offset)).Try();
    }
    return Ok();
}
```

`WriteValue` branches on `type.Kind` and `type.Size`, and reads the value with `Unsafe.As` once a
branch knows its type; every branch not taken is folded away.

## Errors at comptime

`CompileError("message")` reports `CD4004` at the call site when it is reached during comptime or
remains in a compiled branch after folding. The message is a constant (`CD4003`). In a method with
`[CompileErrorAtCaller]` the error is reported at each call to that method instead, and through
every caller that carries it too, up to the first call in a method without it, with a note at the
`CompileError`; a library thus reports the misuse where its user wrote it:

```csharp
static int BitsOf<T>() where T : unmanaged
{
    if (Unsafe.SizeOf<T>() > 8) CompileError("BitsOf supports up to 64 bits");
    return Unsafe.SizeOf<T>() * 8;
}
```

`Comptime(() => { if (!cond) CompileError("..."); })` is the static assertion.

## Builtin

`Builtin` is a corelib static class of comptime constants supplied by the compiler:

| Member | Type | Meaning |
|---|---|---|
| `Os` | `Os` | `Linux`, `Windows`, `MacOs`, `FreeBsd`, `Wasi`, `Freestanding` |
| `Arch` | `Arch` | `X86_64`, `Aarch64`, `X86`, `Arm`, `RiscV32`, `RiscV64`, `Wasm32` |
| `Abi` | `Abi` | `Gnu`, `Musl`, `Msvc`, `None` |
| `Mode` | `BuildMode` | `Debug`, `ReleaseSafe`, `ReleaseFast`, `ReleaseSmall` |
| `Endian` | `Endian` | `Little`, `Big` |
| `PointerSize` | `int` | bytes |
| `LinkLibC` | `bool` | whether libc is linked |
| `IsTest` | `bool` | building tests |
| `SafetyChecks` | `bool` | whether the current function has safety checks |
| `ComptimeAllocator` | `IAllocator` | comptime only |
| `Option<T>(name)` | `T` | a build option from the project file |

`Option<T>(name)` takes a constant name (`CD4003`) and converts the option's text to `T`: `bool`, an
integer or floating point type, an enum by member name, or `string` or `ReadOnlySpan<byte>` as
written. An option that is not defined, whose declared `Type` is not `T`, or whose text does not
convert is `CD4014`. The `Type` of an option is spelled in
[modules-build.md](modules-build.md#build-options).

`SafetyChecks` answers for the function the read is written in; a `Comptime(...)` region answers
for its method, and a static initializer for its struct. `ComptimeAllocator` exists only while
comptime runs, and code compiled for run time that still reads it after folding is `CD4005`.

## Platform code

Both branches of `if (Builtin.Os == Os.Windows)` must type-check under Roslyn, because C# checks
all code. When one branch uses declarations that exist only on one platform (a header imported
only on Windows), use `#if` on the build symbols ([modules-build.md](modules-build.md)) or a file
selected by the build.

## What comptime does not do

It does not produce new types or new declarations, because Roslyn must see every declaration
before comptime runs. Generics produce types; declarations that must be generated come from a
Roslyn source generator ([modules-build.md](modules-build.md#generated-sources)), which can leave
the computing to comptime.
