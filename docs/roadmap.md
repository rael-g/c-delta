# Roadmap

Milestones in order: M0, M1, M2, M3, MVP, M4 and onward. Each ends with acceptance criteria that are
tests, not opinions. A milestone is done when its criteria pass in CI on every tier 1 target. A
decision that adds work names the milestone that does it here, in the same commit; work no milestone
holds is not planned.

Before work starts on a milestone, or on an arc of Extras or Later, its whole design is reviewed
again, unhurried: the documents it builds on, the decisions behind it and what the milestones
before it taught, so the work begins from a design that still holds (D289). The review ends in
commits to the documents or new decisions, and only then does implementation begin.

## M0: Foundation

The repository builds and tests nothing yet, correctly.

- Solution, `Directory.Build.props`, `Directory.Packages.props`, `global.json`, every project of
  [compiler/architecture.md](compiler/architecture.md) empty but referencing only what the
  separation rules allow.
- `CDelta.Diagnostics` with the registry of [compiler/diagnostics.md](compiler/diagnostics.md).
- Corelib skeleton: what Roslyn needs to bind the probes, with every type of
  [compiler/frontend-csharp.md](compiler/frontend-csharp.md#the-corelib) the probes touch.
- The settings, packages and `.editorconfig` of [compiler/engineering.md](compiler/engineering.md).
- The Roslyn probes of [compiler/engineering.md](compiler/engineering.md#roslyn-probes).
- `eng/ci.sh` and `eng/setup-dev.sh`.

Accepted when: `eng/ci.sh` passes; the registry test matches the document; every probe passes.

## M1: Hello, C

The smallest end to end path.

- IR model, builder, printer, verifier.
- Frontend: static methods, `int` and `bool` locals, arithmetic in all three contexts, `if`,
  `while`, `for`, calls, `return`, `[DllImport]` externs, string literals to `byte*`.
- Core: roots, instantiation without generics, safety pass for overflow and division, layout of
  primitives, entry point.
- Backend C: everything the above needs, `#line`, the prelude, the default panic.
- Toolchain: `zig cc` and `clang` providers.
- `cdc build` and `cdc run` on files.

Accepted when: `hello` prints through `puts`; an overflow program panics in Debug and wraps under
`unchecked`; conformance runner works with `.stdout`, `.exitcode` and `.panic`.

## M2: Data

- Structs, methods, constructors, layouts, `ref`, `in`, `out`, pointers, `fixed`, `stackalloc`,
  spans and slicing, inline arrays, fixed buffers, static arrays, enums, `switch` and patterns
  except type patterns, tuples, optionals, `Defer`, `using`, `goto`.
- Global initializers that are constants or collection expressions of constants. Until M6 any
  other initializer is `CD4006`.
- Operators and explicit conversions on user types, extension operators, lifted operators on
  optionals (D143).
- The subset analyzer with every `CD1xxx` and `CD2xxx` rule except the one for `Task`, which comes with Concurrency, and the Roslyn promotions.
- Layout assertions in generated C; the layout catalog test.
- IR parser and round trip.

Accepted when: the conformance directories `types`, `memory` and `subset` pass in all modes;
strict C and sanitizers pass on them.

## M3: Errors

- `Result` types, error sets, global error codes, `Try`, `Catch`, `Fail`, `TryGet`, `ErrDefer`,
  `Panic`, `Unreachable`, `[PanicHandler]`, `Main` forms, error return traces.
- Every `CD3xxx` rule.

Accepted when: `errors` conformance passes; a failing `Main` prints the error name and trace.

## MVP

The first version someone can use: command line tools over C libraries, with errors as values and
deferred cleanup. Version `0.1.0`.

- Everything of M0 to M3.
- C frontend for: functions (variadic included), `extern` globals, structs, unions, incomplete
  structs, enums, typedefs, object-like macros that evaluate to constants, and `[Unsupported]` for
  the rest. No doc tags, annotations or cache: every build parses the headers.
- Import stubs, `[Import]` with `Defines`, `IncludeDirs` and `Only`, the `CDeltaImports` target
  for the IDE, `NativeLibrary` items, linking.
- The rules of these features: `CD6001`, `CD6002`, `CD6003`, `CD6007`, `CD6009`.
- The MVP subset of the std ([std.md](std.md#the-mvp-subset)).
- `Result<T>`, `Result<T, E>`, `Span<T>`, `ReadOnlySpan<T>` and `Nullable<T>` work because the
  frontend maps them to the IR's own `result`, `slice` and `optional` types; user generics are
  still M4.
- `samples/count-lines`:

```csharp
using Std;

[Import("stdio.h")]
static unsafe partial class C { }

enum CountError { CannotOpen, ReadFailed }

static unsafe class Program
{
    static Result<long, CountError> CountLines(byte* path)
    {
        var file = C.fopen(path, "rb");
        if (file == null) return CountError.CannotOpen;
        Defer(() => C.fclose(file));

        long lines = 0;
        int ch;
        while ((ch = C.fgetc(file)) != C.EOF)
            if (ch == '\n') lines++;
        if (C.ferror(file) != 0) return CountError.ReadFailed;
        return lines;
    }

    static Result Main()
    {
        var args = Process.Args();
        if (args.Length != 2)
        {
            Debug.Print("usage: count-lines <file>\n");
            Process.Exit(2);
        }
        var lines = CountLines(args[1].Pointer).Try();
        C.printf("%lld\n", __arglist(lines));
        return default;
    }
}
```

Accepted when: `count-lines` built by `cdc build` prints the line count of a file on
`x86_64-linux-gnu`, `aarch64-linux-gnu` and `x86_64-windows-gnu`, and for a missing file prints
`error: CannotOpen` with a trace and exits `1`; its output links nothing but libc; the conformance
directory `interop` passes for the imported declarations above; the sample opens in VS Code with
completion of `C.fopen` and CΔ diagnostics.

## M4: Abstraction

- Generics with monomorphization, constraints, static abstract members and operators, generic
  math on primitives and on user types.
- Interfaces as constraints, `Interface<I>`, dispatch tables, `[Union]` interfaces, type patterns.
- Delegates, lambdas, closure conversion, local functions, function pointers (D144) and `CD1030`.
- Indexer getters on user types (D150), `CD1005` narrowed to setters.
- Getter-only static abstract properties and their implementations (D153), `CD1004` narrowed.
- `CD2002` over values holding capturing lambdas (D154).
- Top-level statements (D155), `CD1033`, `CD1022` retired; `Process.Run` with the first std.
- `string` as UTF-8 text (D148): the corelib struct, equality, string `switch` and patterns,
  `foreach` over runes, `Rune`, `Startup.Args()` and `Process.Args()` as strings, `CD1031`,
  `CD1032`, `CD1020` retired.
- Every `CD5xxx` rule, `CD2002`.

Accepted when: `generics` conformance passes; a generic `List<T>` and an `Interface<IAllocator>`
arena work in a sample.

## M5: C import and export

- The rest of the C frontend: comments into doc comments (`cdelta.Doc`), the import cache.
- `[CMacro]` in every form of D030, `CSource` items, macros of constant addresses.
- `[Align]`, `[Interrupt]`, `[NoAlias]`, `AsmSource` and `CppSource` items, `EntrySymbol`,
  `LinkerScript`, `LinkerArgs`, the embedded targets ([language/c-parity.md](language/c-parity.md)).
- `[Export]`, the export header, static and shared libraries, `--emit-c`; the CMake and
  `pkg-config` files of libraries and the `CMakeLists.txt` of the C source output (D165).
- Every `CD6xxx` rule.

Accepted when: `zlib`, `sqlite`, `vulkan-headers` and `export-lib` end to end cases pass; the
layout assertions of every imported struct pass.

## M6: Comptime

- The interpreter, static initializers, `Comptime(...)`, `[Comptime]` parameters, folding and
  pruning, `TypeInfo`, `Builtin`, `Embed`, `CompileError`, quotas.
- Method reflection and `MethodInfo.As<TDelegate>()` (D176).
- Unrolled loops over comptime-only values and `TypeInfo` arguments
  ([language/comptime.md](language/comptime.md#walking-a-type)).
- Every `CD4xxx` rule.

Accepted when: `comptime` conformance passes; differential tests pass.

## M7: Std and SDK

In this order, each step tested by the ones before it:

1. `CDelta.Sdk` packed into a local package, `cdc init`, and tests
   ([language/modules-build.md](language/modules-build.md#tests)): `[Test]` beside the code and in
   test projects, `cdc test`, a process per test, `--filter`, `CD0013`; until `Std.Testing` exists,
   a test fails by returning an error or panicking.
2. The first version of the std ([std.md](std.md#first-version)), with its own tests, including the
   `string` members of `Std.Text`, the formatting and hashing of [std.md](std.md#formatting) with
   `string.Format`, `IFormattable`, `TypeInfo.Implements`, the `TypeInfo` of arrays, optionals and
   unions and `[CompileErrorAtCaller]`, the mode on constrained calls of operators, the incidental
   growth panics of D026, `Std.Testing` with `Assert` and `Testing.Allocator()`. The interpreter
   computes the Unicode tables in under 5 s and 256 MB with a Release `cdc` on the CI machine,
   measured as what a build of a program that maps case adds, with no cached result, to the build
   of an empty program: the rest of the process is the frontend's and changes with the native
   `cdc`. Comptime results are cached per user, as
   [compiler/architecture.md](compiler/architecture.md#caching) describes (D253).
3. Cross compilation to every tier 1 target, the `auto` order of toolchains (D108) over the
   `clang` and `zig` providers, and `cdc test --target` with the `TestRunner` of each tier 1
   target.
4. Stack traces (D199): `StackTraces`, the capture of frames and the build identifier in the
   runtime, `StackTrace.BuildId()`, `<PackageName>.symbols`, the resolution by `llvm-symbolizer` in
   `cdc run` and `cdc test`, `cdc symbolize`, and the fourth parameter of `[PanicHandler]`, on every
   tier 1 target.
5. Dependencies (D164, D185): `SourceReference` by URL and hash or by `Path`, with recipes for C,
   `PkgConfig` on `NativeLibrary`, the [linkage](language/modules-build.md#linkage) `Static` and
   `System`, `cdc add`, `cdc remove`, `CD0010`.
6. The package format with the `CDelta` package type, NuGet packaging and lock files, `cdc publish`,
   the `CDelta.Cli` tool.
7. The spike of D245: the C# frontend and the subset checker published with NativeAOT as a library
   with a C API that keeps a session, called from a C program that opens a sample project, binds
   it, changes a document and reads the diagnostics and the IR. If NativeAOT fails, the same with
   the library self-contained and hosted through the .NET hosting API. The result is recorded as a
   decision before step 8.
8. Compilation hooks ([language/comptime.md](language/comptime.md#compilation-hooks)) over the
   interpreter: `[CompilationHook]`, `Compilation`, the `Namespace`, `Partial`, `Location`,
   `Unknown` and `DeclaringType` of `TypeInfo`, `AttributeInfo.Is` and `CompileError` at a location
   (D263), the two bindings, the hook view of the IR, `CDeltaInput`, the cache of a
   hook's output, `CD4016` to `CD4019`, `cdc generate` and the `CDeltaGenerate` target; `cdc lsp`
   and the VS Code extension of `editors/vscode/`; the SDK without the analyzer and the suppressor,
   `CS8509` in `NoWarn` and decided by `CD2001`; the library and the C program
   of the spike in the repository as `src/CDelta.Roslyn` and the end to end case `roslyn` (D251,
   D256), with the functions of the spike: `cdr_open`, `cdr_change`, `cdr_diagnostics` of the whole
   package, `cdr_ir`, `cdr_free` and `cdr_close`.
9. The CI runners of the Windows and macOS hosts
   ([compiler/driver-toolchain-sdk.md](compiler/driver-toolchain-sdk.md#hosts), D266), with the
   joined streams of a test under `cmd.exe`.

Accepted when: `sdk` and `cross` end to end cases pass; the std's tests pass in all modes on every
tier 1 target, the aarch64 and Windows ones under their runners from a Linux host; the CI of the
Windows and macOS hosts of
[compiler/driver-toolchain-sdk.md](compiler/driver-toolchain-sdk.md#hosts) passes; a sample project
opens in VS Code with completion from the C# language server and CΔ diagnostics from `cdc lsp`, the
IDE loading no assembly of CΔ; a sample whose hook generates the members of a partial struct from a
`CDeltaInput` file builds, shows those members in the IDE, and reports a diagnostic of a second hook
in `cdc` and in VS Code, the owner checking what happens in VS Code by hand, since no test drives
the editor; the `deps` end to end case builds a program with a C library of the case's
own from a `SourceReference` to a local archive it packs from its directory, and with zlib of the
system through `PkgConfig`; the `test` end to end case runs tests beside the code and in a test
project, and a failed assertion reports both values and the line of the call; a panic in a test
prints its frames resolved to files and lines on every tier 1 target, and `cdc symbolize` resolves
the same report saved from a build in ReleaseSafe.

## M8: kabic

The steps of [kabic-migration.md](kabic-migration.md) that give CΔ its own projection of C.

- The clean room of the annotation vocabulary (D170) and the review of kabic's pieces against it,
  then the doc tags (D183) of the C frontend and the annotation manifest read into annotations.
- `CDelta.Projection` and the CΔ projection mode of `CDelta.Projection.CSharp`, run in the build
  for an import with `Project` ([language/c-interop.md](language/c-interop.md#projection)), with
  the `CProjection` options, `cdc project --surface` and `--check` (D268).
- A test of the C frontend comparing the layout of every imported record, its offsets, enum values
  and constants with what the C compiler computes.

Accepted when: the vocabulary of the clean room and the review of kabic's pieces are recorded; the
zlib, sqlite and vulkan end to end cases, with their imports projected into CΔ in the build, compile
and pass their runtime checks, and `cdc project --check` passes against their surfaces.

## M9: Hardening

- The GCC provider.
- The toolchain differential test: every conformance case gives the same output when its C is
  compiled by each provider.
- The reference: doc comments on every public declaration of the corelib and the std, and
  `eng/docs.sh` in the CI level
  ([compiler/engineering.md](compiler/engineering.md#reference)).
- Coverage: `eng/coverage.sh` for the compiler and for CΔ code
  ([compiler/engineering.md](compiler/engineering.md#coverage)).
- `CDelta.Testing.Substitutes` ([substitutes.md](substitutes.md)), moved here from the arc
  Testing (D276).
- `[Test(Panics = ...)]`, and references with `Test="true"` and `CD0014`, moved here from the arc
  Testing for the substitutes and the tests of the std (D279).
- The reflection the substitutes' hook reads: the `Methods`, `GenericMethods` and `Interfaces` of
  an interface, and `Invoke()` of a delegate or function pointer
  ([language/comptime.md](language/comptime.md#comptime-only-values)) (D279).
- The reflection the hook of `CDelta.Composition` reads: `TypeInfo.Constructors` and the `Role` of
  each `ReferenceInfo` ([language/comptime.md](language/comptime.md)) (D328), and a struct built
  where `new` stores it (D329).
- Unit tests of the std, and `cdc test` of every package of CΔ code in the CI level
  ([compiler/engineering.md](compiler/engineering.md#tests-of-cδ-code)) (D278).
- C tables of function pointers projected as CΔ interfaces, consumed and implemented in CΔ
  ([compiler/projection.md](compiler/projection.md#tables)) (D284).
- The debug allocator that checks what it promises, and `StackTrace.Capture`
  ([std.md](std.md#debug-allocator)) (D286).
- Every test that allocates checked by the debug allocator, and `Testing.FailingAllocator`
  ([std.md](std.md#stdtesting)) (D293).
- The debug allocator's page mode, the frames of each `Free` in its reports, access faults as
  panics, and `Testing.CheckAllocationFailures` ([std.md](std.md#debug-allocator)) (D294).
- `eng/design.sh`, which lists what the documents design and the code does not build yet, and its
  first run over M0 to M9, each item it finds built or moved to a later milestone
  ([compiler/engineering.md](compiler/engineering.md#design-against-the-code)) (D287).
- The guide to clean CΔ ([guide/README.md](guide/README.md)) (D290): every example a sample under
  `samples/` that the CI builds and runs, `libc-projected` among them, a part of libc imported with
  `Project` and annotation manifests and used as idiomatic CΔ.
- What the guide's examples need (D291): `EnumerateLines` and `Split` into a span of `string`,
  `Heap.C()`, `Heap.Page()` and `Heap.Arena()` ([std.md](std.md#stdheap)), and the conversion of
  [interface values](language/generics-interfaces-delegates.md#2-as-a-value-dynamic-dispatch) to an
  interface their interface extends.
- A scratch buffer in one line: `new T[n]` converted to a span is stack memory
  ([language/types.md](language/types.md#arrays)) (D307).
- Fewer `Try()`: running out of memory panics with `Try` twins for code that must survive, and
  console writes return nothing ([std.md](std.md)) (D308, D309).
- What the engine's projection needs: `ann.default` only on trailing parameters (`CD6022`), a
  `const` pointer to a plain struct as `in T`, structs of slots and data as structs with a method per slot, and
  constant arrays of a header as spans ([compiler/projection.md](compiler/projection.md))
  (D296, D297, D298, D299).
- What the engine's projection needs next: structs of data projected, the slots that share a
  context field as an interface, text parameters of callbacks, and pointers to a value of the
  caller's type as a generic `ref` ([compiler/projection.md](compiler/projection.md))
  (D300, D301, D302, D303).
- Releases: the release workflow of
  [compiler/engineering.md](compiler/engineering.md#releases) (D277).
- The language server (D311): `cdc lsp` serves completion, hover, signature help, definitions,
  references, rename, formatting and code actions filtered by the rules of CΔ, then CΔ sources take
  the extension `.csz`.
- Running, testing and debugging in any editor (D312): code lenses of `cdc lsp` to run, test and
  debug, `cdc dap` over `lldb-dap` and `gdb -i dap`, the `cdelta-devkit` extension beside the
  language extension `cdelta`, both on Open VSX.
- Build orchestration for an engine (D313), each designed in the build documents first:
  - `CDelta.Composition` ([composition.md](composition.md), D282).
  - `PkgConfigPath` and dependency providers that add an installed prefix or write a recipe,
    reading the toolchain from `cdc toolchain --json`; the providers `CDelta.Vcpkg` and
    `CDelta.CMake`, each fetching its own tool fixed by hash.
  - A CMake toolchain file written by `cdc` for any target, and the vcpkg triplet a provider
    derives from it.
  - Dependencies for the host beside those for the target, for tools that run during the build.
  - Prebuilt libraries chosen by target.
  - Content files copied to the output, a dependency's included.
  - The linkage `Dynamic`, and several outputs sharing one prefix.
  - Several projects in one build.
  - C projects (D186): the entry point at the C `main`, `CHeader`, the export header in the
    package's own C sources, and `cdc cmake` with `cdelta_add_library`.
  - Done when a test project shaped as an engine (a vcpkg port, a CMake library, a prebuilt library
    and a host tool, a plugin loaded at run time, assets) builds for Linux and Windows through `cdc`
    with no toolchain file or triplet written by hand.
- Bounded caches (D319): the caches of `obj/cdelta/` keep one build's worth, `zig`'s local cache is
  emptied after each build and its global cache lives in `<cache>/zig`, entries of the user's cache
  unread for 30 days are deleted, and `cdc cache [clean]`.
- Parity with the .NET CLI (D325): every row of compiler/dotnet-parity.md not marked missing, and the
  test that reads it.
- The check before a push costs what the change needs (D323): a push of documentation runs the checks
  of the documentation, foreign targets run at the hosted level, the object cache comes before the
  rest of the Performance arc, and each level prints the time of each phase.
- A dependency is checked once for its content (D326): the compilation of a source package shared
  within a process, and its verdict kept in the user's cache across processes.
- One directory for a tree (D320): `UseArtifactsOutput`, `ArtifactsPath` and `RestorePackagesPath`
  honoured, `CDeltaCacheDir` and `CDELTA_CACHE_DIR` for every cache, `zig`'s included.

Accepted when: `eng/design.sh` lists nothing of M0 to M9; the conformance suite passes on every
provider of every tier 1 target, the toolchain differential test passes, `eng/docs.sh` passes with
no undocumented public declaration of the corelib or the std, `eng/coverage.sh` writes a report of
both parts, `cdc test` of the std passes in `eng/ci.sh` with every public type of the std reached by
its own tests, and the `substitutes` end to end case tests code against a substitute of an interface
and of a C table, each with a slot that has a way back and one that has none, and a C table of each
form is called from CΔ, implemented by a CΔ struct and handed back to C, an optional slot included.

## M10: Self-hosting

The portable projects of
[compiler/architecture.md](compiler/architecture.md#host-and-portable-projects) become CΔ, one at a
time, in this order: the IR model, printer, parser and verifier, with the part of `Diagnostics`
they use; `Backend.C`; the core passes; the comptime interpreter, with the compilation hooks;
`Diagnostics`, whose registry a hook generates; `Toolchain`, `Driver` and `Cli`; `Frontend.C` over
`clang-c/Index.h`; `Projection` and `Projection.CSharp`. Then `cdc` is native (D245). Until then a
ported stage runs as a command of `cdelta-stages` over IR text, built from `src/native/` and
compared with its C# version on the C it writes (D334 to D337). The binary IR format with the
messages of the body provider, and the SHA-2 of `Std.Crypto`, come before the comptime interpreter,
whose stage answers its provider from the exchange the C# pipeline recorded (D348).

- The std modules the ported `Toolchain`, `Driver` and `Cli` use, before them: `Std.Json`,
  `Std.Compress` with zip archives, the SHA-2 of `Std.Crypto`, `Std.Net` with TLS, `Std.Net.Http`
  and `Std.Xml` ([std.md](std.md#later)) (D344).
- The binary IR format, and `cdelta-roslyn` with the whole C API of
  [compiler/frontend-csharp.md](compiler/frontend-csharp.md), which `cdc` calls
  for the binding and the IR of each package and `cdc lsp` for its sessions, published on a CI
  runner of each host OS, since NativeAOT compiles only for the OS it runs on.
- The project file read by `cdc` itself
  ([language/modules-build.md](language/modules-build.md#the-project-file)), with `--evaluation`
  from the SDK, and `cdc fetch` resolving `PackageReference` from the feeds without restore.
- The archives of `cdc` per host OS of
  [compiler/driver-toolchain-sdk.md](compiler/driver-toolchain-sdk.md#distribution).
- The bootstrap of [compiler/driver-toolchain-sdk.md](compiler/driver-toolchain-sdk.md#bootstrap):
  the C of `cdc` for every tier 1 target in the release source archive, `eng/bootstrap.sh`, and the
  CI job that builds `cdc` from that C with `gcc` and checks that the result regenerates the same
  C.
- `GeneralAllocator` and `Heap.General()`, single-threaded, used by the compiler ported to CΔ
  ([std.md](std.md#general-allocator)) (D295), with a benchmark in the repository that compares it
  to `Heap.C()` on glibc, musl and Windows, in time and in memory held. Then the allocators shared
  between threads: `Heap.General()` with a heap per thread, `DebugAllocator`, the arenas and
  `FixedBufferAllocator`, after `Interlocked` and `Volatile`, with the benchmark run on several
  threads (D350).
- Every defect or friction of the language, the std or the design met while porting is recorded as a
  finding of [quality-review.md](quality-review.md#findings-while-working), for M11.
- While a component exists in both languages, both run in CI and must give identical output on
  every golden file and conformance case.
- A C# component is deleted when its CΔ version passes alone. Its unit tests become `[Test]`
  methods in the files they test, and its xunit tests are deleted with its C#; the conformance
  suite and the golden files stay as data.

Accepted when: every portable project is CΔ; the compiler built by itself produces C identical to
the compiler built by the previous release on the whole conformance suite; a compiler built from the
bootstrap C with `gcc` regenerates that C byte for byte; the only C# left is inside the two
NativeAOT programs: `Frontend.CSharp`, `Frontend.CSharp.Rules`, the C# `Diagnostics` they use, the corelib's reference build and
their Roslyn glue in `cdelta-roslyn`, and `CDelta.Editor` with its protocol in `cdelta-editor`; on a machine with no .NET installed, the archive of
`cdc` builds, tests and runs a sample project with a package reference, and `cdc lsp` serves it.

## M11: Consolidation

The review of [quality-review.md](quality-review.md) over everything M0 to M10 built: the
principles, the decisions, the design documents, the choices of tools and libraries, and the
implementation, in that order, starting from the findings recorded since M7. It comes after M10
because the self-hosted compiler is the first large program written in CΔ, so the design is judged
by its own use, and before 1.0 because until then the rules of edition `1` may still change.

- The measures of the implementation taken on the whole tree, and the decision that fixes their
  thresholds.
- Coverage at its targets: 90% of lines for the std and the corelib, 80% for the compiler
  ([compiler/engineering.md](compiler/engineering.md#coverage)) (D285).
- The review, layer by layer, each finding ended as a refactoring, a design change, an accepted
  decision or a removal.
- The std against its references (D343): every component of the std that a mature C library also
  provides (the general allocator, the hash collections, sorting and searching, the formatting
  and parsing of numbers, UTF-8 and case mapping, paths, processes) is tested against that
  library: the same random inputs give the same results, the parsers are fuzzed, the conformance
  data published for a standard (the test files of Unicode) pass, and the std's tests run under
  the address and undefined behavior sanitizers of the C compiler. Each component ends kept,
  fixed, or replaced by a std type over the C library.

Accepted when: every layer has been reviewed and every finding has ended in a commit or a decision;
every component of the std has been tested against its reference and ended in a decision;
the thresholds run in CI and pass; coverage meets its targets; `eng/design.sh` lists nothing of M0
to M11; the conformance suite, the golden files and the C of the self-built compiler are unchanged
except where a decision of the review changed them, each change with its tests.

## M12: Extras

Arcs that start after M11, each on its own and in any order unless it names an arc it needs, each
accepted by its own criteria.
They extend what M6 to M10 built without changing it. A portable project an arc adds is written in
CΔ from the start. Each ends with the review of [quality-review.md](quality-review.md) scoped to
what it changed.

### BCL parity

- The modules of the [std](std.md#first-version) the first version leaves out, then the rows of
  [bcl-parity.md](bcl-parity.md) that are open or filled by a projection, each decided before it is
  built.
- `Std.Threading` (D152).

Accepted when: each module ships with its tests passing in all modes.

### Dependencies

- `CConfigHeader` and `CD0012`.
- `cdc deps` and `cdc recipe`.

Accepted when: a dependency built with a config header links statically and dynamically from the
same reference.

### File-based programs

- File-based programs (D184): the `#:` directives, the `CSource`, `CIncludeDir`, `CDefine` and
  `NativeLibrary` properties, `cdc <file.csz>` with its cache, `cdc init --from`, `CD0011`.

Accepted when: the `file` end to end case runs a file-based program with a C source as a script,
by `cdc` and by `dotnet run`.

### Testing

The rest of [tests](language/modules-build.md#tests).

- `[Theory]` with `[InlineData]` and `[MemberData]`.
- `Testing.Executable` for integration tests.
- `cdc test --list`, `--json` and `--report junit`, and the test adapter of the SDK.
- `cdc test --coverage` on every OS, through the instrumentation of the C compiler: its data stays
  in the intermediate directory, never beside the sources, and the report goes to standard output
  at the level of detail asked for, for a pipe to keep.
- Fuzzing: a generator of valid CΔ programs, guided by coverage, whose oracle is comptime: a
  computation evaluated by the interpreter and the same computation compiled must agree, and the
  compiler must not crash; every program that disagrees becomes a conformance case.

Accepted when: the `test` end to end case runs a theory, an expected panic and a test of an
executable; the C library of a `Test` reference is absent from a non-test build; VS Code lists and
runs a test.

### Performance

Measured before it is optimized (D158), on every front a user or a contributor waits on or pays for
(D318). Every measure is recorded in CI on the same machine class, kept as a history, and a
regression beyond its budget fails the build.

- Measurement: a benchmark corpus of real samples and of generated stress programs that grow along
  one axis each (modules, functions, generic instances, imported headers, comptime work, file
  size); `cdc --time` and memory per phase; a harness that runs each measure several times and
  reports the median and the spread; the budgets in a committed file, changed only by a commit
  that says why.
- Building `cdc`: the time of a clean and of an incremental build of the compiler, the size of the
  published `cdc`, `cdelta-roslyn` and `cdelta-editor`, and the startup time of `cdc`.
- Building with `cdc`: a compiler server, `cdc watch`, that keeps Roslyn, the imports and the core's
  state warm; the generated C split by module, with object files cached by the SHA-256 of their C;
  the parallelism of [compiler/architecture.md](compiler/architecture.md#parallelism), over the
  `Std.Threading` of the BCL parity arc; the `tcc` provider for `Debug` builds (D108); the comptime
  interpreter's execution form for every statement kind, decoded once per build, with frames from
  a stack of bytes and scalar locals in slots
  ([compiler/core-passes.md](compiler/core-passes.md#2a-comptime-interpreter), D265).
- The output: the size of executables and libraries in every mode, by section and by origin (the
  program, the std, generic instances, panic messages, formatting); the time and memory of the
  programs of the corpus against the same programs written in C, and the std's collections,
  allocators, text and formatting under their own benchmarks and against the C library that serves
  as their reference in M11 (D343), on every target, each with a budget as a multiple of its
  reference, as D333 sets one for the allocator; a component over its budget ends fixed or
  replaced by a std type over that library.
- The editor: the latency of diagnostics, completion and hover after an edit, and the memory of
  `cdc lsp` and `cdelta-editor` on the largest stress program.
- The repository: the time of `eng/check.sh`, of `eng/ci.sh` and of the hosted CI, and of each test
  suite, with the slowest cases listed so each is made faster or justified.
- Stress: programs at the limits (a function of tens of thousands of statements, generics nested
  deep, thousands of packages, headers the size of a platform's), run until they fail or finish,
  each failure ended as a fix or a documented limit.

Accepted when: a one-line change to a sample of a few thousand lines rebuilds and runs in Debug in
under one second on the CI machine; every measure has a budget and stays within it; the outputs of
the corpus are within a stated factor of their C versions in time and size; and every stress program
finishes or fails with a diagnostic naming the limit.

### Toolchains

- The MSVC provider, with the module definition file of `Dynamic` linkage on `msvc`.
- Toolchain packs with `cdc toolchain install` (D108, D163).
- The `gcc` provider for other targets than the host (D273).
- Targets read from their toolchain (D275): any triple whose architecture the compiler knows, its
  facts read from the compiler; a toolchain from a provider, from project properties, or from a
  CMake toolchain file.
- Cross compilation without Zig (D274): Linux sysroot packs and llvm-mingw, then the `zig`
  provider removed.
- Cross compilation to every tier 2 target, and tier 2 runners.

Accepted when: the conformance suite and the toolchain differential test pass on MSVC; every tier
2 target builds the conformance suite and passes it where a runner exists; every tier 1 target
builds and passes it with no Zig installed; the facts read for every listed target equal the ones
the compiler held before D275; and a target outside that list builds from a CMake toolchain file.

### Tooling

- `cdc fmt`.
- Debugging (D159): GDB loading its formatters by itself through a `.debug_gdb_scripts` section; a
  `.natstepfilter` and stepping that skips the prelude helpers; every type and function shown by
  its CΔ name; `result<void, E>` and enums shown by name in every debugger, the enum in a
  `.natvis` file included. The formatters of
  [compiler/backend-c.md](compiler/backend-c.md#debug-information) are built.
- The `BuildOptions` class that `cdc` generates
  ([language/modules-build.md](language/modules-build.md#build-options)).
- Editions (D161): `CDeltaEdition`, `LangVersion` per package, `cdc fix --edition`, and `CD0009` for a package of a newer edition.
- Documentation of the std in the generated reference.
- `cdc doc`: the core and the writers of docir as a package of CΔ code, with a reader of the IR,
  so the reference of a CΔ project, its C imports and projections included, comes from the
  declarations and doc comments the compiler already holds, and every comment carries its dialect;
  the C the backend writes carries the doc comments of what it defines (D288).

Accepted when: the `debug` end to end case inspects a `string`, a `Result` and a `[Union]` value
in GDB and LLDB; a sample reads a typed field of `BuildOptions`, and the IDE completes it; `cdc doc
read`, `link`, `write markdown` and `query` give the reference of a sample with a C import, a name
in a comment resolved to its declaration.

### C parity

- `Asm` with `[Naked]`, `FrameAddress`, `ReturnAddress`, `MustTail` and the `Vector64<T>` to
  `Vector512<T>` types, all designed first ([language/c-parity.md](language/c-parity.md)).
- C function bodies in the C frontend (comptime of `static inline` C functions).

Accepted when: the conformance directories of each feature pass on every provider that supports
it.

### Projections

The remaining steps of [kabic-migration.md](kabic-migration.md) up to KernelEngine. It runs
beside M10 instead of after it (D338).

- The C# projection mode of `CDelta.Projection.CSharp` and `CDelta.Projection.Zig`.
- The plugin protocol of projections (D167) and the version of the declaration layer of the IR
  (D168).
- `cdc project --lang` with `--out`, `--target` and `--check`, the shim and the refusal files
  ([compiler/projection.md](compiler/projection.md#other-languages)).

Accepted when: the probe, zlib, sqlite and vulkan end to end suites pass through `cdc project
--lang` in C# and Zig, and in CΔ through their build-time suites and `cdc project --check`
([compiler/testing.md](compiler/testing.md#projection-suites)); a plugin outside the compiler
projects them from the protocol.

### KernelEngine

- KernelEngine switches to `cdc project`, and kabic is archived.
- KernelEngine parts in CΔ, reloaded through the arc Hot reload.

Accepted when: KernelEngine builds with `cdc project`; an official KernelEngine part written in
CΔ runs in the engine and is reloaded while the engine runs after a change to its source.

### Hot reload

Functions patched inside the running process (D272).

- Hot reload builds: room for a patch at every function's entry, no inlining across functions,
  and a table of every function's address, internal ones included.
- The patch build: the functions whose IR changed, compiled into a shared library in which every
  other function and global is an external of the running process.
- The patcher, linked only into hot reload builds: it loads the patch with the system loader and
  writes a jump at the entry of each old function, on `x86_64` and `aarch64`, Linux and Windows.
- A changed layout of a struct, found by comparing `TypeInfo`, migrates the fields kept by name or
  refuses the patch.

Accepted when: a running program keeps its globals, its function pointers and its interface
values across a patch of a changed function, on every tier 1 target.

## 1.0

1.0 is not a milestone of features. It is declared by the owner after M11 is accepted and after a
period of months in which CΔ is used in real projects, KernelEngine among them, until no change to
the subset, to CΔ's rules or to the std is pending that would need a new edition. Until then CΔ is
experimental and edition `1` is still open: its rules may change between releases. From 1.0 on,
edition `1` is closed and every rule of
[language/modules-build.md](language/modules-build.md#editions) applies.

## Later

Not scheduled; each starts when a real program needs it, with its gaps reviewed first.

- **C++ libraries** (D172): the C frontend reads C++ through libclang and `cdc` generates an
  `extern "C"` shim compiled as `CppSource`: objects as opaque handles, constructors and
  destructors as functions, exceptions caught at the boundary as error codes, conversions for the
  C++ standard library types at the boundary. Templates are instantiated on demand: the instances
  the CΔ code uses (`std::vector<Player>`, with CΔ structs visible to C++ through the generated
  header) are generated in the shim, plus any a manifest names.
  The shim is imported as C and projected; C and Zig can use it as well.
- **Rust libraries** (D172): through uniffi. A crate that uses uniffi is read from its metadata
  and called through the boundary uniffi generated; for one that does not, `cdc` generates a
  wrapper crate that depends on it and marks the wanted functions and types with
  `#[uniffi::export]`, with concrete instances of its generics, and cargo builds it. A boundary
  of CΔ's own, without uniffi's serialization, only if performance requires it.
- **Interface importers** (D172): readers of the interface descriptions other languages already
  produce (rustdoc JSON, Nim's exported headers) into IR declarations and annotations, so their
  libraries are consumed idiomatically by CΔ, C# and every projection plugin.
- **The DOM** (D160): `[WasmImport(module, name)]` for JavaScript functions on `wasm32`, and a
  TypeScript projection that writes the JavaScript glue from the IR's imports and exports.

- **Iterators** (D151): `yield return` in a method returning `IEnumerable<T>` or `IEnumerator<T>`
  becomes a struct state machine generated by the frontend: locals live across a `yield` become
  fields, each `yield` a state, and the state lives in the caller's frame with no allocation. The
  result may only be iterated with `foreach` or held in a `var` local; converting it to the
  interface type is an error, except through `Interface<IEnumerable<T>>`.
- **Concurrency** (D152, [language/concurrency.md](language/concurrency.md)), in three steps:
  `IIo` with `BlockingIo` and `ThreadedIo`, structured `Task<T>` and the rest of the concurrency
  std, no compiler work; `EventedIo` over io_uring, IOCP and kqueue, with coroutine stacks carved
  from one reservation and stealing or per-core scheduling; and only if a program still needs it,
  `async` and `await` as the iterator transform, where an async frame is a struct of known size
  that never moves once started, so recursive async is an error and starting a task takes an
  allocator. `CD2010`, a `Task` held by a `using`, comes with the structured `Task<T>`.
  `Heap.General()` already has its heap per thread (D350).
- **The projection monorepo** (D164, D190): a community repository of the projections
  `CDelta.Native.<library>` of [projections-parity.md](projections-parity.md), each a
  `SourceReference` recipe and an annotation manifest, or a manifest alone for a library of the
  system. Facts are corrected by pull request, the repository builds every package for the tier 1
  targets in CI, and publishes it to NuGet, where `dotnet add package` and the C# projection reach
  it as well.
- **The official monorepo** (D190): the packages `CDelta.<area>` of
  [packages-parity.md](packages-parity.md), written in CΔ over the std and projections, and the
  dependency providers.
- **`CDelta.Web`** (D173), outside the std: over `CDelta.Native.Facil`, the projection of facil.io,
  accepting its own event loop, threads and allocator, with a thin minimal API on top with ASP.NET's
  names (`WebApp`, `MapGet`, `MapPost`, `HttpContext`, `Results`). Route templates are `[Comptime]`
  and compiled into a table, a route parameter without a handler parameter is a compile error,
  parameters and JSON bodies are bound through `TypeInfo`, and each request has an arena freed when
  it ends.
- **`CDelta.Native.Gtk`** (D173), outside the std: a projection of GTK4 and libadwaita, read
  with the facts of their GIR files (ownership, array lengths, nullability, errors) as
  annotations, with signals as delegates and GObject subclassing through the C API. Mobile is
  studied separately.
- **`CDelta.Data`**, outside the std, in two layers. The base has ADO.NET's abstractions and
  names: `IDbConnection`, `IDbCommand`, `IDbDataReader` (`Read`, `FieldCount`, `GetName`,
  `GetInt64`, `GetString` with text valid until the next row, `IsDBNull`), `IDbTransaction` as a
  `using` that rolls back unless committed, and `DbProviderFactory`. A driver implements them and
  gives its parameter marker (`?`, `$1`, `@p1`). Code over a connection is generic over
  `TConnection : IDbConnection`, so a known driver costs no dispatch, or takes an
  `Interface<IDbConnection>` when the driver is chosen at run time. The micro ORM above it uses only
  those interfaces, so it works with every driver: SQL written by hand, `Query<T>`,
  `QueryFirst<T>`, `QuerySingle<T>`, `Execute` and `ExecuteScalar<T>`; parameters from an
  interpolated string handler, each hole a bound parameter and never text; the fields of `T` a
  comptime table, matched to the columns of a statement once at its first execution; results to an
  allocator, or row by row. The providers, `CDelta.Data.Odbc`, `CDelta.Data.Sqlite` and
  `CDelta.Data.Postgres`, sit on projections (D173): ODBC, whose driver manager
  reaches every database that ships an ODBC driver, and SQLite and libpq natively, for speed and
  because libpq's non-blocking socket joins `IIo` where ODBC's asynchrony does not. The
  abstractions and the micro ORM are the thin layer on top.
- **A migrator** in `CDelta.Data`: SQL scripts applied in order, each in its own transaction,
  and recorded with its checksum in a table, refusing to continue when an applied script was
  edited. The scripts of a `migrations/` directory are embedded in the program, listed by the
  asset hook of the std and read with `Embed`, so their order and checksums are computed and
  checked when compiling and a malformed or duplicated name is a compile error. A script holds many
  statements, run by the provider as one batch where the engine allows it (SQLite and libpq do),
  so semicolons in triggers and literals need no splitting. Files use the `-- migrate:up` and
  `-- migrate:down` sections that external migration tools also read, and a failure is a `Result`
  naming the script and the statement. The migrations table is created through the provider, so
  its dialect stays with the driver.
