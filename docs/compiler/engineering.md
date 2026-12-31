# Engineering

How the compiler itself is built, tested and written. Everything here is fixed; a need this
document does not cover is a question for the design, not a choice of the implementer
([../../AGENTS.md](../../AGENTS.md#working-on-a-milestone)).

## Environment

Everything runs in the distrobox `dev`. It provides:

| Tool | Version | Use |
|---|---|---|
| .NET SDK | 10.0, the feature band pinned by `global.json` | building and testing the compiler |
| `zig` | 0.15.1 or newer | the default C toolchain |
| `clang` and its sanitizer runtime | 18 or newer | the alternative toolchain, the toolchain differential test, sanitizers |
| `gcc` | 13 or newer | the toolchain differential test |
| `tcc` | 0.9.28 or newer, built from the commit pinned in `eng/setup-dev.sh` into `/usr/local` | the `Debug` toolchain, the toolchain differential test |
| `qemu-aarch64` and an aarch64 glibc sysroot | any | running `aarch64-linux-gnu` tests; the sysroot is `CDELTA_SYSROOT_AARCH64_LINUX_GNU`, default `/usr/aarch64-linux-gnu` |
| `wine` | 9 or newer | running `x86_64-windows-gnu` tests |
| `zlib`, `sqlite3` and Vulkan development headers | any | the `zlib`, `sqlite` and `vulkan-headers` end to end cases |
| `kcov` | 42 or newer | measuring the coverage of CΔ code ([Coverage](#coverage)) |
| `docir` | built from the tag pinned in `eng/setup-dev.sh` into `/usr/local`, with `zig` 0.16 or newer | the reference ([Reference](#reference)) |
| `adr-tools` | 3.0.0 or newer | the decision records ([Decision records](#decision-records)) |
| `zstd` | any | unpacking the LLVM release the builtin headers of libclang come from |
| `shellcheck` | 0.9 or newer | the check that no shell script has a `!` that `set -e` ignores |
| `git`, `bash` | any | |

`dev` is Ubuntu 24.04. `eng/setup-dev.sh` installs what the base image lacks with `apt`
(`qemu-user`, `libc6-arm64-cross`, `wine64`, `clang`, `libclang-rt-dev`, `gcc`, `zlib1g-dev`, `libsqlite3-dev`, `libvulkan-dev`, `adr-tools`, `zstd`, `shellcheck`) and checks every
version of the table; it is idempotent and changes nothing outside the container, so it writes no
profile file. Ubuntu's `tcc` predates `_Thread_local`, so the script builds `tcc` from source.
`zig` and the .NET SDK are part of the image; the script only checks their versions.

The Zig that the [Zig projection](projection.md#other-languages) writes, and its end to end suites,
are for one pinned version of `zig`, 0.16.0, the `ZIG_VERSION` of `.github/workflows/ci.yml`; the
two change together.
`zig` stays in the image as a tool of those tests when it is no longer a toolchain (D274).

When a document requires something the container lacks (a compiler, a runtime, an emulator, a
sysroot), install it: add it to `eng/setup-dev.sh` and to the table above in the same commit,
never work around its absence by weakening a test or a check. This covers the development
environment only; packages the compiler references stay under [Packages](#packages).

These minimum versions are also the ones `CD0002` checks (`msvc`: Visual Studio 2022 17.8 or newer).

`global.json` pins `sdk.version` to the newest 10.0 feature band available at M0 with
`rollForward` set to `latestPatch`.

## Packages

Package versions are central (`Directory.Packages.props`, `ManagePackageVersionsCentrally`). At
M0 each is pinned to the newest stable release of the line given here; later upgrades are
decisions.

| Package | Line | Projects |
|---|---|---|
| `Microsoft.CodeAnalysis.CSharp` | 5.0.x, the line whose newest language version is C# 14 | `Frontend.CSharp`, `Frontend.CSharp.Rules` (with `PrivateAssets=all`), their tests |
| `Microsoft.CodeAnalysis.CSharp.Workspaces`, `Microsoft.CodeAnalysis.CSharp.Features` | the same version as `Microsoft.CodeAnalysis.CSharp` | `Editor` (D315) |
| `ClangSharp` and its `libClangSharp.runtime.*` and `libclang.runtime.*` packages for `linux-x64`, `linux-arm64`, `win-x64`, `osx-arm64` | the newest stable major, all of the same version | `Frontend.C` |
| `xunit.v3`, `xunit.runner.visualstudio`, `Microsoft.NET.Test.Sdk` | newest stable | tests |
| `coverlet.collector` | newest stable | tests, for [Coverage](#coverage) |
| `dotnet-reportgenerator-globaltool`, a local tool in `.config/dotnet-tools.json` | newest stable | [Coverage](#coverage) |

Outside `Release`, `cdc` carries the Roslyn assemblies with the native code of the machine that
builds it (ReadyToRun, compiled by the .NET SDK's `crossgen2` package), because a short compiler
process otherwise spends much of its time compiling Roslyn again. `Release` packages serve every
host, so they carry the assemblies as published.

No other package is added without a decision. In particular there is no command line library (the
`cdc` parser is written by hand in `CDelta.Cli`), no MSBuild package (the SDK runs `cdc` through
`Exec`), no assertion, mocking or snapshot library, and no YAML library before M8.

If the 5.0.x line of Roslyn does not support exactly C# 14, stop: that is a question.

## Solution and project settings

`CDelta.slnx` contains every project under `src/`, `lib/` and `tests/`. `Directory.Build.props` at
the root sets, for every project:

| Property | Value |
|---|---|
| `LangVersion` | `14` |
| `Nullable` | `enable` (compiler projects only; `lib/` projects set their own) |
| `ImplicitUsings` | `enable` (compiler projects only) |
| `TreatWarningsAsErrors` | `true` |
| `AnalysisLevel` | `latest` |
| `UseArtifactsOutput` | `true`, so outputs go to `artifacts/` |
| `Deterministic` | `true` |
| `InvariantGlobalization` | `true` |
| `Version` | `0.0.0` until the MVP, `0.1.0` at the MVP, then the minor version grows by one per milestone |

Project names are the names of [architecture.md](architecture.md#projects) with the `CDelta.`
prefix, which is also the root namespace and the assembly name. Test projects are named after the
project they test with `.Tests`.

### The corelib project

`lib/corelib/CDelta.Corelib.csproj` builds the corelib with Roslyn and no BCL:

- `TargetFramework` `net10.0`, `DisableImplicitFrameworkReferences`, `NoStdLib`,
  `NoCompilerStandardLib`, `GenerateAssemblyInfo` `false`, `ImplicitUsings` `disable`, `Nullable`
  `disable`, `AllowUnsafeBlocks` `true`, `ProduceOnlyReferenceAssembly` `true`;
- assembly name `CDelta.Corelib`, version equal to the compiler version; `CD0008` compares both.

### The std project

`lib/std/CDelta.Std.csproj` gives Roslyn and the IDE the reference assembly `CDelta.Std` of the
std. The driver compiles the std's sources into every build as the implicit package `CDelta.Std`,
a dependency of every package; unused std code is never compiled to C because only reachable code
is lowered.

`cdc test lib/std/CDelta.Std.csproj` tests the std: a root project in the std's own directory is
the std, built as the root package with its tests and with no implicit `CDelta.Std` beside it, so
its name does not clash with itself.

### Where `cdc` finds its files

`CDelta.Cli` copies into its output directory, as build content:

```
lib/corelib/CDelta.Corelib.dll
lib/std/**/*.csz
```

`cdc` finds them under `<AppContext.BaseDirectory>/lib`. When `CDELTA_LIB` is set it replaces that
`lib` directory: the corelib is `$CDELTA_LIB/corelib/CDelta.Corelib.dll` and the std
`$CDELTA_LIB/std/`, and the content of the std's source references `$CDELTA_LIB/sources/` (D370). The analyzer is a project reference of `CDelta.Driver`, loaded in process.

## Writing code

### All projects

- File-scoped namespaces; the namespace is the project's root namespace plus the folder path.
- One top-level type per file, the file named after the type.
- Classes are `sealed` unless they are `static`.
- Private fields `_camelCase`; everything else follows the .NET naming guidelines.
- `var` when the type is visible on the same line; otherwise the type name.
- No comments except doc comments that state what a caller relies on; no `#region`, `#nullable`
  or `#pragma warning`. A magic number is a named constant.
- Every public type and member of `lib/corelib` and `lib/std` has a doc comment of at least a
  `<summary>`; a public member of the compiler has one when a caller relies on more than its name
  and signature say.
- `.editorconfig` at the root encodes these rules and the build enforces them with
  `EnforceCodeStyleInBuild`.

### Portable projects

The rules of [architecture.md](architecture.md#host-and-portable-projects), with these
clarifications:

- Data is `record struct` or `struct`. A `sealed class` is allowed only for an owner of tables
  (`Module`, `Body`, a builder, a pass, a cache), never for an element of a table.
- Interfaces are allowed and are used as constraints or as the boundary between components
  (`IBodyProvider`, `IToolchainProvider`); a class implements at most the interfaces it needs and
  never inherits from another class.
- BCL collections (`List<T>`, `Dictionary<TKey, TValue>`, `HashSet<T>`) and BCL I/O, process and
  hashing APIs are allowed: the port replaces them with the std.
- An operation that can fail because of the user's input returns a value or reports into a
  `DiagnosticBag`; only a compiler bug throws.

### The two versions of a stage

While a component exists in C# and CΔ, its CΔ version is the project
`src/native/<Project>/<Project>.csproj` over `CDelta.Sdk`, with the same name as the C# project it
replaces. These projects are not in `CDelta.slnx`: `eng/native.sh` builds them with the `cdc` and
the SDK just built from the tree, the way samples build, and `eng/check.sh` and `eng/ci.sh` run it.

The C# driver stays the pipeline. A ported stage is reached through `cdelta-stages`, the project
`src/native/CDelta.Stages`: an internal CΔ program of the tree with one command per stage, which
reads the text IR and writes what the stage writes. It is never distributed and goes away when `Cli`
is CΔ.

Before a component is ported, its C# sources are bound as a CΔ project, and the diagnostics of the
subset checker are the list of what the port changes. A std member the port needs and the std lacks
is a question for the design, never a helper written inside the compiler.

Both versions of a stage are compared on what they write. For each conformance case and golden file,
on the targets the case already runs for, the C# pipeline dumps the IR the stage receives,
`cdelta-stages` runs the CΔ stage over it, and its output must equal the C# stage's byte for byte. A
C# component passes alone when its project is deleted, the C# driver reaches the stage through
`cdelta-stages`, and `eng/ci.sh --full` and every hosted run are green. Each of its xunit tests
becomes a `[Test]` method in the CΔ file it tests or a golden file, and the commit that deletes it
says which.

### Host projects

Ordinary C#. The Roslyn object model is used as Roslyn intends.

## Parallelism

Everything runs on one thread until the [performance arc](../roadmap.md#performance). The
parallelism of [architecture.md](architecture.md#parallelism) is a later optimization, which
determinism already allows. Tests are not the compiler: [CI](#ci) runs independent builds side by
side, each on one thread.

## Hashes

- Generated C names: FNV-1a as in [backend-c.md](backend-c.md#names).
- Cache keys and file identities: SHA-256, written as lowercase hex.

## Tests

- xunit v3. Each test project mirrors the folders of the project it tests.
- **Golden files** live in `tests/<Project>.Tests/Golden/<Area>/`, one input and one expected file
  per case with the same name (`try-propagates.csz` and `try-propagates.ir`, `vec2.ir` and
  `vec2.c`). A shared helper compares the output with the expected file and, when
  `CDELTA_UPDATE_GOLDEN=1`, writes it instead.
- **Public API baselines** of the std and the corelib are compared as golden files, with the same
  update variable ([../std.md](../std.md#the-baseline)).
- **Analyzer tests** do not use the Roslyn analyzer testing packages, which assume the BCL. A
  helper compiles a source against the corelib, runs the analyzer and the suppressor through
  `CompilationWithAnalyzers`, and compares the diagnostics with a `.diagnostics` file in the
  conformance format.
- **Conformance** is the project `tests/CDelta.Conformance.Tests`, an xunit theory over
  `tests/conformance/**/*.csz`, one case per file, mode and target. `tests/conformance/run.sh`
  runs it with `dotnet test` and passes `--mode`, `--target` and `--filter` as test run
  parameters.
- **End to end** cases are directories `tests/e2e/<case>/` with a `test.sh` that exits `0` on
  success; `tests/e2e/run.sh` runs every case, or the ones named as arguments.
- The case `vscodium` runs the VS Code extension of `editors/vscode/` in a real VSCodium. It
  fetches a pinned VSCodium release for Linux x64 once, checks its SHA-256 and keeps it under
  `$XDG_CACHE_HOME/cdelta/e2e/vscodium`, so it needs the network on the first run only. The editor
  runs headless on a virtual X server (`xvfb-run`, installed by `eng/setup-dev.sh`), with
  `WAYLAND_DISPLAY` unset and the X11 backend forced, so it never reaches the display of the
  person running it; its configuration, state, data, cache and runtime directories, the user data
  and the extensions are all in the temporary directory of the case, and the whole process group
  is killed when the case ends. It starts with `--extensionDevelopmentPath=editors/vscode`, the
  setting `cdelta.cdcPath` pointing at the `cdc` under test, and `--extensionTestsPath` pointing at
  `tests/e2e/vscodium/runner/index.js`, which uses only the `vscode` API and Node's `assert`. The
  runner opens a project of `CDelta.Sdk` and a file with no project, checks that a `.csz` document
  is of the language `cdelta` and that a `.cs` one is not served, and checks through the
  built-in commands of the editor the diagnostics of a `CD` rule appearing and clearing,
  completion, hover, signature help, definition, references, highlights, and the rename of a
  member of the project and the refusal to rename one of the std. The exit code of the editor is
  the result. Like every case it runs at the CI level and, on Linux, in the hosted level.
- **Running a foreign target's program**:

| Target | Command |
|---|---|
| the host | the program itself |
| `aarch64-linux-gnu` on an x86_64 host | `qemu-aarch64 -L $CDELTA_SYSROOT_AARCH64_LINUX_GNU <program>` |
| `x86_64-windows-gnu` on Linux | `wine <program>.exe` |
| any other | built, not run |

## Roslyn probes

Some of the design relies on how Roslyn binds sources against our own corelib. M0 adds
`tests/CDelta.Frontend.CSharp.Tests/Probes/`, one test per assumption, each binding a small source
against the corelib and asserting there is no error. Lowering reads Roslyn's bound operations,
never its IL emitter, so only binding matters.

| Probe | Source |
|---|---|
| empty module | `static class M { }` |
| string to span | `ReadOnlySpan<byte> s = "abc";` |
| string to pointer | `byte* p = "abc";` in an `unsafe` context |
| span as a field | `struct S { public Span<int> Items; }` and `S*` |
| stackalloc | `int* p = stackalloc int[4]; var s = new Span<int>(p, 4);` in an `unsafe` context |
| stackalloc to span is rejected | `Span<int> s = stackalloc int[4];` fails with exactly `CS8346` |
| collection expression | `Span<int> s = [1, 2, 3];` |
| span iteration and ranges | `foreach (var x in s)`, `s[1..]`, `s[^1]` |
| result conversions | `Result<int, E> F() => 1;` and `=> E.A;` |
| defer and try | `Defer(() => G());`, `var v = F().Try();` |
| panic | `throw Panic("x");` as the last statement of a non-void method |
| variadic extern | `static extern int printf(byte* f, __arglist);` and a call |
| extern without attribute | `static extern int f(int x);` binds, with CS0626 suppressed |
| attribute arrays | `[Import("a.h", Defines = ["X"])]` |

A probe that fails stops the milestone: it goes to the questions file with the Roslyn diagnostic,
and nothing is changed in the corelib or the subset to make it pass.

## Reference

The reference of the code is generated, never written or committed. `eng/docs.sh` runs `docir` over
`lib/corelib`, `lib/std` and `src`: `docir read` gathers declarations and doc comments, `docir link
--strict` resolves the names the comments mention, and `docir write markdown` renders the three,
linked into one document so names resolve across them, as one page per namespace under
`artifacts/reference/`. It fails when a comment names something that does not exist, or when a
public type or member of `lib/corelib` or `lib/std` has no doc comment. The documents of `docs/`
stay the specification; the reference only says what each declaration is, and `docir query <name>
src` answers the same from the sources.

## Decision records

The decisions are the records of `docs/adr`, one file each, written and linked with adr-tools: `adr
new` makes a record, `-s` supersedes an earlier one and `-l "N:Amends:Amended by"` amends it, and
`adr generate toc` writes `docs/adr/README.md`. `eng/adr.sh`, run by `eng/docs.sh`, fails when a
record is not in the format adr-tools writes (the heading `# N. Title`, the date, then Status,
Context, Decision and Consequences in that order, the file named from the number and the title),
when a link of a Status section does not name its record, when the index differs from what `adr
generate toc` prints, and when a record that exists at the merge base with `origin/main` differs
from it outside its Status section or is removed. Without `origin/main` the last check is skipped,
and without adr-tools the index check, each with a note.

## Tests of CΔ code

Every package of CΔ code in the repository, `lib/std` and the official packages of `packages/`, has
unit tests of its own: `[Test]` methods beside the code they test, in the same file
([../language/modules-build.md](../language/modules-build.md#tests)), run by `cdc test` on the
package. A test depends on no other implementation of a contract: an interface or a C table it needs
is a substitute ([../substitutes.md](../substitutes.md)), or in the std, which that package depends
on, a small struct of the test that implements it; and a test that composes real implementations is
a conformance or end to end case. Conformance cases check the language and the compiler; they do not
stand in for the unit tests of the std. `eng/ci.sh` runs `cdc test` on every such package in the CI
level, on the host.

Every public type of `lib/std` is reached by the unit tests of the std itself: at least one
executable line inside its declaration runs under `cdc test` of `lib/std`, the conformance cases
not counted. A type is exempt only when its declaration has no member with a body, as an interface,
an enumeration or a type of fields and constants; a type with a body that no test runs is unreached,
a generic one that no test instantiates included. Code that the build conditions of
`x86_64-linux-gnu` leave out, such as the Windows-only partials, is not part of the declaration.
`eng/coverage.sh` fails and lists each type left out as `<type> (<file>:<line>)`.

## Coverage

`eng/coverage.sh` measures what the tests reach and writes one report under `artifacts/coverage/`.
Each part the report totals, the compiler and each package of CΔ code, has a floor in
`eng/coverage-floor.txt`, one `<part> <percent>` line each: the script fails when a part falls below
its floor and rewrites the floor when a part rises above it, so a commit that lowers coverage is
seen and one that raises it keeps the gain. The targets of M11 are 90% of lines for the std and the
corelib and 80% for the compiler ([../roadmap.md](../roadmap.md#m11-consolidation)). The hosted
level runs the script, and writes the short report to the summary of the run.

- The compiler: every test project runs with the code coverage collector of `dotnet test`, and
  the report generator, a local tool pinned in `.config/dotnet-tools.json`, merges the results.
- CΔ code: `cdc test` of every package of CΔ code, and the conformance cases, run in `Debug` on
  `x86_64-linux-gnu` under `kcov` (`cdc test --runner kcov ...`), which reads the line table of the
  program; since the C backend writes `#line` directives ([backend-c.md](backend-c.md)), lines are
  counted in the `.csz` sources. Only the lines of the packages count, so neither test cases nor
  generated C inflate the figure.
  The programs are linked without position independence, because `kcov` loses the whole line
  table of a position independent program in a share of the runs; each test of a package writes to
  its own output directory and one merge combines them, so the figures repeat from run to run.
  The parts of the floor are the compiler, the Std and each other package, as line percentages
  truncated to a tenth; the report goes to the summary of the hosted run.

The report gives, besides the totals, a table per module: per project of the compiler, and per
namespace of each package of CΔ code, so the least tested area is visible at a glance.

## Allocator benchmark

The allocator benchmark is the CΔ project `benchmarks/allocators/`, run by hand with `eng/bench.sh`,
never a CI job, since timings on a shared runner vary more than the difference measured. The script
builds it in release for `x86_64-linux-gnu`, `x86_64-linux-musl` and `x86_64-windows-gnu` and prints,
for each workload and allocator, the time and the peak and final memory the process holds. The
workloads are the shapes a compiler makes: many small blocks freed at the end, small blocks freed in
a different order than made, blocks that grow by `Resize`, and a mix of sizes up to the segment
limit; a further run uses several threads. `GeneralAllocator` is accepted when, on each target, the
geometric mean of its times is at most 1.2 times that of `Heap.C()` and the memory it holds after the
workloads free everything is no more than that of `Heap.C()`. The results of the run that accepts it
are recorded in the commit that says so.

## Design against the code

The documents describe the design, so they may state what is not built yet. `eng/design.sh` tells
which parts of them are not yet real, never the documents themselves:

- Structured parts are compared with the code: the signatures of the std and the corelib with their
  public API, the commands of `cdc` with what it accepts, the projection options, the annotations
  and the attributes with what the compiler reads, and each diagnostic with a conformance case that
  reports it.
- Normative tables of behaviour, such as illegal behavior, panic messages and output formats, are
  traced to tests: each row is named by a test that checks it, through its message or the anchor of
  its section, and a row no test names is not yet real.

The script lists every item that is designed and not built, with the milestone of the roadmap it
belongs to, and fails only for an item of a milestone already accepted, so a milestone is accepted
with nothing it promised left unbuilt. The milestone in progress is named at the top of the script,
and every one before it in the roadmap is accepted. An item belongs to the first section of the
roadmap that names it, such as `CD0009` or `cdc fmt`, and otherwise to the one that links the
section of the document that describes it, so a design is moved to a later milestone by naming it
in that milestone; an item no section of the roadmap names or links fails, whatever the milestone
in progress. A diagnostic whose row says it is a compiler bug has no case, since no program makes
a correct compiler report it, and a row that says it is retired is not a design.

## CI

Checks run at three levels, each a superset of the one before, so a commit costs seconds and the
full CI runs once per push:

| Level | Command | When | Runs | Budget |
|---|---|---|---|---|
| check | `eng/check.sh` | before every commit | `actionlint` over the workflows, `shellcheck` over the shell scripts for a `!` that is not a condition, since `set -e` ignores its failure, `dotnet build CDelta.slnx`, every test project but conformance, the tests of the CΔ components of `src/native` (`eng/native.sh`), and conformance in `Debug` on the host; nothing when every staged path is under `docs/` | 1 minute |
| CI | `eng/ci.sh` | before every push, by the hook `eng/hooks/pre-push` | the build; every test project but conformance; conformance once, in `Debug` and `ReleaseFast` on the host, with strict C and sanitizers on the C of the `Debug` build on the host ([testing.md](testing.md#strict-c)); end to end cases, at the same time as conformance; the reference and the decision records, `eng/docs.sh`; the design against the code, `eng/design.sh`; the CΔ components of `src/native`, `eng/native.sh`; the comparisons of the two versions of each stage, `eng/ir-compare.sh`, `eng/backend-compare.sh` and `eng/core-compare.sh`, over the IR and the files that the builds of the conformance phase leave in `CDELTA_STAGE_DUMPS`, with the builds it makes without running them for the targets and modes the comparisons add | 3 minutes |
| hosted | `.github/workflows/ci.yml` | every push to `main` and every pull request | `eng/ci.sh --full`: the CI level with conformance in all four modes, on the host and on the foreign targets a case lists through the runners above, the end to end cases' builds for foreign targets, the toolchain differential test on the host ([testing.md](testing.md#differential-tests)), and `cdelta-roslyn` published with NativeAOT before the end to end cases, which adds the `roslyn` case | |

Budgets are wall time in the distrobox `dev` on the owner's machine. A level that exceeds its budget
is a finding ([../quality-review.md](../quality-review.md#findings-while-working)), and the part
that grew is made faster or moved to a later level; no level runs a suite twice, and no case builds
the same program twice, and an object compiled from the same C, flags and compiler is taken from the
object cache. Every run of a level ends with the time of each phase and its ten slowest cases, so a
phase or a case that grows is seen before the budget is exceeded.

Conformance and end to end cases run in parallel, as many at once as the machine has processors.
Each case builds in its own temporary and intermediate directories and the driver keeps no mutable
static state, so cases share nothing but the cache of objects a run keeps in its temporary
directory, where a translation unit of the same text, flags, target and mode is compiled once, and
which is removed with the run. The compiler itself stays on one thread
([Parallelism](#parallelism)). An end to end case builds for
a target other than the host only when `CDELTA_FULL` is set. `tests/conformance/run.sh` without
options runs what `eng/ci.sh` runs, `--full` what the hosted level runs, and `--mode`, `--target`
and `--filter` narrow it.

`eng/setup-dev.sh` sets `core.hooksPath` to `eng/hooks`. The hook runs `eng/ci.sh` in `dev` and
refuses the push when it fails. `eng/ci.sh`, when it passes on a checkout with no changes to tracked
files, records the tree it tested in the git directory, and the hook skips the run when every
commit pushed has that tree. When every path that differs from the tree recorded is under `docs/`,
the hook runs `eng/docs.sh` and `eng/design.sh` instead, and records the tree when they pass. Running `eng/ci.sh` before `git push` is therefore the usual order: a
connection git opened to the remote before a run of minutes may close before the push.

"Passes in CI" in [../roadmap.md](../roadmap.md) means `eng/ci.sh --full` exits `0`. Each step only
runs the parts that exist at the current milestone. The hosted workflow runs on Ubuntu 24.04, the
image of `dev`: it installs the .NET SDK of `global.json` and the `zig` of `dev`, then runs
`eng/setup-dev.sh` and `eng/ci.sh --full`.

## Merging into main

Work reaches `main` in batches: the commits of one front, a branch of atomic Conventional Commits,
enter through `git merge --no-ff` with a one-line Conventional message that states the change for
someone who uses CΔ, such as `feat(std): GeneralAllocator and Heap.General`. The type of the merge
decides whether the release notes show it, so a batch that only touches documents, CI, builds or
tests takes `docs`, `ci`, `build` or `test`. `git log --first-parent main` reads as the list of
batches, and the atomic commits stay below each one. Until a batch reaches `origin`, its commits
may still be rewritten.

## Releases

A release is a tag `v<version>` pushed on a commit of `main`, `<version>` a semantic version;
one with a pre-release part, such as `v0.2.0-rc.1`, is a pre-release. The workflow
`.github/workflows/release.yml` runs on that tag:

1. the jobs of the hosted level on the three hosts, over the tagged commit, unless a push already
   ran them on that commit and they passed, and without the coverage measure, which `main` already
   ran; when one fails, nothing is published;
2. the packages, packed once on Linux with the version of the tag, so no version is committed and
   `Version` in `Directory.Build.props` stays `0.0.0` for development builds: `CDelta.Cli`,
   `CDelta.Sdk` and the official packages of `packages/`; `CDelta.Cli` carries `cdelta-editor`,
   published self-contained by `eng/publish-editor.sh`, in the `editor` directory beside `cdc`;

   `CDelta.Cli` and `CDelta.Sdk` carry `libclang` for the four hosts, because a `Release` build
   references the four; any other build references only the one of the machine that builds it
   (`CDeltaHostOnly`), so local and CI packages are smaller and serve that host alone;
3. the end to end case `release`, which installs the tool from those packages, checks that
   `cdelta-editor` is there self-contained beside `cdc` with the corelib documentation, that
   `cdc lsp` of the installed tool answers a completion request through it, and builds and runs a
   project made by `cdc init` with them; the editor checks run when `CDELTA_PACKAGES` names the
   packages, as the workflow does, and in the hosted level, where `eng/ci.sh --full` publishes the
   editor before the build and packs `CDelta.Cli` with it; the CI level, whose packages carry no
   editor, skips them;
4. the release notes, written by `git-cliff` with `cliff.toml` from the merge commits of `main`
   since the previous tag: `feat` under Added, `perf` and breaking changes under Changed, `fix`
   under Fixed, and every other type left out;
5. a GitHub release of the tag with the packages, their provenance attestation and the notes,
   marked a pre-release when the version has a pre-release part.

The packages are not pushed to any NuGet feed. The workflow also runs by hand with a `dry-run`
input, which does every step but the last and keeps the packages and notes as artifacts of the
run; a change to it is tried that way on a branch that is deleted afterwards, never by pushing a
tag. After M10 the release also carries the archive of `cdc` per host
([driver-toolchain-sdk.md](driver-toolchain-sdk.md)), built on each host's runner.

