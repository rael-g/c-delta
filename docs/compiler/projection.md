# Projections

`CDelta.Projection` analyses the declaration layer of the IR for every projection, and
`CDelta.Projection.CSharp` writes the CΔ projection of an import with `Project`
([../language/c-interop.md](../language/c-interop.md#projection)) from those analyses (D268, D269)
in every build. `cdc project --lang` writes the C# projection, also from `CDelta.Projection.CSharp`,
and the Zig projection, from `CDelta.Projection.Zig`, of the same imports to files
([Other languages](#other-languages)). A projection reads declarations, their types and their
annotations ([ir.md](ir.md#annotations)); it never reads a header or a body.

Each form below gives its CΔ projection, then its C# and Zig projections. A form whose C# or Zig
column says "as CΔ" is the CΔ form with the names and types of that language.

## Analyses

Owners, factories and tables come from annotations, never from names or field types.

`CDelta.Projection` answers, for one import set and its options, what each declaration is:

| Analysis | Result |
|---|---|
| owners | every struct or opaque type a pointer to which is `ann.owned` somewhere (a return, an `ann.out` parameter, a field), with its `release` function, one owner per release (D354); and every struct with `ann.owner` |
| handles | every opaque type that is not `ann.owned` anywhere, a pointer to which is `ann.borrowed` somewhere (a return, an `ann.out` parameter, a field, a parameter of a callback) (D354); and every type with an owner, a pointer to which is `ann.borrowed` somewhere, its handle named `<Name>Handle` when the owner takes `<Name>` (D358, D390) |
| receivers | for each function, the owner or handle that its first parameter pointing to one points to, wherever that parameter stands, unless the options make it `free` |
| shape | for each function: `status` when it has `ann.status`, directly or through its return's enum; the `ann.out` parameters it answers through; its sequences, texts, callbacks and enumerations |
| status types | for each `ann.status`, the members that are successes and those that are errors |
| names | the projected name of every declaration, member, parameter and field, from the options |
| refusals | the declarations that are not projected, each with its reason |
| shim | the declarations a projection for another language reaches only through a C function: `static inline` functions, `static const` arrays (D299) and object-like macros that evaluate to a constant address ([Shim](#shim)) |

A declaration is refused, and its raw import stays, when its projected signature would expose a raw
pointer other than the `Handle` of an owner or a handle, when it uses a form this document does not define or
refuses (a variadic function, or a form a row of this document refuses), or
when the options `skip` it or a type its projection names. A refusal is not a diagnostic: it is a
line of the surface, so a package sees it as a diff. Its reason is one of `variadic`, `skip`,
`raw pointer`, `duplicate`, `layout`, `foreign` ([Other languages](#other-languages)), or the name
of the annotation whose form is not defined or refused, such as `ann.text`. The C# and Zig projections refuse
what the CΔ projection refuses, and the language column of a form may refuse more; their refusals
are lines of their [refusal files](#files). Only the declarations the import's `Only` prefixes keep
are projected, as for the stubs. Annotations that contradict each other are `CD6017` where they are
read.

## Output

Writers spell semantics in their language and hold no other logic. The output is formatted as it is
written.

The projection of an import is one file, `obj/cdelta/imports/<Namespace>.csz` (with
`<Namespace>.exports.csz` beside it when the package exports with projected signatures, D375), written in the same
build step as the stubs and cached with them. It declares, in the namespace `Project` names:

- one `public static class Api`, holding the constants and the functions that have no receiver;
- a struct per owner, an enum per enum and per status type, a delegate per projected callback.

Its bodies call the raw import through the full name of the class that carries `[Import]`, and
the generic helpers of `Std.C` where one fits. The projected file is CΔ like any other source:
it is bound, checked and lowered with the package.

The C# projection declares the same in the namespace `Project` names: `Api` and the types of the
forms, with bodies over its [raw layer](#the-c-raw-layer) and over helpers it writes in its own
output, so it needs no package beyond the base class library. The Zig projection is one file whose
top-level declarations are the constants, the functions with no receiver and the types of the forms,
over its [raw layer](#the-zig-raw-layer). Both write the `cdelta.Doc` text of a declaration as `///`
lines; in C# the text is escaped as XML and held in `<summary>`.

## Forms

### Types

| Declaration | CΔ | C# | Zig |
|---|---|---|---|
| integer constant | `public const` of `Api` with the C value and type | as CΔ | `pub const` of the file, of the Zig type of the C type |
| enum | an enum with the same underlying type; a member drops the prefixes, then the words that repeat the enum's C name at its start (`VK_FORMAT_R8_UNORM` of `VkFormat` is `R8Unorm`) | as CΔ | a non-exhaustive `enum(c_int)`, or of the Zig integer of another underlying type, ending in `_`, so a value no member names is still a value of the enum; members by the same rule (`r8_unorm`) |
| enum with `ann.flags` | the same, with `[Flags]` | as CΔ | `packed struct(uN)`, `N` the bits of the underlying type: a `bool` field per member of one bit, at that bit, and a padding field `_` of the bits no member names, zero by default; a member of no bit or of several bits is a `pub const` of the struct |
| owner | `public struct <Name> : IDisposable { public <raw>* Handle; public void Dispose(); }`, so `using` ends it; `Dispose` calls `release` with `Handle`, and `default` for its other parameters, when it is not null and sets it to null; when `release` has a status, the struct also has `Close()`, which returns its `Result`, and `Dispose` discards it; `release` itself is not projected as a method | the same struct; `Close()` throws as [Status](#status) says and returns nothing | `extern struct { handle: *raw.<Raw> }` with `deinit(self: *<Name>)`, which calls `release` with `handle`, and the zero value for its other parameters, then sets `self.*` to `undefined`; when `release` has a status, also `close(self: *<Name>)`, which returns its `<Name>Error!void` as [Status](#status) says, and `deinit` discards it |
| handle | `public struct <Name> { public <raw>* Handle; }`, as an owner without `Dispose`, so an implementation makes one from the pointer it holds, valid for the scope its `ann.borrowed` names, which the projection does not check, and never ended by whoever receives it (D354, D358) | as CΔ | `extern struct { handle: *raw.<Raw> }`, with no `deinit` |
| struct with `ann.owner(value, release)` | the raw struct is used, and the projection adds an extension `Dispose()` that calls the function in `release` with `value` | as CΔ | the raw struct is used, and the projection adds `deinit(value: *raw.<Raw>)` to the file, which calls the function in `release` with `value` |
| other struct | `public struct <Name>` of the same layout ([Structs](#structs)), or the CΔ type its `type` option names, read and written in place since the two share their layout | as CΔ, or the C# type the `type` option names | `extern struct` of the same layout ([Structs](#structs)), or the Zig type the `type` option names |
| union | the raw declaration is used as it is, or the CΔ type its `type` option names | as CΔ, with the C# type | as CΔ, with the Zig type |

An owner or handle struct is the only place a raw pointer is public, as `Handle` in CΔ and C# and `handle` in
Zig, so code can still reach the raw import with it.

### Structs

A struct that is not an owner or a table is projected as a struct of its layout, whose name follows
[Names](#names) and whose fields take the members' style:

| Field | CΔ | C# | Zig |
|---|---|---|---|
| one whose projected type has the C field's layout: an enum, `ann.enum`, `ann.flags`, `ann.text` (a `CString`), an owner, a table's interface value, a projected struct, a fixed array of these | a public field of that type | as CΔ; an `ann.text` field is private, read with a property named after the field that returns `string`, or `string?` when `ann.optional`, and is written only through the raw struct | as CΔ; an `ann.text` field is `[*:0]const u8`, or `?[*:0]const u8` when `ann.optional`, and a table's value is its [Zig value](#tables) |
| `ann.sequence(count)` and its count | private, read and written with a property named after the pointer field of type `Span<T>`, or `ReadOnlySpan<T>` for a `const` pointee, whose setter sets both, the length through a checked conversion | as CΔ | the fields of their raw types, read with a method named after the pointer field that returns `[]T`, or `[]const T` for a `const` pointee, and written with `with<Field>(slice)`, which returns a copy with both set, the length through a checked conversion |
| `ann.bool` | private, read and written with a property named after the field of type `bool` | as CΔ | the field of its raw type, read with a method named after the field that returns `bool`, and written with `with<Field>(bool)`, which returns a copy |
| `ann.hidden` | private | as CΔ | the field of its raw type, which Zig cannot hide |
| a function pointer | a public field of its function pointer type, named `<Name>Slot` when the struct also has a method of that name, or as [Structs with function pointers](#structs-with-function-pointers) says | as CΔ, of its `delegate* unmanaged[Cdecl]` type | as CΔ, of its `*const fn (...) callconv(.c) R` type, optional unless `ann.required` |
| a pointer to a struct that is not an owner, a table or a text | private, read with a property named after the field that returns `ref T`, or `ref readonly T` for a `const` pointee, over what C holds, the null reference when null with `ann.optional`, and written with `Set<Field>(ref T)`, which sets the address of what the caller keeps alive while C reads it (D358) | as CΔ | the field of its pointer type, `*T` or `*const T`, optional with `ann.optional` |
| a `void` pointer with `ann.typed` | private, read with a method named after the field, generic over `T : struct`, that returns `ref T`, and written with `Set<Field><T>(ref T)` (D358) | as CΔ, over `T : unmanaged` | the field of its raw type, read with a method named after the field taking `comptime T: type` that returns `*T`, or `?*T` with `ann.optional`, and written with `with<Field>(value: anytype)` (D358) |
| a `void` pointer with `ann.borrowed` and no `ann.typed` | a public `nint`, an address another owns that no type of the header names (D358) | as CΔ | `?*anyopaque` |
| `ann.sequence(count)` of `void` pointers with `ann.borrowed` | as a sequence, of `nint` (D358) | as CΔ | as a sequence, of `?*anyopaque` |
| `ann.sequence(count)` on a fixed array | private, read and written with a property named after the field of type `Span<T>`, the first `count` elements, whose setter copies the span into the array and sets `count`; a span longer than the array panics (D360) | as CΔ | the fields of their raw types, read with a method that returns `[]T` of the first `count` elements, and written with `with<Field>(slice)`, which copies and sets `count`; a slice longer than the array is illegal behavior (D360) |
| `ann.text(depth: 1)` and a sequence | as a sequence, of `CString` (D358) | private, read with a property named after the field that returns `string?[]` decoded for the call, and written only through the raw struct | as a sequence, of `[*:0]const u8` |
| a pointer with no other form | none: the struct is refused as `raw pointer`, and its raw declaration is used where it appears | as CΔ | as CΔ |

A struct with a bit-field, a flexible array member or a layout other than the target's default is
refused as `layout`, and so is one with a field of a struct refused for any reason; its raw
declaration is used where it appears. A sequence of pointers to a struct is projected only where C gives it, as a return or an `ann.out`
parameter; a parameter or a field of that shape is refused as `ann.sequence`, since passing it
would need an array of addresses the projection would allocate (D387). A struct with `ann.tag` is projected as any other. A struct with `ann.size(field)` is too, with
`field` private as with `ann.hidden`, in C# as well; Zig, which cannot hide a field, keeps it, and
the copy the projection passes holds the size whatever it held. Passed to C another way, in
a sequence or by a pointer C may write through, it is refused as `ann.size`, and a struct C gives
keeps the size C wrote. Wherever CΔ hands such a struct to C
by value, as an argument or a return of a slot, an export or a callback, its `field` holds its
size; wherever CΔ writes one into memory C gave, as an output of a slot, an export or a callback,
it writes only the first bytes the size there declares and leaves that size, so a caller built
against an older, smaller struct gets the fields it knows. Either holds for every struct with
`ann.size` held in a field of the one written, each by its own size (D388).

Wherever the C declarations use the struct, by value, by pointer or in a field, the projection uses
the projected struct, passing its address as the raw struct's, since the two share their layout.

### Exports

An export of the package whose C name is a function its import declares may take the signature the
projection gives callers of that declaration (D375). The compiler generates the C function of that
name with the declared signature: it converts each parameter as the trampoline of an implemented
slot converts what C passes, calls the export, and converts its return and outputs back, writing
the zero value to the outputs when the export fails; the export keeps no symbol of its own. A
declaration whose slot a CΔ struct could not answer ([Tables](#tables)) keeps the raw signature.
The projected signature is the one the declaration's parameters and return have as a slot's do: a
callback is its delegate, the function pointer and the context C passes, which the export keeps as
long as the scope lets C use it, with no allocator, nullable with `scope: replaced`, null when C
removes it (D371); a callback with `scope: copied`, a return or output of `<Struct>Refs` and `ann.typed(table)` keep the
raw signature. A release function takes the owner by value, as a release slot does; `ann.typed` is
over `byte`; an owner received stays in its C position, and with `ann.optional` a null one returns
the failure value without calling the export. The generated functions are in
`obj/cdelta/imports/<Namespace>.exports.csz`, an `internal static class <Namespace>Exports` beside
the projection, written only when the package has such exports. An export the generated class
cannot reach, as one in a `private` class, is `CD6023`. This is CΔ only: C# and Zig project
declarations for callers.

### Structs with function pointers

A struct without `ann.table` that has function pointer fields beside data fields is projected as
a struct: its data fields by the rules of any struct, and each function pointer field as a field
of its function pointer type, which C code fills and a CΔ function may fill. A function pointer
field with a parameter that is a pointer to the struct itself also gives an extension method on
`ref` of the struct, named as a function would be, that passes the struct's address for that
parameter and projects its other parameters and its return by [Parameters](#parameters) and
[Status](#status); one it would refuse is listed as refused, and the field stays.

The function pointer fields that a `void` pointer field with `ann.context` names as its callbacks
are properties of the `[CCallback]` delegates of their callbacks ([Parameters](#parameters)), named
after the fields, nullable for an `ann.optional` field, and the context field is private (D384). The
context field points to the struct's cell, which holds the delegate of each such field: the struct
has a constructor that takes `IAllocator allocator` and allocates the cell, and `Dispose`, which
frees it. A setter writes the delegate into the cell and the field's trampoline, which reads the
delegate from the cell C hands it, into the field; a setter on a struct without a cell, as
`default` or one C filled, panics with `no callback cell`, and `Dispose` frees only a cell the
constructor made. A getter gives the delegate of the cell, or, on a struct
C filled, the function pointer and the context C holds. The cell must outlive the scope of the
`ann.context`, as any memory C keeps, and where that scope is past the call a lambda assigned to a
property captures nothing or one `Handle<T>`.

```csharp
using var desc = new NodeTypeDesc(allocator)
{
    Name = "paddle",
    Update = (ref NodeCtx ctx, float dt) => paddle.Update(ref ctx, dt),
};
```

```csharp
public static Result<long, StreamError> Seek(this ref Stream stream, long offset, Whence whence);
```

When `callback` of the `ann.context` names a function pointer field of the element of a sequence
field, as `handlers.on`, the element's function receives the struct's context (D372). The element's
field is a property of its delegate too, with a setter only, since an element holds no context to
read it back with. The cell holds the struct's delegates and not one per item, so a delegate
assigned to it captures nothing (`CD2002`, and a panic `callback captures` for one the compiler
cannot see), and its function is written into the field as it is, called by C with the struct's
context, which it does not read (D384).

In C#, the extension methods are the same, the fields are properties of the delegate type, and the
context field holds a `GCHandle` of the struct's delegates, made by the first setter and freed by
`Dispose`; an element's function field is `delegate* unmanaged[Cdecl]` taking the context as
`nint`. In Zig, the extension methods are methods of the struct taking `self: *<Name>`, and
`with<Context>(comptime T: type, value: *T)` returns a copy with every slot set to a trampoline of
the method of `T` of the slot's name, a slot `T` has no method for null, and the context field set
to `value`; the element is `<Element>Of(T)`, taken by
`with<Context>(comptime T: type, value: *T, items: []const <Element>Of(T))`.

### Status

A status type is the enum named by `type`, or, when `type` is a string, the integer constants that
start with it, which the projection gathers into `public enum <Namespace>Status` of the C type they
share; constants of different types are `CD6017` on the annotation. Its errors become `public enum
<Name>Error`, where `<Name>` is the projected name of the status type: the members that are not
successes, with their C values, the first in key order where several share a value, then `Unknown`,
for a value no member names: one past the highest value of the status type, successes included, or,
when that does not fit, the smallest non-negative value no member of the status type has, so
`Unknown` never equals a value the C library names. `mask` selects the bits read before the member
is matched, so a member with bits outside `mask` is not a member of the status type, of its enum or
of its error enum; it stays a constant of `Api`.

In C#, a call that fails throws `<Name>Exception`, a `public sealed class` deriving from `Exception`
whose `Error` property holds the `<Name>Error` and whose message is the name of that member. In
Zig, the errors are the error set `<Name>Error`, of the same members and `Unknown`; the integer the
call returned stays reachable through the raw layer, and the error set has no member for it.

| Return | CΔ | C# | Zig |
|---|---|---|---|
| a status with one success and no `ann.out` parameter | `Result<Void, <Name>Error>` | `void` | `<Name>Error!void` |
| a status with one success and one `ann.out` parameter | `Result<T, <Name>Error>`, `T` the parameter's projected type; the parameter leaves the signature; an owned value the call wrote though it failed, as `ann.out(when: always)` allows, is released before the error returns | `T`, the rest as CΔ, released before the exception is thrown | `<Name>Error!T`, the rest as CΔ |
| a status with several successes | `Result<<Status>, <Name>Error>`, the success that was returned | `<Status>` | `<Name>Error!<Status>` |
| `ann.owned` pointer | the owner struct; `T?` when it is also `ann.optional` | as CΔ | the owner struct; `?T` when it is also `ann.optional` |
| `ann.text` pointer | a `string` over the bytes up to the NUL, or of the length of its sequence, not validated (`string` is UTF-8 by convention); null gives `""`, or `null` as `string?` when `ann.optional` | a `string` decoded from UTF-8, invalid sequences replaced; null gives `""`, or `null` as `string?` when `ann.optional` | `[:0]const u8` over the bytes up to the NUL, or `[]const u8` of the length of its sequence; null gives `""`, or `null` as `?[:0]const u8` when `ann.optional` |
| `ann.bool`, `ann.enum(type)`, `ann.flags(type)` | `bool`, that enum, that enum | as CΔ | `bool`, that enum, that packed struct |
| `ann.typed` | `ref T`, the function generic over `T : struct`; with `ann.optional`, a null pointer is `Unsafe.NullRef<T>()` | as CΔ, over `T : unmanaged` | `*T`, the function taking `comptime T: type` first; `?*T` with `ann.optional` |
| `ann.typed(table)` | `Interface<T>`, the function generic over `T`, an interface projected from a table of the `self` or `object` form, which `[CTable]` names, so the projection converts the pointer through that table's bridge; a `T` of another form is `CD6024`; with `ann.optional`, `Interface<T>?` | as CΔ | the table's projected type, the function taking `comptime T: type` first |
| a pointer to a struct that is not an owner, a table or a text | `ref T`, or `ref readonly T` for a `const` pointee, over the struct C holds, which the caller may use for as long as the C API says, as for a text; with `ann.optional`, null is `Unsafe.NullRef<T>()` (D352) | as CΔ | `*T`, or `*const T`; `?*T` with `ann.optional` |
| `ann.sequence(count)` | `Span<T>`, or `ReadOnlySpan<T>` for a `const` pointee, over what C holds, of the length `count` gives, bytes for `void`; null is the empty span; `count` leaves the signature when it is an `ann.out` parameter (D352) | as CΔ | `[]T`, or `[]const T`; null is the empty slice |
| `ann.sequence(count)` of pointers to a struct that is not an owner, a table or a text | `ReadOnly<Struct>Refs` for a `const` pointee, with the property `Length` and an indexer that gives `ref readonly T`, or `<Struct>Refs` for one that is not `const`, whose indexer gives `ref T`, as `ReadOnlySpan<T>` and `Span<T>` are: a read-only view over the pointers C holds, generated beside the struct, valid as a returned span is; null is the empty view; `count` leaves the signature (D387) | as CΔ | `[]const *const T`, or `[]const *T` |
| other | the raw type, or a refusal when it is a pointer | as CΔ | as CΔ |

### Parameters

| Parameter | CΔ | C# | Zig |
|---|---|---|---|
| the receiver | `this` of the owner struct's method; with `ann.consumes`, the method also sets `Handle` to null | as CΔ | `self: <Name>` of the owner struct's method; with `ann.consumes`, `self: *<Name>`, and the method sets `self.*` to `undefined` |
| `ann.out` | `out T`, assigned `default` when the call fails; an owned one is the owner struct | as CΔ | `*T`, the C pointer to it passed; an owned one is the owner struct |
| `ann.inout` | `ref T` | as CΔ | `*T` |
| `ann.inout` with `ann.text`, a pointer to a `char` pointer | `ref CString`, the text the callee may replace (D358) | refused as `ann.text`, as a text sequence C may write is | `*[*:0]const u8`, or `*?[*:0]const u8` with `ann.optional` |
| `ann.sequence(count)` | one `Span<T>`, or `ReadOnlySpan<T>` for a `const` pointee, and `count` leaves the signature; the length passes through a checked conversion | as CΔ | one `[]T`, or `[]const T` for a `const` pointee, the rest as CΔ |
| `ann.sequence(count, written)` or a `count` that is `ann.inout` | the span, and the method returns the part produced, in its `Result` when it has a status | the span, and the method returns the part produced | the slice, and the function returns the part produced, in its error union when it has a status |
| `ann.text` with a sequence | `string`, its bytes and length passed | `string`, encoded to UTF-8 without a NUL, its bytes and length passed | `[]const u8`, its bytes and length passed |
| `ann.text(depth: 1)` with a sequence | `Span<CString>`, or `ReadOnlySpan<CString>` for a `const` pointee, since a `CString` has the layout of a `char` pointer | `ReadOnlySpan<string>` for a `const` pointee, each encoded as `ann.text` alone and their pointers passed in a buffer of the same kind; refused as `ann.text` otherwise | `[][*:0]const u8`, or `[]const [*:0]const u8` for a `const` pointee |
| `ann.text` alone | `CString`; a constant `string` converts to it, a run-time one through `ToCString` ([../std.md](../std.md#stdc)) | `string`, encoded to UTF-8 with a NUL on the stack when it is short, else in a buffer of `ArrayPool<byte>.Shared` returned after the call | `[:0]const u8` |
| `ann.optional` owner or text | `T?`, null passed when absent | as CΔ | `?T`, null passed when absent |
| `ann.bool`, `ann.enum(type)`, `ann.flags(type)` | `bool`, that enum, that enum | as CΔ | `bool`, that enum, that packed struct |
| `ann.default(value)` | the same type with the default argument `value`; followed by a projected parameter without one, `CD6022` on the annotation | as CΔ | the same type; Zig has no default argument, so the parameter stays |
| a function pointer with `ann.context(scope: call)` on another parameter | a delegate parameter, the delegate of the callback (below); the projection passes the callback's trampoline as the callback and the address of its cell, on the caller's frame, as the context; a lambda passed to it may capture, its frame living as long as the call; the context parameter leaves the signature | a delegate parameter; the projection passes an `[UnmanagedCallersOnly]` trampoline as the callback and a `GCHandle` of the delegate, freed when the call returns, as the context; the context parameter leaves the signature `context: anytype` and then `comptime <callback>: fn (@TypeOf(context), ...) R`, in the place of whichever of the context parameter and the function pointer comes first, since the callback's type names the context's; the projection passes a `callconv(.c)` trampoline made at compile time for that function and `context` as the context |
| a struct whose type has `ann.tag(value)`, by `const` pointer | `in T`; the projection passes a copy whose `tag` field, the one named by the struct's own `ann.chain`, holds `value`; without `ann.chain` the declaration is refused as `ann.tag` | as CΔ | `*const T`, the rest as CΔ |
| a struct whose type has `ann.size(field)`, by value or by `const` pointer | `T` or `in T`; the projection passes a copy whose `field`, and that of every struct with `ann.size` the copy holds in a field, holds the struct's size | as CΔ | `T` or `*const T`, the rest as CΔ |
| a struct that is not an owner, a table, a text or a sequence, by `const` pointer, with no `ann.optional` and no `ann.kept` | `in T`, its address passed, never null | as CΔ | `*const T` |
| `ann.typed` | `ref T`, or `in T` for a `const` pointer, the function generic over `T : struct`, the address passed | as CΔ, over `T : unmanaged` | `*T`, or `*const T` for a `const` pointer, the function taking `comptime T: type` first |
| `ann.typed` on an `ann.out` `void` pointer to pointer | `out Span<T>` of one element, the function generic over `T : struct`, over the memory of `T` that C gives (D352, D386) | as CΔ | `*T`, in the return or the error union, the function taking `comptime T: type` first |
| `ann.out` with `ann.borrowed` on a pointer to a pointer to a struct that is not an owner, a table or a text | `out Span<T>`, or `out ReadOnlySpan<T>` for a `const` pointee, of one element over the struct C holds, empty when C wrote null with `ann.optional`; with a status it stays in the signature and the call answers `Result<Void, <Name>Error>`; null is a panic without `ann.optional`; without `ann.borrowed` or `ann.owned` it is refused (D362, D386) | as CΔ | `*T` or `*const T`, `?*T` with `ann.optional`, where any `ann.out` value goes: in the error union, or through a parameter that points to it |
| `ann.out` with `ann.text` | the out parameter, or the value of the `Result`, projected as an `ann.text` return is (D352) | as CΔ | as CΔ |
| a struct by `const` pointer with `ann.optional` | `T?`; the projection passes the address of a copy, or null when absent (D352) | as CΔ | `?*const T` |
| `ann.sequence(count)` of a table of the `self` or `object` form | `ReadOnlySpan<Interface<I<Name>>>`, or `Span` for a pointee that is not `const`, passed as it is, since the interface value of these forms has the layout of the pointer C holds; `count` leaves the signature (D352) | `ReadOnlySpan<I<Name>>`, the pointer of each value copied into a buffer on the stack when the count is small, else in one of `ArrayPool<nint>.Shared` returned after the call | `[]const <Name>` and then `scratch: []*anyopaque`, into which the projection copies the `ptr` of each value; a `scratch` shorter than the sequence is illegal behavior; a table with a slot that receives such a sequence has no `implement`, which the surface lists as `no implementation`, since making the values from C's pointers would allocate |
| `ann.typed(table)`, also on an `ann.out` parameter | `Interface<T>`, as for a return, its pointer passed or written; an `ann.out` one is the value of the out parameter or of the `Result` | as CΔ | as for a return |
| function pointers with `ann.context(scope: once)` on another parameter | `IAllocator allocator` as the first parameter and a delegate parameter for each callback, all in one cell from the allocator, which the trampoline of `last` frees after its delegate returns and the call frees when it fails (D351, D371) | a delegate parameter for each callback, the projection keeping them in one `GCHandle` that the trampoline of `last` frees after its delegate returns, and that the call frees itself when it fails | `context: anytype` and a `comptime <callback>` for each callback, as for `call`; the caller keeps the context alive as long as CΔ does |
| a function pointer with `ann.context(scope: owner)` or `ann.context(scope: kept)` on another parameter | `IAllocator allocator` as the first parameter and a delegate parameter; its cell comes from the allocator and is held by the receiver, or for `kept` by the owner `key` names, which chains the cells of several calls and whose `Dispose` frees them; the delegate parameter is `[Stored]`; the call frees it when it fails; a `kept` whose `key` is not an owner is refused as `ann.context` (D371) | a delegate parameter; the projection keeps a `GCHandle` of it in a table of the owner's handle and frees it in the owner's `Dispose`, or, for `kept`, when what `ann.kept` names is released; the call frees it when it fails | `context: anytype`, a pointer the caller keeps alive as long, and `comptime <callback>` as for `call` |
| `ann.lent(until)` | the form the parameter has without it; the caller keeps the memory alive and unmoved until the callback `until` returns (D374) | `Memory<T>`, or `ReadOnlyMemory<T>` for a `const` pointee, with `ann.sequence`, pinned with `Pin()`, its `MemoryHandle` kept beside the `GCHandle` of the `until` delegate and disposed after that callback returns or when the call fails; without `ann.lent`, a parameter with `ann.kept` is refused as `ann.kept` rather than pinned for the call only | as CΔ |
| a function pointer with `ann.context(scope: copied, size)` on another parameter | a delegate parameter; the projection passes the callback's trampoline, the address of its cell on the caller's frame and the cell's size for `size`, which leaves the signature, and the trampoline reads the delegate from the copy C hands it; a lambda passed to it captures as where C keeps the callback, since the copy outlives the call (D373) | a delegate parameter; the context is the `nint` of a `GCHandle` of it, copied as bytes, freed after the callback returns | `value: anytype`, copied by C, and `comptime <callback>` as for `call` |
| a function pointer with `ann.context(scope: replaced)` on another parameter | `IAllocator allocator` as the first parameter and a nullable delegate parameter, null passing a null callback and context; the projection keeps the cell in the owner the replacing call receives, or in a static of the function when it receives none, and frees the one it replaces after the call (D373) | a delegate parameter, or null; the projection keeps its `GCHandle` in a static of the function and frees the one it replaces after the call | `?*T` and `comptime <callback>` as for `call` |
| `ann.default(value)` on a parameter that has no projection | none: the parameter leaves the signature and the call passes `value` | as CΔ | as CΔ |

The delegate of a callback is `public delegate R <Name>(...)`, named after the callback's typedef,
or `<Function><Parameter>` when it has none (for a field, `<Struct><Field>` and the declarator name
of the parameter, or `Arg<position>` when the declarator names none). The typedef's name goes to the
callbacks with no annotation of their own (no `c.annotated` mark), which share it when they all
project alike; every other callback, and all of them when they do not, takes the name it would have
without a typedef. Its parameters are projected by the same table and named as the
declarator of the function pointer names them, or `arg<position>` where it names none. With
`ann.stop(when)` it returns `bool`, `true` to continue, and the trampoline returns what `when` asks
for to stop. A parameter of a callback that is a pointer to a struct that is not an owner, a table, a text or a
sequence, with no `ann.optional`, is `ref T`, or `in T` for a `const` pointee, valid during the
call. A parameter of a callback with `ann.text` and no sequence is a `CString`, valid during the
call, or `CString?` when `ann.optional`; it converts implicitly to `string`
([../std.md](../std.md#stdc)). A parameter of a callback with
`ann.sequence(count)` is a `Span<T>`, or `ReadOnlySpan<T>` for a `const` pointee, over what C
holds, valid during the call, bytes for `void`, and `count` leaves the signature; one with
`ann.out` is `out T`, which the trampoline writes through C's pointer after the delegate returns;
a pointer to a table is `Interface<I<Name>>`, made through the table's bridge; and one with
`ann.typed` is `ref byte`, or `in byte` for a `const` pointee, as on a slot (D353). One with
`ann.typed(table)` is `Interface<T>`, the delegate generic over `T` and the function it is passed to
taking a type parameter of its own for it after its others, in Zig a `comptime T: type` the
callback's type names; in a field of a struct, a callback of a slot, a callback kept past the call,
or where a function would need more than one such type parameter, it is refused as `ann.typed`. One with `ann.out` and `ann.owned` is `out` the owner, whose handle the trampoline
writes and which C ends, the trampoline ending it instead when the callback fails or C passed null
for an optional output, as the trampoline of an implemented slot does in the same two cases; a sequence of tables is refused in
Zig as `ann.sequence`, since making the values would allocate; one with
`ann.out` and `ann.text` is refused as `ann.text`, since the callee has no memory C may hold after
it returns (D363). When a callback fails, by an
error of its status or an exception, its trampoline writes the zero value to each `ann.out` pointer
C passed before it returns the failure (D361). A function pointer with no
`ann.context`, or a callback with a parameter or return that would
project to a raw pointer, is refused as `raw pointer`.

The delegate of a callback has the C ABI and carries `[CCallback]`
([../language/generics-interfaces-delegates.md](../language/generics-interfaces-delegates.md#delegates-of-c-callbacks)).
A lambda or a method converted to it compiles to a C function of the callback's raw signature,
which converts the parameters as this section says and runs the body. A delegate C gives, as an
implemented slot or an export receives, is C's function pointer and context, and invoking it calls
the one with the other, converting the arguments as a call into C does ([Parameters](#parameters)).
C keeps one context for the callbacks of a call, so the projection puts their delegates in one cell,
a struct of the delegates generated beside the function, passes the cell's address as the context,
and passes as each callback a trampoline that reads its delegate from the cell and invokes it.
Callbacks that share a context share the cell. With `scope: call` the cell is on the caller's
frame. A cell C keeps past the call comes from the allocator the function takes first, and one the
allocator cannot give panics with `out of memory`; it is freed when the scope ends, as the table
above says for each scope, and when the call fails. Where C keeps the callback past the call, a
lambda or a method passed to it captures nothing or one `Handle<T>`, and any other capture is
`CD2002`, since its frame dies with the call.

In C#, the delegate is the same, a text parameter of a callback is a `string` decoded for the call,
and `ann.text(depth: 1)` with a sequence is a `string?[]` decoded for the call. An exception thrown
by the delegate is caught by the trampoline, which returns what `ann.stop` asks for to stop, or, for a
status return, the first error member of its status type, which is `-1` for `nonnegative` and `1`
for `zero` when the type has no members, or else the zero value of the return, after writing the zero value to each `ann.out` pointer C passed, as
any failed callback does (D361), and the projection rethrows it, with its stack trace, after the C call
returns. In Zig, the callback is the comptime function of the Parameters table, whose parameters
follow the same rules: a text parameter is `[:0]const u8`, or `?[:0]const u8` when `ann.optional`,
`ann.text(depth: 1)` with a sequence `[]const ?[*:0]const u8`, a struct pointer `*T` or
`*const T`, a sequence `[]T` or `[]const T`, an `ann.out` `*T`, a table its Zig value, and
`ann.typed` `*u8` or `*const u8`; with `ann.stop(when)` it returns `bool`, `true` to continue.

### Tables

A struct with `ann.table` is projected as `public interface I<Name>`.

```csharp
public interface IAssembly
{
    Result AddInstance(string name, string part, string? section);
    Result Bind(string instance, string slot, string target);
}
```

Each function pointer field is a method named as a function would be, without the parameter by
which the slot finds its object, its other parameters and its return projected by the tables above:
a slot follows every rule of [Parameters](#parameters) and [Status](#status), and a parameter or a
return that is a table of any form is `Interface<I<Name>>`. A parameter has the name its
declarator gives it, `arg<position>` when the declarator gives none. A field with `ann.hidden`,
`ann.context` or the table's `size` is not projected. A table with another field that is not a
function pointer, or with a slot that lacks the parameter its form names, is refused as
`ann.table`.

A slot whose return or `ann.out` parameter is `ann.owned(release)` with `release` a slot of the
same table gives an owner that also holds the table value it came from, a public field `Source` of
the table's projected type beside `Handle`, and its `Dispose`, `Close` or `deinit` calls that slot
of `Source` with `Handle`. The slot `release` is a method of the interface that takes the owner,
so an implementation ends what it gave, and a caller ends it by disposing it (D352). A struct that
more than one release ends has one owner per release: the owner of a release slot is named
`<Table><Name>`, after the table's projected name and the struct's, and the owner of a release
function keeps `<Name>`; a struct with one release keeps `<Name>` (D354).

A slot parameter, output or return with `ann.typed` is over `byte` in every language, since a C
table cannot dispatch a generic method: `ref byte` or `out Span<byte>` of one byte in CΔ and C#, `*u8` in Zig, which
the caller reinterprets as the type it chose (D352, D353). `ann.typed(table)` there is refused as `ann.typed`, as a caller-chosen
table is a type parameter the slot would need.

The trampoline of an implemented slot writes the zero value to each `ann.out` pointer C passed
when the implementation fails, as a call into C assigns `default` to its outputs. A receiver with
`ann.optional` may be null: the trampoline then returns what it returns for an exception
([Callbacks](#parameters)), without calling the implementation, and writes the zero value to the
outputs. An `ann.out` parameter with `ann.optional` may be null, and the trampoline then gives the
implementation a local and does not write it back. Without `ann.optional`, a null pointer is a
broken contract the trampoline does not check, as C does not (D353).

A slot a function would refuse, as one that returns a raw pointer, is left out of the interface
and listed as refused, and the table is then projected for calling the slots C fills, with no
`Of`. So is a table with a slot a CΔ struct cannot answer: one with a sequence the caller fills, a text sequence or a text return. The surface lists them as `no implementation`.
A slot of these kinds with `ann.optional` does not take the `Of` away: no implementation declares
it, and the table an implementation makes holds null in it, in C# and Zig alike (D365); a CΔ struct
that declares it is `CD6026`.

A slot that takes a callback is implemented (D371): the implementation takes the delegate of
[Parameters](#parameters), which is the function pointer and the context C passed, keeps it as long
as the scope of its `ann.context` lets C use it, and calls it. Calling the slot through a value C
filled passes the cell on the caller's frame with `scope: call`. With a scope past the call the
interface method, which an implementation declares and C calls, takes the delegate only, and a
caller calls the slot through an extension method of the table's interface value of the same name
that takes `IAllocator allocator` first, for the cell, as any projected function whose callback C
keeps. The extension method returns the delegate over the cell, and its caller calls `Dispose` on
it once C no longer uses the callback (D393); calling the interface method there is `CD2017`. In C# the method of `<Name>Base` takes the delegate, which the trampoline makes over the
pair, and the method of `<Name>Table` takes the delegate and keeps its `GCHandle` as the scope
says: with `scope: owner` or `scope: kept` whose `key` is no owner, the `<Name>Table` holds it, is
`IDisposable`, and its `Dispose` frees it; a `kept` with a release is refused as `ann.context`. In Zig the slot takes `<Callback>`, a `struct { context, function }` with
`invoke`, for both sides.

A table of the form `self`, `object` or `context field` lives in the one place ahead of the
struct's fields, so a CΔ struct implements at most one interface projected from such a table; a
second is `CD6027`, at the struct, and goes on a struct of its own (D389).

The form of the table decides what `Interface<I<Name>>` holds and what a CΔ struct implementing the
interface carries:

| Form | `Interface<I<Name>>` | A C value of it | An implementing struct |
|---|---|---|---|
| `self` | a pointer to the table | a pointer to the table | a copy of the table ahead of its fields |
| `context` | the fat pointer of every [interface value](../language/generics-interfaces-delegates.md#2-as-a-value-dynamic-dispatch), the context and the table | a pointer to the table and its context, side by side in parameters or fields, or the context in a field of the table | nothing |
| `object` | a pointer to the object | a pointer to the object | a pointer to a static table ahead of its fields |

A table of the `context` form whose context is a `void` pointer field of the table with
`ann.context` (`callback` naming the slot that receives it) is the form `context field`: the
context is read from the field of the table, nothing is passed beside the table, and an
implementing struct carries a copy of the table as `self` does, with the field set to the struct's
address.

A C value of the `object` form is a pointer to a struct whose first field is a pointer to the
table. A C value of the `context` form in parameters is the parameter that points to the table with
the `void` pointer parameter whose `ann.context` names it as `callback`: they become one parameter
of the interface, and the context parameter leaves the signature.

The interface carries `[CTable(table, form, bridge)]`
([attributes](../language/intrinsics-attributes.md)), which names the C struct, its form and the
class of the projection that calls the slots, fills the table and converts between the interface
value and the pointers C holds. Its `LeftNull` names the methods of the optional slots no
implementation can answer (D365), when there are any.

Wherever the C declarations hold a value of the table, in parameters, a return, an `ann.out`
parameter or fields, the projection holds `Interface<I<Name>>` in its place, so a table crosses
between C and CΔ unchanged, and an owner whose value is the table holds the interface value.
Calling a method on an interface value calls the slot with what its form passes. A field of a
struct that holds a pointer to a table is read and written in place with an extension property
named after the field, of the interface value's type (D381).

`Interface<I<Name>>.Of(ref x)` fills the copy of the table the struct carries, or points the object
at the static table the projection built once, writing the table's `size` field with the table's
size, then gives the value the form holds. The slots the type implements are known when `Of` is
instantiated, also for a type parameter, and the static table holds the slots of an `ann.optional`
method only for the types that implement it. Each function finds the struct at the address its slot receives, so the struct may
move between two calls of `Of`, and a `default` struct implements the interface as any other does.
A struct with explicit layout cannot implement an interface of the forms `self`, `object` or
`context field`, whose value is a pointer to a table the struct carries or points to,
(`CD6020`), and no interface extends one of them (`CD6021`), so an interface value of these forms never converts to another interface; a struct with automatic layout keeps the table at its start. The helper types,
`<Name>Bridge`, `<Name>Entry`, `<Name>Slots`, `<Name>Tables` and `TableBits`, are `internal`, in C#
as well (D391). When C keeps the value, the struct must outlive that use and stay where it is, as for
any pointer C keeps.

A slot with `ann.optional` is a method with a default body, which returns `default` and assigns
`default` to its `out` parameters. Calling it runs that body when the slot is null or, for a table
with `size`, when the slot ends past the size the table holds. An optional slot an implementing
struct does not implement is null.

A table the CΔ projection refuses, or projects with no `Of`, is refused in C# and Zig, or projected
there with no implementation, alike.

In C#, the interface is the same, without `[CTable]`, and two classes implement it.
`public sealed class <Name>Table` wraps a value C filled, holding what the form holds, and its
methods call the slots. `public abstract class <Name>Base : I<Name>, IDisposable`, whose methods are
abstract, or virtual with the default body for an `ann.optional` slot, is the class a C#
implementation derives from: its constructor allocates with `NativeMemory` what C sees of the form,
a copy of the table with a slot per method that the type overrides or that is not optional, and
takes a `GCHandle` of the object, placed where the form finds its object: after the table for
`self` and `context field`, as the context for `context`, and after the pointer to the table for
`object`; `Dispose` frees both, and the value must not be used by C after it. Wherever C holds a
value of the table the projection holds `I<Name>`: a `<Name>Table` passes the value it wraps and a
`<Name>Base` its own, another implementation is an `ArgumentException`, and a value C returns is a
`<Name>Table`. An exception thrown by a method that C calls is handled as for a callback, rethrown
when the projected call in progress on the thread returns; with no such call, the process ends with
`Environment.FailFast`.

In Zig, a table is `pub const <Name> = struct { ptr: *anyopaque, vtable: *const raw.<Table> }`, with
a method per slot that calls it, `ptr` being what the slot receives to find its object: the table
itself for `self` and `context field`, the context for `context`, and the object for `object`.
`implement(comptime T: type) *const raw.<Table>` gives a table built at compile time of trampolines
of the methods of `T` named as the slots, a slot `T` has no method for null, with `size` written.
For `context`, `.{ .ptr = value, .vtable = <Name>.implement(T) }` is the value of a `*T`; for
`self` and `context field`, `T` is an `extern struct` whose first field holds a copy of that table,
the context field set to its address; for `object`, `T` is an `extern struct` whose first field
points to it. Calling a method whose optional slot is null returns the zero value of its return.

### Enumerations

A function with `ann.enumerate(count, items, incomplete)` gives two members: `<Name>Count(...)`,
which calls it with `items` null and returns the count, and `<Name>(..., Span<T> items)`, which
calls it with room and returns the part filled, in its `Result` when it has a status; `incomplete`
counts as a success there only, so the status lists the other successes. Nothing is allocated: the
caller owns the span.

In C#, the pair is the same, and the second returns the `Span<T>` filled or throws. In Zig, it is
`<name>Count(...)` and `<name>(..., items: []T)`, which returns the `[]T` filled, in its error union
when it has a status.

### Names

Methods and functions take the C name without the prefixes in the `functions` style; members of a
receiver keep it as it is, so `sqlite3_close` on `Database` is `Close`, and the name is not
shortened by the owner's. Two members that would have
one name and one signature are a refusal of the second, in key order.

C# names follow the same rules, with the `case` options of
[../language/c-interop.md](../language/c-interop.md#projection). Zig names do not take `case`:
types and the members of an error set are in the `pascal` style, functions and methods in `camel`,
and fields, parameters, constants and enum members in `snake`, words joined by `_` in lower case.
A Zig name that is a keyword or a primitive type is written as `@"name"`. Two members that would
have one name in Zig are refused there as `duplicate`, since Zig has no overloads. A field that
would have the name of a method of its struct is written `<name>_raw`, or `<name>_slot` for a
function pointer, since Zig has one namespace for both.

## Surface

The surface of a projection is its file `<Namespace>.surface`: a line per projected type, `struct`,
`enum`, `delegate` or `class Api` and its name, with its members on the lines after it, indented by
two spaces, each as its name, its parameters as C# and `->` its return; enum members and the
constants of `Api` as `Name = value`; a delegate's one member as `Invoke`; the `Dispose` extension
of an `ann.owner` struct under `class Api`, at the struct's key, as
`Dispose(this <Struct> value) -> void`. Types are sorted by name and members by IR key, then a line
`skip <key>: <reason>` follows per refusal, sorted by key. Every declaration the import projects is
either in the surface or on a `skip` line. `cdc project --surface` writes it, and
`cdc project --check` fails when the build's surface differs from the committed one, printing the
difference.

```text
struct Database
  Close() -> Result<Void, SqliteStatusError>
  Exec(CString sql) -> Result<Void, SqliteStatusError>
skip sqlite3_mprintf: variadic
skip sqlite3_prepare_v2: raw pointer
```

## Other languages

```bash
cdc project [project] --lang csharp --out bindings/csharp [--target x86_64-windows-gnu]
cdc project [project] --lang zig --out bindings/zig
cdc project [project] --lang zig --out bindings/zig --check
```

`cdc project --lang` projects every import of the project that has `Project` set into the language
`csharp` or `zig`, and writes the files of each into the directory `--out` names. It reads the same
annotations and options as the build, and the options of
`<Namespace>.<lang>.projection` beside them
([../language/c-interop.md](../language/c-interop.md#projection)). It writes no project file, no
package and no build script: building the files is the consumer's. The CΔ projection is not
written by `cdc project`, since the build makes it (D268); it is checked by its surface.

### Files

| Language | Files of an import |
|---|---|
| C# | `<Namespace>.cs`, the projection; `<Namespace>.Raw.cs`, its raw layer; `<Namespace>.csharp.refusals` |
| Zig | `<namespace>.zig`, the projection; `<namespace>.raw.zig`, its raw layer; `<Namespace>.zig.refusals` |
| both | `<Namespace>.shim.c`, when the [shim](#shim) of the import has a declaration |

`<namespace>` is the namespace in the `snake` style. A refusal file has a line
`skip <key>: <reason>` per refusal of that language, sorted by key, and is written when it is empty.

The directory also holds `.cdelta-project`, the index of what `cdc project` wrote there: one line
per file, its path relative to the directory, sorted. A file of the previous index that the run does
not write is removed, and a file the index does not list is never touched, so the directory may hold
other files.

`--check` writes nothing. It fails, printing each reason, when a file the run would write differs
from the one in the directory, when a file of the directory's index is one the run would not write,
or when a declaration of an import is neither projected nor on a line of its refusal file. The bare
`cdc project --check` compares surfaces, as [Surface](#surface) says.

### Targets

The files are written for `--target`, a triple of
[../language/modules-build.md](../language/modules-build.md#targets) or `native`, the default. A
declaration whose projection is spelled differently for another tier 1 target of the same pointer
size is refused as `layout`, so the files for one of them serve all of them. The headers of an
import are found once, for `--target`, and the same files are read for every compared target with
that target's C library, so the comparison does not depend on the headers installed on the machine.

### References

A reference to a type of another namespace that the same run projects is written with that type's
full name. Any other reference to a declaration outside the import, such as a type of an import
the project does not project, is refused as `foreign`.

The C# files declare their types with the accessibility of the class that carries `[Import]`. The
declarations of a Zig raw layer are `pub`, so the projection reaches them, and the projection
declares `pub const raw = @import("<namespace>.raw.zig")` when that class is public, and the same
without `pub` otherwise.

### Shim

The shim analysis of `CDelta.Projection` lists the declarations that a language calling C through
symbols cannot reach: `static inline` functions, `static const` arrays and object-like macros that
evaluate to a constant address. When it lists any, the Driver has `Backend.C` write
`<Namespace>.shim.c`: the `#include` lines and defines of the import, then for each of them a
function with external linkage named `cdelta_shim_<name>`, which calls the `static inline` function
with its parameters, or returns the address of the array or the value of the macro. The C# and Zig
raw layers call these functions in their place. A `[CMacro]` declared by hand is not projected.
Building the shim, and linking it, is the consumer's.

### The C# raw layer

`<Namespace>.Raw.cs` holds the import as the stubs do, written from the IR: the class that carries
`[Import]`, with its name and namespace, holding the declarations with their C names. The file
of the first namespace in ordinal order starts with `[assembly: DisableRuntimeMarshalling]`, once
for the assembly, and every signature is blittable:

| C | Raw C# |
|---|---|
| a function | `[LibraryImport(library)]` of a `static partial` method, `library` the `library` option of `<Namespace>.csharp.projection`; a function of the shim from `<Namespace>.shim`, with `EntryPoint` its name in the shim |
| `long`, `unsigned long` | `CLong`, `CULong` |
| `intptr_t`, `uintptr_t`, `ptrdiff_t`, `size_t` | `nint`, `nuint`, `nint`, `nuint` |
| a fixed array field | a field of a struct with `[InlineArray(n)]` of the element, named `<Field>Buffer` and nested in the struct |
| a function pointer | `delegate* unmanaged[Cdecl]<...>` |
| a bit-field | a property that reads and writes its bits of the storage unit, which is a private field |
| a `static const` array | a `ReadOnlySpan<T>` property over the address the shim returns, of the array's length |

### The Zig raw layer

`<namespace>.raw.zig` holds the import written from the IR, never through `@cImport`: a
`pub extern fn` per function, with C names and the Zig types of the C types (`c_int`, `c_long`,
`usize` for `size_t`), an `extern struct` or `extern union` per struct or union, a `pub const`
per constant, and the functions of the shim as `pub extern fn` under their shim names, with a
`pub const` of the C name for each.
A struct with a bit-field is refused as `layout`, and so is every declaration that uses it.
