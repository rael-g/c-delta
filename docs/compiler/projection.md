# Projections

`CDelta.Projection` analyses the declaration layer of the IR for every projection, and
`CDelta.Projection.CSharp` writes the CΔ projection of an import with `Project`
([../language/c-interop.md](../language/c-interop.md#projection)) from those analyses (D268, D269).
A projection reads declarations, their types and their annotations
([ir.md](ir.md#annotations)); it never reads a header or a body.

## Analyses

`CDelta.Projection` answers, for one import set and its options, what each declaration is:

| Analysis | Result |
|---|---|
| owners | every struct or opaque type a pointer to which is `ann.owned` somewhere (a return, an `ann.out` parameter, a field), with its `release` function; and every struct with `ann.owner` |
| receivers | for each function, the owner that its first parameter pointing to an owner points to, wherever that parameter stands, unless the options make it `free` |
| shape | for each function: `status` when it has `ann.status`, directly or through its return's enum; the `ann.out` parameters it answers through; its sequences, texts, callbacks and enumerations |
| status types | for each `ann.status`, the members that are successes and those that are errors |
| names | the projected name of every declaration, member, parameter and field, from the options |
| refusals | the declarations that are not projected, each with its reason |

A declaration is refused, and its raw import stays, when its projected signature would expose a raw
pointer other than an owner's `Handle`, when it uses a form this document does not define yet
(`ann.kept`, `ann.context` with a scope other than `call`, a variadic function), or
when the options `skip` it or a type its projection names. A refusal is not a diagnostic: it is a
line of the surface, so a package sees it as a diff. Its reason is one of `variadic`, `skip`,
`raw pointer`, `duplicate`, `layout`, or the name of the annotation whose form is not defined, such as
`ann.kept`. Only the declarations the import's `Only` prefixes keep are projected, as for the
stubs. Annotations that contradict each other are `CD6017` where they are
read.

## Output

The projection of an import is one file, `obj/cdelta/imports/<Namespace>.csz`, written in the same
build step as the stubs and cached with them. It declares, in the namespace `Project` names:

- one `public static class Api`, holding the constants and the functions that have no receiver;
- a struct per owner, an enum per enum and per status type, a delegate per projected callback.

Its bodies call the raw import through the full name of the class that carries `[Import]`, and
the generic helpers of `Std.C` where one fits. The projected file is CΔ like any other source:
it is bound, checked and lowered with the package.

## Forms

### Types

| Declaration | Projection |
|---|---|
| integer constant | `public const` of `Api` with the C value and type |
| enum | an enum with the same underlying type; a member drops the prefixes, then the words that repeat the enum's C name at its start (`VK_FORMAT_R8_UNORM` of `VkFormat` is `R8Unorm`) |
| enum with `ann.flags` | the same, with `[Flags]` |
| owner | `public struct <Name> : IDisposable { public <raw>* Handle; public void Dispose(); }`, so `using` ends it; `Dispose` calls `release` with `Handle`, and `default` for its other parameters, when it is not null and sets it to null; when `release` has a status, the struct also has `Close()`, which returns its `Result`, and `Dispose` discards it; `release` itself is not projected as a method |
| struct with `ann.owner(value, release)` | the raw struct is used, and the projection adds an extension `Dispose()` that calls the function in `release` with `value` |
| other struct | `public struct <Name>` of the same layout ([Structs](#structs)), or the CΔ type its `type` option names, read and written in place since the two share their layout |
| union | the raw declaration is used as it is, or the CΔ type its `type` option names |

An owner struct is the only place a raw pointer is public, as `Handle`, so code can still reach the
raw import with it.

### Structs

A struct that is not an owner or a table is projected as a struct of its layout, whose name follows
[Names](#names) and whose fields take the members' style:

| Field | Projection |
|---|---|
| one whose projected type has the C field's layout: an enum, `ann.enum`, `ann.flags`, `ann.text` (a `CString`), an owner, a table's interface value, a projected struct, a fixed array of these | a public field of that type |
| `ann.sequence(count)` and its count | private, read with a method named after the pointer field that returns `Span<T>`, or `ReadOnlySpan<T>` for a `const` pointee, and written with `With<Field>(span)`, which returns a copy with both set, the length through a checked conversion |
| `ann.bool` | private, read with a method named after the field that returns `bool`, and written with `With<Field>(bool)`, which returns a copy |
| `ann.hidden` | private |
| a function pointer | a public field of its function pointer type, named `<Name>Slot` when the struct also has a method of that name, or as [Structs with function pointers](#structs-with-function-pointers) says |
| a pointer with no other form | none: the struct is refused as `raw pointer`, and its raw declaration is used where it appears |

A struct with a bit-field, a flexible array member or a layout other than the target's default is
refused as `layout`, and so is one with a field of a struct refused for any reason; its raw
declaration is used where it appears. A struct with `ann.tag` is projected as any other.

Wherever the C declarations use the struct, by value, by pointer or in a field, the projection uses
the projected struct, passing its address as the raw struct's, since the two share their layout.

### Structs with function pointers

A struct without `ann.table` that has function pointer fields beside data fields is projected as
a struct: its data fields by the rules of any struct, and each function pointer field as a field
of its function pointer type, which C code fills and a CΔ function may fill. A function pointer
field with a parameter that is a pointer to the struct itself also gives an extension method on
`ref` of the struct, named as a function would be, that passes the struct's address for that
parameter and projects its other parameters and its return by [Parameters](#parameters) and
[Status](#status); one it would refuse is listed as refused, and the field stays.

The function pointer fields that a `void` pointer field with `ann.context` names as its callbacks
are `public interface I<Name>`, `<Name>` the struct's, a method per field without the parameter
that receives the context, projected as a slot of a table of the `context` form, an `ann.optional`
field a method with a default body. The fields and the context field are private, and the struct
has `With<Context>(Interface<I<Name>> value)`, named after the context field, which returns a copy
with every slot set from the value's table, a slot the value's type does not implement null, and
the context field set to the value's context. The value must outlive the scope of the
`ann.context`, as any value C keeps.

```csharp
public interface INodeTypeDesc
{
    Result<Void, ResultError> Update(ref NodeCtx ctx, float dt) => default;
}

var desc = new NodeTypeDesc { Name = "paddle" }
    .WithUserData(Interface<INodeTypeDesc>.Of(ref paddle));
```

```csharp
public static Result<long, StreamError> Seek(this ref Stream stream, long offset, Whence whence);
```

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

| Return | Projection |
|---|---|
| a status with one success and no `ann.out` parameter | `Result<Void, <Name>Error>` |
| a status with one success and one `ann.out` parameter | `Result<T, <Name>Error>`, `T` the parameter's projected type; the parameter leaves the signature; an owned value the call wrote though it failed, as `ann.out(when: always)` allows, is released before the error returns |
| a status with several successes | `Result<<Status>, <Name>Error>`, the success that was returned |
| `ann.owned` pointer | the owner struct; `T?` when it is also `ann.optional` |
| `ann.text` pointer | a `string` over the bytes up to the NUL, or of the length of its sequence, not validated (`string` is UTF-8 by convention); null gives `""`, or `null` as `string?` when `ann.optional` |
| `ann.bool`, `ann.enum(type)`, `ann.flags(type)` | `bool`, that enum, that enum |
| `ann.typed` | `ref T`, the function generic over `T : unmanaged`; with `ann.optional`, a null pointer is `Unsafe.NullRef<T>()` |
| other | the raw type, or a refusal when it is a pointer |

### Parameters

| Parameter | Projection |
|---|---|
| the receiver | `this` of the owner struct's method; with `ann.consumes`, the method also sets `Handle` to null |
| `ann.out` | `out T`, assigned `default` when the call fails; an owned one is the owner struct |
| `ann.inout` | `ref T` |
| `ann.sequence(count)` | one `Span<T>`, or `ReadOnlySpan<T>` for a `const` pointee, and `count` leaves the signature; the length passes through a checked conversion |
| `ann.sequence(count, written)` or a `count` that is `ann.inout` | the span, and the method returns the part produced, in its `Result` when it has a status |
| `ann.text` with a sequence | `string`, its bytes and length passed |
| `ann.text(depth: 1)` with a sequence | `Span<CString>`, or `ReadOnlySpan<CString>` for a `const` pointee, since a `CString` has the layout of a `char` pointer |
| `ann.text` alone | `CString`; a constant `string` converts to it, a run-time one through `ToCString` ([../std.md](../std.md#stdc)) |
| `ann.optional` owner or text | `T?`, null passed when absent |
| `ann.bool`, `ann.enum(type)`, `ann.flags(type)` | `bool`, that enum, that enum |
| `ann.default(value)` | the same type with the default argument `value`; followed by a projected parameter without one, `CD6022` on the annotation |
| a function pointer with `ann.context(scope: call)` on another parameter | a delegate parameter; the projection passes a static trampoline as the callback and the delegate's address, on the caller's frame, as the context; the context parameter leaves the signature |
| a struct whose type has `ann.tag(value)`, by `const` pointer | `in T`; the projection passes a copy whose `tag` field, the one named by the struct's own `ann.chain`, holds `value`; without `ann.chain` the declaration is refused as `ann.tag` |
| a struct that is not an owner, a table, a text or a sequence, by `const` pointer, with no `ann.optional` and no `ann.kept` | `in T`, its address passed, never null |
| `ann.typed` | `ref T`, or `in T` for a `const` pointer, the function generic over `T : unmanaged`, the address passed |
| `ann.default(value)` on a parameter that has no projection | none: the parameter leaves the signature and the call passes `value` |

The delegate of a callback is `public delegate R <Name>(...)`, named after the callback's typedef,
or `<Function><Parameter>` when it has none, with its parameters projected by the same table and
named `arg<position>`, since a function pointer type has no parameter names. With
`ann.stop(when)` it returns `bool`, `true` to continue, and the trampoline returns what `when` asks
for to stop. A parameter of a callback that is a pointer to a struct that is not an owner, a table, a text or a
sequence, with no `ann.optional`, is `ref T`, or `in T` for a `const` pointee, valid during the
call. A parameter of a callback with `ann.text` and no sequence is a `string` over the bytes up to
the NUL, valid during the call, or `string?` when `ann.optional`. A function pointer with no
`ann.context`, or a callback with a parameter or return that would
project to a raw pointer, is refused as `raw pointer`.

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

A slot a function would refuse, as one that returns a raw pointer, is left out of the interface
and listed as refused, and the table is then projected for calling the slots C fills, with no
`Of`. So is a table with a slot a CΔ struct cannot answer: one with a callback, a sequence the
caller fills, a text sequence or a text return. The surface lists them as `no implementation`.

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
value and the pointers C holds.

Wherever the C declarations hold a value of the table, in parameters, a return, an `ann.out`
parameter or fields, the projection holds `Interface<I<Name>>` in its place, so a table crosses
between C and CΔ unchanged, and an owner whose value is the table holds the interface value.
Calling a method on an interface value calls the slot with what its form passes. A field of a
struct that holds a pointer to a table is read with an extension method named after the field,
returning the interface value, and written with `With<Field>(value)`, which returns the modified
copy of the struct.

`Interface<I<Name>>.Of(ref x)` fills the copy of the table the struct carries, or points the object
at the static table the projection built once, writing the table's `size` field with the table's
size, then gives the value the form holds. The slots the type implements are known when `Of` is
instantiated, also for a type parameter, and the static table holds the slots of an `ann.optional`
method only for the types that implement it. Each function finds the struct at the address its slot receives, so the struct may
move between two calls of `Of`, and a `default` struct implements the interface as any other does.
A struct with explicit layout cannot implement an interface of the forms `self`, `object` or
`context field`, whose value is a pointer to a table the struct carries or points to,
(`CD6020`), and no interface extends one of them (`CD6021`), so an interface value of these forms never converts to another interface; a struct with automatic layout keeps the table at its start. The helper types take the
accessibility of the class that carries `[Import]`. When C keeps the value, the struct must outlive that use and stay where it is, as for
any pointer C keeps.

A slot with `ann.optional` is a method with a default body, which returns `default` and assigns
`default` to its `out` parameters. Calling it runs that body when the slot is null or, for a table
with `size`, when the slot ends past the size the table holds. An optional slot an implementing
struct does not implement is null.

### Enumerations

A function with `ann.enumerate(count, items, incomplete)` gives two members: `<Name>Count(...)`,
which calls it with `items` null and returns the count, and `<Name>(..., Span<T> items)`, which
calls it with room and returns the part filled, in its `Result` when it has a status; `incomplete`
counts as a success there only, so the status lists the other successes. Nothing is allocated: the
caller owns the span.

### Names

Methods and functions take the C name without the prefixes in the `functions` style; members of a
receiver keep it as it is, so `sqlite3_close` on `Database` is `Close`, and the name is not
shortened by the owner's. Two members that would have
one name and one signature are a refusal of the second, in key order.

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
