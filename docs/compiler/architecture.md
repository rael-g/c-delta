# Compiler architecture

## Shape

```
                 C# sources                      C headers
                     |                               |
          +----------v-----------+        +----------v-----------+
          | Frontend.CSharp      |        | Frontend.C           |
          | Roslyn, subset rules,|        | libclang, layouts,   |
          | lowering to IR       |        | constants            |
          +----------+-----------+        +----+------------+----+
                     |                         |            |
                     |   Delta IR (generic)    |   IR decls |
                     +------------+------------+            |
                                  |                +--------v---------+
                         +--------v--------+       | Projection.CSharp|
                         | Core            |       | import stubs ->  |
                         | instantiation,  |       | Frontend.CSharp  |
                         | comptime, safety|       +------------------+
                         | layout, verify  |
                         +--------+--------+
                                  |  Delta IR (final)
                     +------------+-------------+
                     |                          |
             +-------v--------+        +--------v---------+
             | Backend.C      |        | projections      |
             | C11 + header   |        | (later)          |
             +-------+--------+        +------------------+
                     |
             +-------v--------+
             | Toolchain      |
             | zig cc, clang, |
             | gcc, msvc      |
             +----------------+
```

The **driver** owns the order of these steps; no component calls another component except through
the data it receives.

## Languages and their runtimes

Delta IR knows no garbage collector, no exception model and no runtime of any language (D169).
It reaches everything C reaches ([../language/c-parity.md](../language/c-parity.md)), so any
runtime that can be written in C can be expressed in it. A language with a runtime is compiled
by giving its frontend the runtime's sources with the program: the frontend lowers the language's
semantics (classes to structs and tables, exceptions to returns, roots of a precise collector to
an explicit shadow stack) and compiles the runtime like any other code of that language, or
leaves parts of it in C or C++ for the toolchain (`CSource`, `CppSource`). CΔ itself needs no
runtime; another frontend brings its own.

## Separation rules

These are invariants, checked by project references (a forbidden reference does not compile):

1. `CDelta.Ir` depends on nothing but `CDelta.Diagnostics`.
2. A frontend depends on `CDelta.Ir`, `CDelta.Diagnostics` and its own parser. It never references
   the core, a backend, a projection or another frontend.
3. `CDelta.Core` depends on `CDelta.Ir` and `CDelta.Diagnostics`. It knows no source language and
   no target language.
4. A backend depends on `CDelta.Ir` and `CDelta.Diagnostics`. It never references a frontend or
   the core: everything it needs (layouts, instantiations, constants) is in the IR it receives.
   A projection depends on the same and on `CDelta.Projection`, and reads only the declaration
   layer of the IR.
5. `CDelta.Toolchain` knows how to run C compilers and linkers; it knows nothing about the IR.
6. `CDelta.Driver` is the only project that references all of them.
7. Nothing in a frontend, backend or projection names a concept of another language. A word that belongs to
   C# (a Roslyn symbol) does not enter the IR; it is translated at the frontend boundary.

## Projects

| Project | Target framework | Role |
|---|---|---|
| `src/CDelta.Diagnostics` | `netstandard2.0` | diagnostic codes, severities, source spans, the registry |
| `src/CDelta.Diagnostics.Generator` | `netstandard2.0` | source generator of the codes and the registry from [diagnostics.md](diagnostics.md#registry) for the C# `Diagnostics` the host frontends use; the native `Diagnostics` generates its own with a compilation hook reading `diagnostics.md` as its `CDeltaInput` (D344) |
| `src/CDelta.Ir` | `net10.0` | Delta IR model, builder, verifier, printer, parser |
| `src/CDelta.Core` | `net10.0` | passes over IR, comptime interpreter, target descriptions |
| `src/CDelta.Frontend.CSharp.Rules` | `netstandard2.0` | subset checker, a Roslyn analyzer run by the frontend |
| `src/CDelta.Frontend.CSharp` | `net10.0` | Roslyn compilation, corelib symbols, lowering to IR |
| `src/CDelta.Frontend.C` | `net10.0` | libclang reading of headers into IR declarations |
| `src/CDelta.Backend.C` | `net10.0` | IR to C11 and the export header |
| `src/CDelta.Projection.CSharp` | `net10.0` | IR declarations to C# source: import stubs now; the CΔ projection, then the C# projection (D170) |
| `src/CDelta.Projection` (M8) | `net10.0` | shared analyses of IR declarations for projections ([projection.md](projection.md)) |
| `src/CDelta.Projection.Zig` | `net10.0` | IR declarations to idiomatic Zig bindings |
| `src/CDelta.Toolchain` | `net10.0` | C toolchain discovery and invocation, target triples |
| `src/CDelta.Roslyn` | `net10.0`, NativeAOT | the library `cdelta-roslyn`: `Frontend.CSharp` and `Frontend.CSharp.Rules` behind the C API of [frontend-csharp.md](frontend-csharp.md) |
| `src/CDelta.Precompiled` | `net10.0`, host runtime | the Roslyn assemblies compiled ahead of time, which a `cdc` built outside `Release` loads ([engineering.md](engineering.md#packages)) |
| `src/CDelta.Editor` | `net10.0`, self-contained | the program `cdelta-editor`: Roslyn's editor services over the workspace of a package (D315) |
| `src/CDelta.Editor.Protocol` | `net10.0` | the messages between `cdc lsp` and `cdelta-editor` |
| `src/CDelta.Driver` | `net10.0` | project model, pipeline, caches |
| `src/CDelta.Cli` | `net10.0` | the `cdc` command |
| `sdk/CDelta.Sdk` | | MSBuild SDK: props, targets, packaging of `cdc`, corelib, std |
| `lib/corelib` | none: it defines `System.Object` itself | the corelib reference assembly |
| `lib/std` | CΔ | the standard library |
| `tests/*` | `net10.0` | see [testing.md](testing.md) |

The SDK runs `cdc` as a separate process through MSBuild's `Exec`, since MSBuild loads its own
Roslyn and two Roslyn versions in one process conflict, and no task assembly of its own is needed:
`cdc` reads the project itself and prints diagnostics in the format `Exec` reports as errors and
warnings.

## Host and portable projects

The projects split into two groups ([decision records](../adr/README.md), D245).

| Group | Projects | Language |
|---|---|---|
| Host | `Frontend.CSharp`, `Frontend.CSharp.Rules`, and the C# `Diagnostics` they use | C#, permanently; from M10 published with NativeAOT as the library `cdelta-roslyn` ([frontend-csharp.md](frontend-csharp.md)) |
| Portable | `Diagnostics`, `Ir`, `Core`, `Frontend.C`, `Backend.C`, `Projection`, `Projection.CSharp`, `Projection.Zig`, `Toolchain`, `Driver`, `Cli` | C# until M7, then CΔ ([../roadmap.md](../roadmap.md#m10-self-hosting)) |

The C# `Diagnostics` and its generator stay with the host frontends; the native `Diagnostics` is the
portable one.

Code in a portable project follows these rules, which a test of the solution checks where it can:

- Data is structs and integer indices into arenas or lists, not graphs of objects.
- Errors are returned as values. Exceptions are only internal errors (`CD9001`).
- No LINQ, reflection, `async`, `dynamic`, events, finalizers or inheritance between its own
  classes.
- A portable project references no host project and no package other than those listed in
  [Pinned dependencies](#pinned-dependencies) for it.

After the port, the portable group is `cdc`, a native CΔ program. It calls `cdelta-roslyn` through
its C API, receives the IR of each package in the binary format and the diagnostics of its sources,
and runs the rest of the pipeline itself. Nothing of the compiler runs on .NET, and the `cdc` that
is distributed runs without .NET installed.

## Repository layout

```
c-delta/
  CDelta.slnx
  Directory.Build.props        shared settings: net10.0, nullable, warnings as errors, artifacts
  Directory.Packages.props     central package versions
  global.json                  pinned .NET SDK
  src/                         compiler projects
  src/native/                  CΔ versions of the portable projects during M10
  sdk/CDelta.Sdk/              MSBuild SDK
  lib/corelib/                 corelib declarations
  lib/std/                     standard library
  tests/                       unit, conformance and end-to-end tests
  samples/                     example programs, built by CI
  docs/                        these documents
```

## Pinned dependencies

| Dependency | Version policy |
|---|---|
| .NET SDK | `global.json`, one major version |
| `Microsoft.CodeAnalysis.CSharp` | pinned exactly. Moving to a Roslyn with a new C# version is a decision that reviews every new construct against [../language/subset.md](../language/subset.md) and adds an edition; older editions keep their `LangVersion` ([../language/modules-build.md](../language/modules-build.md#editions)). |
| ClangSharp and libclang runtime packages | pinned exactly, one libclang major for every platform |
| C toolchain | a minimum version per toolchain, checked at startup ([driver-toolchain-sdk.md](driver-toolchain-sdk.md)) |
| xunit | tests only |

Versions live in `Directory.Packages.props`.

## The pipeline

The driver runs these stages for one build. Each stage consumes the output of the previous ones,
and a stage that reports an error stops the build after the stage completes, so that every error
of that stage is reported together.

| # | Stage | Component | Input | Output |
|---|---|---|---|---|
| 1 | Load | Driver | project file or command line | `BuildPlan`: packages in dependency order, sources, options, target |
| 2 | Toolchain | Toolchain | target | C compiler, sysroot and include paths for the target |
| 3 | Scan imports | Frontend.CSharp | sources (syntax only) | the `[Import]` declarations |
| 4 | Read C | Frontend.C | imports, include paths, target | IR declaration module per import set |
| 5 | Stubs | Projection.CSharp | IR declarations | generated C# files, added to the package's sources |
| 6 | Bind | Frontend.CSharp | sources, corelib, dependency compilations | one Roslyn `CSharpCompilation` per package; Roslyn diagnostics |
| 7 | Check subset | Frontend.CSharp.Rules | compilations | CΔ diagnostics `CD1xxx`, `CD2xxx`, `CD3xxx`, `CD5xxx` |
| 8 | Lower | Frontend.CSharp | reachable symbols, on demand | generic IR functions and types |
| 9 | Core | Core | generic IR, roots, target | final IR |
| 10 | Generate | Backend.C | final IR | `.c` and `.h` |
| 11 | Compile and link | Toolchain | `.c`, C sources, libraries | the output |

A package with [compilation hooks](../language/comptime.md#compilation-hooks) that generate sources
binds twice: stage 6 binds it without the hooks' sources, the frontend lowers the hook view, the
core runs those hooks, and stage 6 binds again with their sources when one changed. The hooks that
only report run over the package's `Lowered` module before stage 9
([core-passes.md](core-passes.md#2b-compilation-hooks)).

Stages 8 and 9 interleave: the core asks the frontend for the body of a function when an
instantiation first reaches it, through an interface defined in `CDelta.Ir`
(`IBodyProvider`), so that only reachable code is lowered. The C frontend implements the same
interface for C functions that have bodies to translate (a later milestone).

## Determinism

The same inputs produce byte-identical C output. Every collection that reaches an output is
ordered by a stable key (fully qualified name, then instantiation key), never by hash order or
completion order of parallel work. Generated names never contain addresses or counters that
depend on traversal order.

## Parallelism

Everything is serial until the build speed arc ([engineering.md](engineering.md#parallelism)). Afterwards: Roslyn
binds and checks packages in parallel within dependency order. Lowering and core passes run
per function in parallel where a pass is function-local; the instantiation worklist is the single
serial point. The C compiler is invoked once per translation unit.

## Caching

| Cache | Key | Value |
|---|---|---|
| C import | hash of headers read (transitively), defines, include paths, target, libclang version | IR declarations and generated stubs |
| Dependency verdict | SHA-256 of the name, sources, references, preprocessor symbols and corelib of a source package, of the analyzers that checked it and of the version of `cdc` | the error lines of the package, empty when it is clean |
| Objects | SHA-256 of the C text of a translation unit, its flags, target and mode, the version of the C compiler and of `cdc`; the files it includes are checked by content | object file |
| Hook output | compiler version, target, build mode, `LinkLibC`, test and build options, the hook's qualified key, hash of the IR of the hook and of every function it reaches, of every type declaration of the module it ran over with the methods reflection lists and their positions, full paths and contents of the package's `CDeltaInput` files, contents of the files its view embeds, and contents of every source of the package when it asked for references | the sources it added and the diagnostics it reported |
| Comptime results | compiler version, target, hash of the IR of the `static readonly` initializer or comptime region and of every function and type declaration it reaches (with the layout of a struct read from a C header), the build mode, `LinkLibC`, test and build options when it reads the build, content of the files it embeds | the value, as IR constants |

The C import and hook output caches live in `obj/cdelta/` of the project, or in
`<ArtifactsPath>/obj/<project>/cdelta/` with `UseArtifactsOutput` (D320), since their keys hold the
project's headers, declarations and sources. Dependency verdicts, objects, packages, fetched sources
and comptime results live in the user's cache directory, `<cache>` of
[driver-toolchain-sdk.md](driver-toolchain-sdk.md#outputs-and-intermediate-files): they depend on
nothing of the project, so every project and every clean build share them. An object is addressed by
the text it was compiled from, never by a path, so two projects, or two cases of a test run that
share a cache directory, compile a translation unit of the same text once. Within one process the
compilation of a source package is shared by its content too, a few at a time, so the cases of a
test run bind the std once.

Every cache is bounded (D319). After a successful build, the caches of `obj/cdelta/` delete the
entries that build did not use for its configuration and target, so they hold one build's worth.
`zig` runs with `ZIG_LOCAL_CACHE_DIR` in `obj/cdelta/zig-local/`, emptied after each build since the
object cache of `cdc` already keeps what is worth keeping, and `ZIG_GLOBAL_CACHE_DIR` in
`<cache>/zig`, where the C library and runtime of each target are built once.

A build that misses a comptime result takes an exclusive lock on `<key>.lock` beside it, which the
system releases if the build dies, and reads the entry again once it holds the lock, so builds that
need the same result at once compute it once.

An entry of the comptime and hook output caches is written with the encoding of the
[binary IR format](ir.md#binary-format). The core receives the identity of the compiler from its
host.

Every entry is written to a temporary file in its directory and renamed into place, so concurrent
builds never read half an entry, and holds the SHA-256 of its contents, so a damaged entry is a
miss. Reading an entry of the user's cache sets its modification time; a build deletes the comptime
results, the verdicts under `<cache>/verdicts/`, the objects under `<cache>/objects/`, the outputs
of `cdc run` under `<cache>/files/`, the CMake toolchain files under `<cache>/toolchains/` and the
entries of `<cache>/zig` unread for 30 days, at most once a day, which also removes those of older compilers. Packages and fetched sources are never
evicted, since a project names them by hash and would need the network again. Incremental
compilation of CΔ code below the module level is a later milestone; whole-program compilation is
correct first.

## Internal errors

The compiler is C#, so it uses exceptions internally. An exception that escapes a stage is caught
by the driver and reported as `CD9001` with the stage, the function being processed and the
stack trace. In compiler Debug builds, the IR verifier runs after every pass and a failure is
`CD9002`.

## Observability

| Option | Effect |
|---|---|
| `--dump-ir <stage>` | print the IR after a stage to `obj/cdelta/ir/` |
| `--emit-c` | keep the generated C |
| `--time` | time per stage, on standard error ([driver-toolchain-sdk.md](driver-toolchain-sdk.md#command-line)) |
| `--verbose` | the toolchain command lines |
