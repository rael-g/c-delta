# C interoperability

CΔ reads C headers directly, compiles C sources with the program, calls C at zero cost, and exports
CΔ code with the C ABI and a generated header.

## Importing a header

```csharp
[Import("sqlite3.h")]
static unsafe partial class Sqlite { }

[Import("stdio.h", "stdlib.h", Defines = ["_GNU_SOURCE"])]
static unsafe partial class C { }
```

`[Import]` takes one or more headers and these named arguments:

| Argument | Meaning |
|---|---|
| `Defines` | macros defined before the headers, `NAME` or `NAME=value` |
| `IncludeDirs` | extra include directories, relative to the project |
| `Only` | C name prefixes to keep; everything else in the headers is skipped |
| `Project` | the namespace of the idiomatic [projection](#projection) of the import |

Include directories, defines and the target that apply to every import come from the project
([modules-build.md](modules-build.md)).

How it works ([../compiler/frontend-c.md](../compiler/frontend-c.md)):

1. Before Roslyn runs, the C frontend parses the headers with libclang for the build target, as a
   translation unit containing the `#include` lines and defines above.
2. It generates a C# source file with the declarations as members of the partial class, with C
   names unchanged. Roslyn compiles it with the program, and the IDE sees it through the SDK.
3. It records each declaration in Delta IR with its exact C type and layout.
4. The C backend writes the same `#include` lines into the generated C, so calls go through the
   real header, including `static inline` functions and macros that expand to function calls.

Two `[Import]` classes that include the same header share one set of C declarations; each class
exposes them under its own name. A class carries one `[Import]`, which lists every header it reads,
since they form one translation unit; a second `[Import]` on the class, in the same file or another
file of a `partial` class, is `CD6019`.

## What a header becomes

| C | CΔ |
|---|---|
| function | `public static extern` method, `[CName]` when renamed |
| variadic function | `public static extern` method ending in `__arglist`; call as `C.printf("%d\n", __arglist(x))` |
| `static inline` function | the same as a function; the C compiler compiles the body from the header |
| global variable | `public static` field with `[CName]`; the C backend references the C symbol and never defines it |
| `static const` array with a constant initializer | `public static ReadOnlySpan<T>` property with `[CName]`, over the array the header defines in each translation unit, of the array's length |
| `static const` object with a constant initializer | `public static readonly` field with `[CName]`; the C backend reads the object the header defines in each translation unit, so writing it is a compile error and taking its address gives that unit's copy |
| struct | `public struct`, sequential layout; `[StructLayout(Pack = n)]` when the header packs it |
| union | `public struct` with `LayoutKind.Explicit` and every field at `[FieldOffset(0)]` |
| incomplete struct | `[Opaque] public struct` |
| bit-field | field with `[Bits(n)]` |
| anonymous struct or union member | nested struct named `<parent>_<n>` where `n` counts anonymous members from `0` |
| array field `T x[N]` | a field `T[] x = new T[N]` (D316) |
| flexible array member | omitted; the struct gets `[CFlexible("name", typeof(T))]` and the std helper `CInterop.Flexible<TStruct, TElement>` reaches the elements |
| enum | `public enum` with the underlying type clang reports, non-exhaustive; constants with their values |
| `typedef` of a struct, union or enum | the record takes the typedef name; the tag name, if different, is recorded in `[CName]` |
| other `typedef` | replaced by its underlying type everywhere; one that no declaration uses imports nothing |
| object-like macro evaluating to an integer, float, character or string constant | `public const` with the C type of the expression |
| object-like macro evaluating to a constant address: an integer constant cast to a pointer, possibly offset | `[CMacro] public static readonly` field of the pointer type; reading it emits the macro, writing it is a compile error as for any `readonly` field, and taking its address or a `ref` to it is `CD6012`, since a macro has no address |
| other object-like macro | skipped |
| function-like macro | skipped; declare it with `[CMacro]` |
| anything that cannot be represented | declared with `[Unsupported("reason")]`; using it is `CD6003` |

`CD6003` covers, among others: `long double`, `_Complex`, `_Atomic`, vector types, K&R
declarations, functions taking or returning a struct by value with a flexible array member.

### Type mapping

| C | CΔ |
|---|---|
| `char` | `byte` |
| `signed char`, `unsigned char` | `sbyte`, `byte` |
| `short`, `int`, `long long` and unsigned forms | `short`, `int`, `long` and unsigned forms |
| `long`, `unsigned long` | `CLong`, `CULong` |
| `int8_t` ... `uint64_t` | `sbyte` ... `ulong` |
| `size_t`, `uintptr_t` | `nuint` |
| `ptrdiff_t`, `intptr_t`, `ssize_t` | `nint` |
| `_Bool`, `bool` | `bool` |
| `float`, `double` | `float`, `double` |
| `wchar_t`, `char16_t`, `char32_t` | the integer of the target's size and signedness |
| `T*`, `const T*` | `T*`; constness is kept in Delta IR and in the generated C |
| `void*` | `void*` |
| `T[N]` parameter | `T*` |
| function pointer | `delegate*<...>` for the target's default convention; `delegate* unmanaged[Stdcall]<...>` and the other named conventions only when the header states a different one |

`CLong` and `CULong` keep the surface of .NET: `new CLong(int)`, `new CLong(nint)` and `Value` of
type `nint`; `new CULong(uint)`, `new CULong(nuint)` and `Value` of type `nuint`. The constructor
from `nint` or `nuint` is checked where `long` is narrower than a pointer, as in .NET, so a value
that does not fit panics.

Imports are per target: a header read for `x86_64-windows` and for `x86_64-linux` may produce
different declarations. Code written against `CLong`, `nuint` and the declared names stays
portable.

### Macros

A macro that expands to declarations (X-macros, tables of functions or structs instantiated by a
macro) needs nothing: the header is read after preprocessing, so what the expansion declares is
imported like any other declaration. To use such a library, instantiate its macros in a header of
the project and import that header.

A function-like macro used as a call is declared by hand with its intended signature (D030):

```csharp
static unsafe partial class C
{
    [CMacro] public static extern int isdigit(int c);
}
```

The C backend writes a call of the macro with the arguments; the C compiler expands it and checks
the expansion. `[CMacro]` applies only to `static extern` methods (`CD6008`). Every form of macro
has a declaration (D030):

| Macro | Declaration | Written in C as |
|---|---|---|
| an expression | `[CMacro] static extern int isdigit(int c);` | `isdigit(c)` |
| a statement, such as `do { ... } while (0)` | a `void` method | `NAME(args);` as a statement |
| one that assigns an argument | that parameter is `ref` | the lvalue itself, `(*p)`, not its address |
| generic in its arguments (`MAX`, `_Generic`, containers) | a generic method, instantiated like any other | the same call in each instance, with that instance's C types |
| one that takes a type, or is not shaped like a call | `[CMacro("template")]` | the template, with `{0}`, `{1}` ... replaced by the arguments and `{T}` by the C spelling of type argument `T` |

```csharp
static unsafe partial class Ds
{
    [CMacro] public static extern void arrput<T>(ref T* a, T v);
    [CMacro] public static extern nint arrlen<T>(T* a);
}

static unsafe partial class C
{
    [CMacro("va_arg({0}, {T})")] public static extern T va_arg<T>(ref va_list ap);
    [CMacro("offsetof({T}, {0})")] public static extern nuint offsetof<T>([Comptime] string field);
}
```

A template that names an argument or a type argument the method does not have is `CD6011`. An
argument of a `[Comptime]` `string` parameter is written as its text, unquoted, which is how a
macro receives a field or a member name.

## Projection

```csharp
[Import("sqlite3.h", Only = ["sqlite3_"], Project = "Sqlite")]
static unsafe partial class C { }
```

The raw import is the default and stays as it is. With `Project`, the build also projects the import
into idiomatic CΔ in the namespace it names, from the import's annotations
([../compiler/ir.md](../compiler/ir.md#annotations)) and the package's `CAnnotations` manifests: a
pointer and its count become a span, a status a `Result`, an owner a struct with `Dispose`, text a
`string`, a callback and its context a delegate, a table of function pointers an interface. The
projected source is generated beside the import stubs in `obj/cdelta/imports/`, cached with them,
and seen by the IDE. Its policy, the choices no annotation states, comes from a `CProjection` item
of the project named `<Namespace>.projection`, which applies to the import projected into that
namespace: a text file of one option per line, `#` starting a comment, whose keys name declarations
as manifests do. A `CProjection` file no import projects into, or two imports projecting into one
namespace, is `CD6018`. The projected types take the accessibility of the class that carries
`[Import]`. What each annotation projects to is
[../compiler/projection.md](../compiler/projection.md).

```text
prefix sqlite3_ SQLITE_
case parameters camel
name sqlite3_open_v2 OpenWith
name sqlite3 Database
free sqlite3_errmsg
skip sqlite3_mprintf
```

| Option | Meaning | Without it |
|---|---|---|
| `prefix p...` | prefixes removed from C names, the longest that matches first | the prefixes of the import's `Only` |
| `case kind style` | `kind` is `types`, `functions`, `members`, `fields` or `parameters`; `style` is `pascal`, `camel` or `keep` | `pascal`, and `camel` for parameters |
| `name key Name` | the projected name of one declaration, parameter or field | the name the rules give |
| `free key` | the function stays a member of `Api`, the projection's static class | a function with a parameter that points to an owner or a handle becomes a method of the first such one ([receivers](../compiler/projection.md#analyses)) |
| `skip key` | the declaration is not projected; its raw import stays | every declaration is projected |
| `type key Type` | the struct or union `key` projects as the CΔ type `Type` wherever a declaration uses it, which must be interchangeable with it byte for byte: the same size and alignment, and the same fields in order with the same types and offsets; otherwise it is `CD6018` at the line | the imported struct itself |
| `library name` | the native library the C# raw layer imports the functions from, as `LibraryImport` names it | none: `cdc project --lang csharp` of the import is `CD6018` |

Words are split at `_` and at case changes, and joined in the style. A name the rules would start
with a digit keeps the last word of the removed prefix (`LIB_MOUSE_BUTTON_1` becomes `Button1`), and
a name that is a C# keyword is written with `@`. An option that does not parse, or a key that names
nothing, is `CD6018`.

`prefix`, `name`, `skip` and `free` state no policy of one language, so the C# and Zig projections
read them from `<Namespace>.projection` too. What one of them alone chooses goes in a `CProjection`
item named `<Namespace>.<lang>.projection`, `<lang>` being `csharp` or `zig`, of the same format,
which `cdc project --lang <lang>` reads after the shared file: a line of it replaces the shared
lines of the same option and key. `case` and `type` in `<Namespace>.projection` are the CΔ
projection's; the C# projection also takes its `case` from there, since its names follow the same
rules. `type` in a language's file names a type of that language, which `cdc` does not check and
which must be interchangeable as for CΔ. `library` is read only from
`<Namespace>.csharp.projection`, and the Zig file takes no `case`
([../compiler/projection.md](../compiler/projection.md#names)); either elsewhere is `CD6018`.

```text
library sqlite3
name sqlite3_open_v2 OpenWithFlags
```

A package that annotates a library commits the surface of each projection, its signatures as text,
in a `<Namespace>.surface` file beside its `<Namespace>.projection`, or in the project's directory
without one, which `cdc project --surface` writes; `cdc project --check` fails when the surface the
build projects differs, printing the lines of each in order, `-` for the committed one and `+` for
the build's, as a diff of the two sequences, so a corrected fact is reviewed as a diff of that file.
The C# and Zig projections of the same imports are written to files by `cdc project --lang`
([../compiler/projection.md](../compiler/projection.md#other-languages)).

## Declaring a C function by hand

`[DllImport]` declares one C function without a header:

```csharp
static unsafe class LibC
{
    [DllImport("c")] public static extern nint write(int fd, byte* buf, nuint count);
}
```

- The library name is a `NativeLibrary` item without metadata (`-lc`); a `NativeLibrary` item of
  the same name gives its metadata, and static or dynamic linking is its
  [`Linkage`](modules-build.md#linkage). Nothing is loaded by name at run time.
- `EntryPoint` gives the C name; `CallingConvention` gives the convention. `CharSet`,
  `SetLastError`, `PreserveSig = false`, `BestFitMapping`, `ThrowOnUnmappableChar` and marshaling
  attributes are rejected (`CD6007`): there is no marshaling, the signature is the ABI.
- The C backend declares the prototype itself, since there is no header, unless an imported
  header already declares that name; then the header's declaration is used.
- Two `[DllImport]` declarations of the same C function must have the same signature (`CD6010`).

## Compiling C sources

C sources listed in the project ([modules-build.md](modules-build.md)) are compiled by the same C
toolchain, with the same target and mode, and linked into the output. A program can mix CΔ and C
freely; C calls CΔ through `[Export]`, and the package's C sources include its export header as
`#include "<PackageName>.h"`, written before they compile.

A package may be C alone. An executable without `Main` starts at the `main` of its C sources, and
a library installs its `CHeader` items in `include/` beside the export header. A C project thus
moves to a project file unchanged, and gains CΔ a file at a time: CΔ calls its C through
`[Import]` of its own headers, and its C calls the CΔ through the export header.

An imported header may have the name of the export header, `<PackageName>.h`, and the generated
C includes the imported one by a path that finds it first. The export header cannot include a
header of its own name, so an export whose signature needs a declaration of such a header is
`CD6025`, and so is `--emit-c` with an imported system header of that name, which the include
directory of the export header would hide; the remedy is to rename the header or the package.

## Exporting

```csharp
[Export]
public struct Point { public int X; public int Y; }

static class Geometry
{
    [Export("geo_distance2")]
    public static int Distance2(Point a, Point b) => (a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y);
}
```

- `[Export]` gives a symbol the C ABI and its name, unmangled: the declared name, or the one given.
- Exportable: `public static` non-generic methods, structs with sequential or explicit layout,
  enums, `public static` fields.
- Exported signatures use only C types: primitives except `char`, `Int128`, `UInt128` and `Half`,
  pointers, function pointers, `CLong`, `CULong`, exported structs and enums, the raw types of an
  [import](#importing-a-header) by value or by pointer, and `void` (`CD6004`). The generated
  header includes the imported header for those types instead of declaring them again.
- An export whose C name is a function an import of the package declares implements that
  declaration: its signature is the declared one, compared as the IR types of the two, or the
  one the projection gives callers of the declaration, with spans, `Result`, optionals, owners and
  interface values; then the compiler generates the C function with the declared signature, which
  converts as the trampoline of an implemented slot does and calls the export
  ([../compiler/projection.md](../compiler/projection.md#exports), D375). Any other signature is
  `CD6023`, with both signatures in the note, and so is a projected one for a declaration a slot
  could not answer.
- Generic and variadic methods cannot be exported (`CD6006`). Two exports with one name are
  `CD6005`, unless one is `[Weak]`.
- `[Section("name")]` places a static method or field in a linker section, and keeps it when
  nothing refers to it, as a table read by the linker or the hardware is. On Mach-O the name is
  `segment,section`, and a `[ThreadStatic]` field has no section of its own (`CD6016`).
- `[Weak]` makes an export a default that a strong export of the same name replaces; it needs
  `[Export]` (`CD6015`). Against CΔ code the replacement happens in the compiler: the strong
  definition takes the place of the weak one, calls included, so their signatures must agree
  (`CD6005`). Against C sources or a library it happens at link time. Two weak exports of one
  name are `CD6005`.

### Generated header

Every build that has exports writes `<PackageName>.h` next to the output, in `include/` for a
library ([../compiler/driver-toolchain-sdk.md](../compiler/driver-toolchain-sdk.md#outputs-and-intermediate-files)):

- the include guard, the package name with every character outside `[A-Za-z0-9]` written `_xHH`
  ([modules-build.md](modules-build.md#package-names)) followed by `_H`, so `my-lib` gives
  `my_x2Dlib_H`, then `<stdint.h>`, `<stddef.h>` and `<stdbool.h>`, and an `extern "C"` block for
  C++;
- the export name of every declaration of package `0` of the module, the package being built
  ([../compiler/ir.md](../compiler/ir.md#module)), the declared name when `[Export]` gives none; the
  exports of dependencies keep their linkage and are not declared, except their types;
- function pointer types spelled in full (`int32_t (*callback)(int32_t)`), with no typedef;
- exported enums, then structs in dependency order, then fields, then function prototypes;
- the doc comments of exported declarations, as C comments;
- `_Static_assert` on the size of every exported struct.

An exported enum or struct of a dependency that the signature of a root export reaches, directly or
through the fields of another such type, is declared too, each in a guard of its own: the
dependency's package name and the type's export name, written as the main guard is, joined by `_`,
then `_V` and the dependency's major version and `_H` (`geom_Vec2_V1_H`). Two headers that carry one
type of one major version then declare it once, as the soname rule treats one major version as one
ABI, and two different major versions are a C redefinition error instead of a silent mismatch.

### Output kinds

| Output | What |
|---|---|
| executable | starts at `Main`, or without one at the `main` of its C sources (`CD0007` when it has neither) |
| static library | `.a` or `.lib` with the exports and the header, plus `<PackageName>Config.cmake` and `<PackageName>.pc` so CMake's `find_package` and `pkg-config` find it, laid out as an installed prefix |
| shared library | `.so`, `.dll` or `.dylib`, versioned by `Version` with the major version in its soname; only exports are visible, everything else has hidden visibility, the symbols of the static libraries it links included; with the same CMake and `pkg-config` files |
| object | one `.o` or `.obj` |
| C source | the generated `.c` files, the header and a `CMakeLists.txt` defining the library target, to vendor into a C project or reach with CMake's `FetchContent`; building it needs a C compiler and nothing of CΔ; see [../compiler/backend-c.md](../compiler/backend-c.md) |

### Bindings for other languages

The exported surface is a Delta IR module of declarations. Projections turn it into idiomatic
bindings for other languages, starting with C# and Zig.
