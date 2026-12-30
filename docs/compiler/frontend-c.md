# C frontend

The C frontend reads C with libclang and produces Delta IR declarations with exact C types,
layouts, constants and doc tags. It is the same component kabic's reader becomes
([../kabic-migration.md](../kabic-migration.md)).

## libclang

- Access through ClangSharp's managed API over libclang, with the libclang runtime packages pinned
  to one version for every host platform. The native `Frontend.C` of M10 imports `clang-c/Index.h`
  as any CΔ program imports a header and links that same libclang as a shared library, which the
  archive of `cdc` carries beside it (D344).
- libclang parses; it never compiles. Code generation of C always goes through the C toolchain.
- Clang is asked for everything it knows: types, record sizes, alignments, field offsets,
  bit-field widths, enum underlying types, calling conventions, evaluated constants and comments.
  The frontend reimplements none of it.

## The translation unit

For an import set, the frontend writes a synthetic source:

```c
#define _GNU_SOURCE
#include "stdio.h"
#include "stdlib.h"
```

and parses it with:

| Argument | From |
|---|---|
| `-target <triple>` | the build target |
| `-std=c11` | fixed |
| `-mms-bitfields` | targets whose bit-fields follow Microsoft rules in the target table of [core-passes.md](core-passes.md) |
| `-nobuiltininc` | fixed, so libclang does not look for builtin headers of its own (D355) |
| `-isystem ...` | first the builtin headers of the libclang `cdc` loads, which `cdc` carries, then the toolchain's C library and SDK headers for the target (D355) |
| `-I ...` | `CIncludeDir` items and the import's `IncludeDirs` |
| `-D ...` | `CDefine` items and the import's `Defines` |
| `-idirafter ...` | the toolchain's own builtin headers, after every other directory, so a header only its compiler ships is found (D355) |
| `-fparse-all-comments` | so documentation comments are available |
| detailed preprocessing record | so macros are available |

The record layouts read are those of the target's C compiler, which compiles the generated C.
`-mms-bitfields` makes libclang lay out bit-fields by Microsoft rules on those targets, as the
toolchain's C compiler does. C compilers of different versions still disagree on a packed record
with bit-fields under those rules, so where libclang and the toolchain's compiler differ, the
layout assertions of the generated C ([backend-c.md](backend-c.md#layout-assertions)) stop the
build instead of the program reading a field at the wrong offset.

Clang errors become `CD6001` at the header location; clang warnings are ignored.

All import sets of one program must agree: they are included into one generated C translation
unit, so two imports that define the same macro differently are `CD6009`.

## Declarations

Every declaration in the translation unit is read, including those of headers included
transitively, because that is what including a header makes visible in C. `Only` filters by name
prefix. Declarations are identified by their clang USR, so a struct reached by two imports is one
IR declaration, and two `[Import]` classes share it.

| Cursor | IR |
|---|---|
| function declaration | `Function` with no body, origin `CHeader`, calling convention from clang |
| variable with external linkage | `Global` with linkage `extern` |
| struct, union | `Struct` with layout `c` or `explicit`, sizes and offsets from clang |
| incomplete record | `Opaque` |
| enum | `Enum`, not exhaustive, underlying type from clang |
| typedef | resolved as described in [../language/c-interop.md](../language/c-interop.md#what-a-header-becomes); the typedef name is kept for the backend spelling as `c.typedef("name")` on the parameter or field of that type, as `c.typedef(return="name")` on a function that returns it, and as `c.cb<N>.typedef("name")` on a field of function pointer type whose parameter at position `N` has that type; the declarator name of that parameter, when it has one, is `ann.cb<N>.name("name")` on the field, and the same two keys are on a parameter of function pointer type, a callback of a callback nesting them as `ann.cb<S>.cb<N>.name` and `c.cb<S>.cb<N>.typedef`; `c.annotated` on such a parameter, or `c.cb<N>.annotated` on a field, marks a callback that carries an annotation of its own beyond those of its typedef, and when the field's type is itself a typedef the names come from that typedef's declarator |
| object-like macro | evaluated, below |
| anything not representable | a declaration with `cdelta.Unsupported(reason)` |

## Macros

For each object-like macro, the frontend appends a declaration to a second parse of the same
translation unit:

```c
static const __typeof__(NAME) __cdelta_macro_NAME = (NAME);
```

and evaluates it with clang's constant evaluation. If it parses and evaluates to an integer,
float, character or string, the macro becomes a constant with that type. Otherwise it is skipped.
Function-like macros are never imported automatically; `[CMacro]` declares them by hand. Macros
that expand to declarations need nothing: libclang reads the preprocessed header, so their
expansions are ordinary declarations.

## Doc tags and annotations

The doc comment of a declaration is the comment libclang attaches to it by its default rules
(`/** */`, `///` and their kin); a declaration declared more than once, as a struct ahead of its
definition, has the one comment libclang gives every declaration of it, read once, so its tags are
written on one of them. Its text, without the comment markers, becomes the attribute
`cdelta.Doc("text")` of the IR declaration, and the import stubs write it as the C# doc comment.

Tags in doc comments state facts C cannot express (a pointer written back, a pointer and a count
forming one sequence, a borrowed or optional value) and become annotations of the IR, in the forms
of [ir.md](ir.md#annotations): `@param[out]` and `@param[in,out]` stay in the text, which they also
document, and `@ann` lines leave it. The comment of a
function pointer field, or of a function pointer typedef, names the parameters of the function it
points to as a function's comment does, `@ann` and `@param[out]` alike, by name or by zero-based
position, and gives what a manifest line keyed `<struct>.<field>.<parameter>` gives; an `@ann` line
without a parameter there is of the field itself. An `@ann` line that does not parse, names a
parameter the function lacks or an annotation the vocabulary lacks is `CD6017`. A `@param[out]` or
`@param[in,out]` that names no parameter is ordinary documentation of a header the program may not
own, and gives nothing. The annotations of the package's `CAnnotations` manifests are then added,
in the order of [ir.md](ir.md#annotations). The CΔ import ignores annotations; projections use them.

## Import stubs

`CDelta.Projection.CSharp` turns the IR declarations of an import into the C# source Roslyn compiles:

```csharp
static unsafe partial class Sqlite
{
    [CName("sqlite3")] [Opaque] public struct sqlite3 { }

    public const int SQLITE_OK = 0;

    public static extern int sqlite3_open(byte* filename, sqlite3** ppDb);

    public static extern int sqlite3_close(sqlite3* db);
}
```

- C names are kept; a name that is a C# keyword is written with `@`.
- The file is generated into `obj/cdelta/imports/` with a header comment marking it generated, and
  doc comments copied from the C declarations so the IDE shows them.
- A declaration shared by two import classes is generated in each, and both map to one IR
  declaration through `[CName]` and the import identity.

## Function bodies

Translating C function bodies into IR is a later milestone. It enables comptime evaluation of
`static inline` C functions and backends other than C. The design constraint holds already: C
semantics are expressible in the IR without new constructs (signed overflow is `assume`, unsigned
arithmetic is `wrap`, integer promotions are explicit casts, evaluation order is the one clang's
AST sequences).

## Caching

The import cache key is the hash of every file clang opened, the defines, the include directories,
the target, the libclang version and the version of `cdc`. A hit skips parsing and reuses the IR and the stubs.

Which files clang opens is known only after a parse, so an entry of
`obj/cdelta/imports-cache/<key>/` is found by a key of what is known before it: the headers of the
import, the defines, the include directories, the target, the libclang version and the version of `cdc`. It holds a
manifest listing every file clang opened with its hash, the IR declarations and the stubs, and a
lookup is a hit when every file of the manifest still has its hash. An entry is written in a
temporary directory and renamed into place, so builds running at once never see half of one.
