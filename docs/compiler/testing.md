# Testing

## Principles

- Every rule in the language documents has at least one test that accepts a correct program and,
  for a restriction, one that rejects a wrong one with the exact diagnostic code.
- Tests compare behavior, not internal shapes, except at the IR and C boundaries where golden
  files are the contract.
- A generated C file that does not compile is a test failure even if no test looked at it.
- Expectations live in files next to the test input, never in comments of the input.

## Layers

| Layer | Project | What |
|---|---|---|
| Unit | `tests/CDelta.Ir.Tests` | builder, verifier, printer and parser round trip |
| Unit | `tests/CDelta.Core.Tests` | each pass on IR written in the text format; the interpreter |
| Unit | `tests/CDelta.Frontend.CSharp.Tests` | lowering of each construct to IR, golden |
| Unit | `tests/CDelta.Frontend.CSharp.Rules.Tests` | each subset rule, accepted and rejected sources |
| Unit | `tests/CDelta.Frontend.C.Tests` | headers to IR declarations and stubs, golden |
| Unit | `tests/CDelta.Backend.C.Tests` | IR to C, golden, and compiled |
| Unit | `tests/CDelta.Driver.Tests` | project loading, option mapping, toolchain discovery with fakes |
| Conformance | `tests/conformance` | the language, end to end |
| End to end | `tests/e2e` | real programs and real C libraries |
| Std | `lib/std` | the std's own `[Test]` functions, run by `cdc test` |

Unit tests use xunit until their component becomes CΔ in M10, and `[Test]` methods in the files
they test after. Golden files are updated with `CDELTA_UPDATE_GOLDEN=1` and reviewed in the
diff like code.

## Conformance suite

```
tests/conformance/
  errors/
    try-propagates.csz
    try-propagates.stdout
    try-incompatible-set.csz
    try-incompatible-set.diagnostics
  ...
```

| Sidecar | Meaning |
|---|---|
| `.stdout` | the program builds, runs, and prints exactly this |
| `.exitcode` | the expected exit code, `0` when absent |
| `.diagnostics` | the build fails with exactly these `path(line,col): code` lines |
| `.panic` | the program panics: the first line of standard error is `panic: ` followed by this file's content, and the exit status is not `0` (safe modes only) |
| `.modes` | the build modes to run in, all four when absent; the CI level runs only the `Debug` and `ReleaseFast` among them ([engineering.md](engineering.md#ci)) |
| `.targets` | the targets to run on, the host when absent; `native` names the host's own target, so a case listing it runs on every host CI validates |

The runner is an xunit theory over the directory, one case per file and mode. Directories mirror
the language documents (`types`, `errors`, `memory`, `generics`, `comptime`, `interop`, `subset`).
The cases of one run share one comptime cache, whose key holds everything a result depends on
([architecture.md](architecture.md#caching)); every other cache stays per case.

## Differential tests

- **Comptime against run time.** For every conformance program marked `.differential`, its
  functions are evaluated both by the interpreter and by the compiled program, and the results
  must be byte-identical. This keeps the interpreter honest about target semantics.
- **Modes.** Programs with no illegal behavior must print the same in all four modes.
- **Toolchains.** Tier 1 targets build the conformance suite with `zig cc`, Clang and GCC; outputs
  must be identical.

## Strict C

CI checks the C that each conformance case generated in its `Debug` build on the host, never a
second build of it, with `-std=c11 -O0 -g -Wall -Wextra -Werror -pedantic` (extensions allowed only
behind feature tests): GCC checks it with `-fsyntax-only`, and Clang builds it with
`-fsanitize=address,undefined,function -fno-sanitize-recover=all` and runs it. Clang's sanitizers
cover GCC's and add calls through a function pointer of another type, so one sanitized build is
enough. A warning, or a sanitizer report on a program without illegal behavior, is a backend bug.

## Layouts

`tests/CDelta.Core.Tests` computes layouts for a catalog of structs (alignment, padding, packing,
explicit offsets, bit-fields) for every tier 1 and 2 target and compares them with clang's answers
for equivalent C structs, generated on the fly. The static assertions in generated C repeat the
check on every real build. A test of the C frontend compares every record layout, offset, enum value
and constant it reads with the C compiler.

## End to end

| Case | Proves |
|---|---|
| `hello` | the smallest program on every tier 1 target |
| `freestanding` | a program with no libc, built for `x86_64-freestanding-none`, linked with a custom start |
| `export-lib` | a CΔ static and shared library used by a C program through the generated header |
| `zlib`, `sqlite` | importing real headers, linking real libraries, round trips of data |
| `vulkan-headers` | importing a large header (types, enums, function pointers) without running it |
| `intrinsics-headers` | importing a header that includes the compiler's intrinsic headers, for Linux and Windows |
| `projection-probe`, `zlib-projection`, `sqlite-projection`, `vulkan-headers-projection` | the CΔ projection of each library, by its program and its committed surface ([Projection suites](#projection-suites)) |
| `<suite>-projection-csharp`, `<suite>-projection-zig` | the C# and Zig projections of the same library, `<suite>` being `probe`, `zlib`, `sqlite` or `vulkan` ([Projection suites](#projection-suites)) |
| `cross` | building `hello` for every tier 1 and 2 target from one host |
| `sdk` | `dotnet build`, `dotnet run`, `dotnet test`, a Release build, a rejected source and a design-time build on a sample project |
| `sdk-tool` | the .NET tool `CDelta.Cli` installed from the local feed builds a file |
| `sdk-pack` | `dotnet pack` and a consumer of the packages, through `PackageReference` and through a `ProjectReference` packed as a dependency |
| `sdk-embed` | a package carries the files its sources embed |
| `sdk-rejected` | a package that is not CΔ and an item outside the project directory are `CD0001` |
| `content-files` | content items copied next to an executable, from a project reference, into a library's `share/`, in a `cdc publish` archive, with a conflict as `CD0001` and the copy rules of `PreserveNewest` and `Always` |
| `sdk-content` | a NuGet package's `contentFiles` with `copyToOutput` copied next to the output |
| `sdk-defines` | the conditional symbols of a target through MSBuild |
| `roslyn` | a C program opens a session of `cdelta-roslyn` on each conformance source, changes a document, and compares the diagnostics and the IR with the managed frontend's; hosted level only |
| `ide` | a design-time build produces the import stubs and the hooks' sources, and `cdc lsp` publishes the CΔ diagnostics of a source with errors and updates them after an edit |

Each case proves one thing, in its own directories, and takes at most 30 s in `dev`; a case that
grows past that is split by what it proves, never extended with another feature, since the run of
the cases lasts as long as its longest case.

The C libraries come from the system or from the cases' own `native/` directories.

### Projection suites

`tests/e2e/projection-probe` is a small C library, built by the test from its `native/` directory,
whose header holds a case of every form of [projection.md](projection.md#forms), with its `.ann`,
its `.projection` files and a CΔ program over its projection, as the CΔ suites of zlib, sqlite and
Vulkan have. A CΔ suite passes when its program builds and passes its checks and
`cdc project --check` passes.

Each library also has a C# suite, `<suite>-projection-csharp`, and a Zig suite,
`<suite>-projection-zig`, over the same annotations and options: they run `cdc project --lang` on
the project of the CΔ suite, whose directory also holds the `<Namespace>.csharp.projection` and
`<Namespace>.zig.projection` files, into a directory of the test, then build the shim when there is
one. The C# suite is a program that `dotnet run` builds with the files and that asserts the results
of its calls; the Zig suite is a file of tests that `zig test` runs with them. Each suite also runs
`cdc project --lang` with `--check` and `--target x86_64-windows-gnu` over the files it wrote for
`x86_64-linux-gnu`, so the files of Linux and Windows are the same. The Vulkan suites run nothing
that needs a device: their checks call the loader alone, for the instance version and the
enumeration of instance extensions.

## Commands

```bash
eng/check.sh
eng/ci.sh
dotnet build CDelta.slnx
dotnet test CDelta.slnx
tests/conformance/run.sh [--mode Debug] [--filter errors/]
tests/e2e/run.sh
```

All run in the distrobox `dev`.
