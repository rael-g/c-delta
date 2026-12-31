# Driver, toolchain and SDK

## `cdc`

`cdc` is the compiler command. Every other entry point (MSBuild, the IDE, tests) runs it.

| Command | Does |
|---|---|
| `cdc build [project.csproj or files.csz]` | build the output |
| `cdc run [project or file] [-- args]` | build and run an executable |
| `cdc test [project] [--filter text] [--target t] [--runner command] [--list] [--json] [--report junit file]` | build and run the tests ([../language/modules-build.md](../language/modules-build.md#tests)); `--runner` starts each test executable through `command`, in place of the `TestRunner`, also on the host |
| `cdc symbolize [report] --output dir` | resolve the stack blocks of a saved panic report, read from the file or standard input, with the `.symbols` file and debug information of the build in `dir` ([backend-c.md](backend-c.md#frames)) |
| `cdc generate [project]` | run the [compilation hooks](../language/comptime.md#compilation-hooks) of the project and write their sources to `obj/cdelta/generated/`; the SDK runs it in design-time builds |
| `cdc project [project] --surface \| --check` | write the surface of every projected import of the project to its `<Namespace>.surface`, or fail when the surface the build projects differs ([../language/c-interop.md](../language/c-interop.md#projection)) |
| `cdc project [project] --lang csharp or zig --out dir [--target t] [--check]` | write the C# or Zig projection of every import of the project that has `Project` set into `dir`, for `--target`, `native` by default, or with `--check` write nothing and fail when `dir` differs ([projection.md](projection.md#other-languages)) |
| `cdc lsp` | serve the diagnostics of CΔ to an editor over the Language Server Protocol on standard input and output, [below](#ide) |
| `cdc dap` | serve a debugging session to an editor over the Debug Adapter Protocol on standard input and output: build in Debug, start the native debugger's adapter and relay it, [below](#ide) |
| `cdc cimport [project]` | generate the import stubs only; the SDK runs it before every compile, including the IDE's design-time builds |
| `cdc refasm [project] [-o file]` | write the Roslyn reference assembly of a package, for packing; by default `obj/cdelta/ref/<PackageName>.dll` |
| `cdc host [project]` | build the [host references](../language/modules-build.md#host-references) of the project for the host in `ReleaseFast` and write `obj/cdelta/host-tools.proj`, whose `HostTool` items the SDK reads |
| `cdc ir [project] --stage lowered or instantiated or final` | print the IR |
| `cdc cache [clean]` | print one line per cache, `<user or project> <cache>: <size>`, with `(kept)` after fetched sources, or empty every cache but fetched sources and print them again; the project caches are those of the project file in the current directory, wherever D320 puts them (D319) |
| `cdc fmt [paths] [--check]` | format the `.csz` files of the paths, and the `.cs` files still accepted, the current directory by default, with the formatter of `cdelta-editor` under the `.editorconfig` of each file, the text `cdc lsp` formats a whole document to; print each file it changes, or with `--check` change none and exit `1` when any would change |
| `cdc fix --edition <n> [project]` | move a package to edition `n`, applying the code fixes of every rule that changed, and set `CDeltaEdition` |
| `cdc init [--lib] [--from file.csz]` | create a project; with `--from`, one whose project file holds the directives of a [file-based program](#file-based-programs), which are removed from the file |
| `cdc targets` | list supported targets and their tiers |
| `cdc toolchain [--target t] [--json] [--cmake]` | show the C toolchain chosen for a target and its paths; `--json` prints them for tools such as a dependency provider, `--cmake` writes a CMake toolchain file for the target and prints its path ([below](#toolchain-files)) |
| `cdc <file.csz> [args]` | `cdc run <file.csz> -- [args]`, so that `#!/usr/bin/env cdc` runs a file |
| `cdc cmake` | print the directory of the CMake package `CDelta`, [below](#cmake-projects) |
| `cdc version` | compiler, corelib, Roslyn, libclang and toolchain versions |
| `cdc toolchain install <target>` | install the pinned toolchain pack for a target ([below](#toolchain-packs)) |
| `cdc add <dependency> [--project p or --file f.csz] [--linkage l] [--name n]` | add a dependency to the project, [below](#adding-dependencies) |
| `cdc remove <name or path> [--project p or --file f.csz]` | remove the items `cdc add` would have written for it |
| `cdc deps [project]` | print the resolved dependency graph: each dependency, where it comes from, its linkage, and the reference that decided it ([../language/modules-build.md](../language/modules-build.md#resolution)) |
| `cdc recipe <name>` | write a draft recipe for the C library of the `SourceReference` item `name` to `recipes/<name>.props` and point its `Recipe` at it |
| `cdc publish [project] --target t [-o dir]` | build in the project's release mode and write an archive of the output, [below](#publishing) |

`cdc version` prints one line per component, its name, a space and its version, in the order
`cdc`, `corelib`, `roslyn`, `libclang`, `toolchain`. `cdc toolchain` prints `key: value` lines for
`target`, `toolchain`, `executable`, `version` and `include`; with `--json`, the object
`{target, toolchain, executable, version, includeDirectories}`.

Common options: `--target`, `--mode`, `-o`, `--emit-c`, `--dump-ir <stage>`, `--toolchain`,
`--option name=value`, `-p:name=value`, `--verbose`, `--time`, `--color`, `--dep-file <path>`.

`--dep-file` writes, after a build that succeeds, a dependency file in the format of make: the
outputs, a `:`, and every file the build read, the project files, sources, embedded files,
`CDeltaInput` files, headers and C sources of every package, escaped as make escapes them, so a
build system that runs `cdc` as a step reruns it when one of them changes.

`--time` writes to standard error, after the build, one line per stage, `time: <stage> <n> ms`,
then `time: total <n> ms`, in this order: `load`, `toolchain`, `imports` (scanning, reading C and
the stubs), `bind` (with the subset checker), `hooks`, `core` (with the lowering it asks for),
`generate`, `compile`, `link`. A stage summed over packages or files is one line; a stage the build
skipped or answered from a cache still has its line, so two builds compare line by line.

Given `.csz` files (`.cs` files are still accepted) instead of a project, `cdc` builds them as one
executable package with the default properties, so a single file program needs no project file. Its
package root is the directory of the first file, and its `PackageName` is derived from that file's
stem
([../language/modules-build.md](../language/modules-build.md#package-names)).

### File-based programs

A file given to `cdc` declares its build in the directives C# 14 parses in file-based programs,
at the top of the file. `cdc` parses files given on its command line with Roslyn's
`FileBasedProgram` feature; in a project the directives are Roslyn's error.

| Directive | Meaning |
|---|---|
| `#!` on the first line | nothing; `#!/usr/bin/env cdc` makes the file a script |
| `#:sdk CDelta.Sdk@<version>` | the SDK of the project the IDE and `dotnet run <file.csz>` build for the file; `cdc` reads only its name |
| `#:property <Name>=<Value>` | a property of [the project file](../language/modules-build.md#properties) |
| `#:package <Name>@<Version>` | a `PackageReference` |
| `#:project <path>` | a `ProjectReference`, relative to the file |

Any other directive, an unknown property and an `#:sdk` other than `CDelta.Sdk` are `CD0011`, and so
is a directive in any file but the first.

`cdc run` of files writes its output to `<cache>/files/<id>/` and skips the build when the
contents of the files and of the C sources they name, the options and the compiler version are
those of the last build. It uses the compiler server when one is running (D158).

| Option | Values | Default |
|---|---|---|
| `--target` | a triple of [../language/modules-build.md](../language/modules-build.md#targets), or `native` | the project's `CDeltaTarget`, else `native` |
| `--mode` | `Debug`, `ReleaseSafe`, `ReleaseFast`, `ReleaseSmall` | the project's `OptimizeMode`, else `Debug` |
| `-o` | output path | below |
| `--toolchain` | `zig`, `clang`, `gcc`, `msvc`, `tcc`, `auto` | the project's `CToolchain`, else `auto` |
| `--option name=value` | a `BuildOption` | none |
| `-p:name=value`, `--property:name=value` | a global property of the evaluation of the project, which overrides the value the project file sets, as in MSBuild; the project given on the command line only, not its dependencies | none |
| `--color` | `auto`, `always`, `never` | `auto` |

Options are written `--name value`; `-o` takes the next argument. An unknown option or a missing
value is exit code `2` with a usage line.

A `--target` that is given is also the `CDeltaTarget` property of the evaluation of every project,
the dependencies included, so a condition on it, a provider's among them, sees the target of the
build.

### Adding dependencies

| `cdc add` of | Writes |
|---|---|
| `<name>@<version>` | a `PackageReference`, through `dotnet add package` |
| a URL | a `SourceReference` with the hash of the downloaded content, named after the archive or by `--name` |
| a C, C++ or assembly file, or a glob of them | `CSource`, `CppSource` or `AsmSource` items |
| a directory with a project file | a `ProjectReference` |
| a directory with C sources | a `SourceReference` with `Path`: a vendored library |
| a directory with headers only | a `CIncludeDir` |
| `--system <name>` | a `NativeLibrary` with `PkgConfig`, once `pkg-config` finds it; `CD0001` otherwise |

A URL whose name, given or taken from the archive, is that of a `SourceReference` of the project
file replaces that item's `Url` or `Path` and its `Hash`, so `cdc add <new-url> --name <name>`
updates a dependency; its other metadata, the recipe among them, stays, and `--linkage` replaces its
`Linkage`. An item under a `Condition` is left as it is.

`--linkage` sets `Linkage`. `cdc add` and `cdc remove` edit the project file of the current
directory, or the one `--project` names; with `--file`, a [file-based
program](#file-based-programs), into which they write the `#:package` directive or the `#:property`
of the item, since a directory may hold several programs and none is the default; `--system` there
writes `NativePkgConfig`. A URL, a vendored library or `--linkage` in a file-based program is
`CD0011`, since they need a project. With neither option and no project file in the directory, or
two, it is `CD0001`.

`cdc recipe` lists the C sources of the content as `CSource` items, the directories holding
headers as `CIncludeDir` items, and the templates (`*.h.in`, `*.h.cmake`) as `CConfigHeader`
items with every name of the template and no values, so the draft builds only once `CD0012` has
been answered for each.

### The dependency graph

`cdc deps` prints one line per dependency of the project, direct or transitive, in ordinal order of
the name, with five fields separated by a tab: the name, the version (a package's version, or the
first twelve hexadecimal digits of the content hash of a `SourceReference`, or `-`), the kind
(`package`, `project`, `source`, `native`, `host` or `std`), the
[linkage](../language/modules-build.md#linkage), and the reference that decided it, written `path(line)`: the item, nearest the root, whose version,
hash or linkage the [resolution](../language/modules-build.md#resolution) kept. A dependency that
NuGet unified names the `PackageReference` nearest the root that asked for it. `--json` prints an
array of objects `{name, version, kind, linkage, decidedBy: {path, line}, via}`, where `via` lists
the names from the root to the dependency. `cdc deps` with no project in the directory, or two,
is `CD0001`, as for `cdc add`. The lines of kind `project` are what `dotnet list reference` prints.

### Test projects

`cdc new test [-n name] [-o dir] [--project p]` writes a [test
project](../language/modules-build.md#tests): a project file with `IsTestProject` set, named after
`-n` or the directory, a `ProjectReference` to `p` when given, and `Tests.csz` with one test that
passes, so `cdc test` of the new project prints one `ok` line at once. `-o` names the directory,
the current one by default; a directory that already holds a project file is `CD0001`.

### Publishing

`cdc publish` builds with the `OptimizeMode` the project evaluates with `Configuration=Release`,
`ReleaseSafe` unless it says otherwise, and writes `<PackageName>-<Version>-<target>.tar.gz`, or
`.zip` for a Windows target, into `bin/Release/<target>/`, or into the directory `-o` names. The
archive holds one directory of the same name, with:

| Path | Contents |
|---|---|
| the output | the executable, or the prefix of a library output, with the shared libraries copied next to it |
| `licenses/<PackageName>/` | for every package whose code or C the output carries, the root package's included: the files at its root named `LICENSE*`, `COPYING*` or `NOTICE*` |

The binaries in the archive are stripped of their debug information. Next to the archive, not in it,
are `<PackageName>.symbols` and the output as built, with its debug information, under its own name,
and its `.dSYM` on macOS, so a report sent back is resolved with `cdc symbolize --output` on that
directory from what the publisher kept. A package linked as `System` is the system's to license, and
has no entry.

### Several projects

`cdc build`, `cdc test`, `cdc publish` and `cdc clean` take a solution, `.slnx` or `.sln`, or
several projects, and act on each project of it, as `dotnet` does. A solution names its projects
by the `.csproj` files it lists, folders included; the entries of other kinds are ignored. A
project named twice is acted on once.

- Restore and resolution happen once for the whole set, so a source reference is fetched once and
  two projects that reach one package agree on its version, by the rules of
  [Resolution](../language/modules-build.md#resolution) applied from every root: the distance of
  a reference is the least distance from any project of the set, and two at that distance that
  disagree are `CD0001`. Such a conflict fails the whole set before anything is built. A project
  that cannot be resolved alone fails alone, and the rest of the set is resolved without it.
- Host tools are built first, once each however many projects reference them, then the projects.
  A project is built after the projects of the set that it references, and projects that do not
  depend on each other run in parallel, up to the number of processors. Projects that write one
  `CDeltaPrefix` run one after another.
- A failed project does not stop the projects that do not depend on it. A project that depends
  on a failed one is not built, and a line says so. The exit code is the greatest of the codes of
  the projects, as if each had been run alone: 0 when all succeeded.
- `-p:` properties, `--target`, `--mode` and the other options apply to every project. The output
  of each project is what it is for a project alone, printed as a whole when that project ends,
  so parallel projects do not interleave. `--verbose` also prints a line when each project starts
  and when it ends.
- `cdc test` runs the tests of every project of the set, and `--report` and `-o` are refused for
  more than one project, since every project would write the same file.
- `cdc clean` removes the caches of each project, then runs `dotnet clean` on the solution, or on
  each project named.

### Outputs and intermediate files

| Build of | Output | Intermediate files |
|---|---|---|
| a project | `bin/<Configuration>/<Target>/<PackageName>[.exe]` under the project directory, or `<ArtifactsPath>/bin/<project>/<configuration>_<target>/` with `UseArtifactsOutput` | `obj/cdelta/` under the project directory, or `<ArtifactsPath>/obj/<project>/cdelta/` with `UseArtifactsOutput` |
| a project with `CDeltaPrefix` | `<CDeltaPrefix>/bin/<PackageName>[.exe]` for an executable; a library as below, with the prefix being `CDeltaPrefix` | `obj/cdelta/` as for a project |
| files, by `cdc build` | `<stem of the first file>[.exe]` in the current directory | `<cache>/files/<id>/` |
| files, by `cdc run` | `<cache>/files/<id>/<stem of the first file>[.exe]` | `<cache>/files/<id>/` |

- `<Configuration>` is `Debug` for the `Debug` mode and `Release` for the others. `<Target>` is the
  resolved triple, also when the project says `native`.
- `<cache>` is the project's `CDeltaCacheDir` when set, else `$CDELTA_CACHE_DIR`, else
  `$XDG_CACHE_HOME/cdelta`, else `~/.cache/cdelta`; on Windows `%LOCALAPPDATA%\cdelta` (D320).
  Packages restored by NuGet go where `RestorePackagesPath` says. A tree that sets
  `UseArtifactsOutput`, `ArtifactsPath`, `RestorePackagesPath` and `CDeltaCacheDir` in its
  `Directory.Build.props` keeps everything `cdc` writes for it under one directory. A relative
  `ArtifactsPath` or `CDeltaCacheDir` is relative to the project directory, as in MSBuild, so a
  shared `Directory.Build.props` writes them from `$(MSBuildThisFileDirectory)`. The caches of a
  dependency live under the intermediate directory of the project that builds it, and its own
  `CDeltaCacheDir` is not read.
  `<id>` is the first 16 hex digits of the SHA-256 of the sorted full paths of the files.
  `<cache>/comptime/` holds the comptime results of [architecture.md](architecture.md#caching).
- A library output is a prefix, laid out as an installed C library:

  | Path | Contents |
  |---|---|
  | `include/<PackageName>.h` | the export header |
  | `include/**` | the `CHeader` items |
  | `lib/lib<PackageName>.a` | a static library of position independent code, so it links into an executable or a shared library (D357); `lib/<PackageName>.lib` on `msvc` |
  | `lib/lib<PackageName>.so.<Version>` | a shared library on Linux, with soname `lib<PackageName>.so.<Major>` and the links `lib<PackageName>.so.<Major>` and `lib<PackageName>.so`; with `Soname` set, a file of that name and no links |
  | `lib/lib<PackageName>.<Major>.dylib` | a shared library on macOS, with install name `@rpath/lib<PackageName>.<Major>.dylib` and the link `lib<PackageName>.dylib` |
  | `bin/<PackageName>.dll` | a shared library on Windows, with its import library `lib/<PackageName>.lib` (`lib/lib<PackageName>.dll.a` on `gnu`) |
  | `lib/cmake/<PackageName>/<PackageName>Config.cmake`, `<PackageName>ConfigVersion.cmake` | the CMake package |
  | `lib/pkgconfig/<PackageName>.pc` | the `pkg-config` file |

  `CMAKE_PREFIX_PATH` set to the output directory, or `PKG_CONFIG_PATH` set to its
  `lib/pkgconfig`, finds the library with no other configuration.
- `<PackageName>Config.cmake` defines the imported target `<PackageName>::<PackageName>`, with
  every path relative to the file, so the prefix can move. Its location, include directory and,
  for a static library, `INTERFACE_LINK_LIBRARIES`: the `NativeLibrary` items, those with
  `PkgConfig` through `find_dependency(PkgConfig)` and `pkg_check_modules(IMPORTED_TARGET)`, and
  the C++ library of the toolchain when the package has `CppSource` items.
  `<PackageName>ConfigVersion.cmake` accepts the same major version (`SameMajorVersion`).
- `<PackageName>.pc` computes `prefix` from `${pcfiledir}`, gives `Version`,
  `Cflags: -I${includedir}` and `Libs: -L${libdir} -l<PackageName>`; `Requires.private` lists the
  `PkgConfig` names of the `NativeLibrary` items, and `Libs.private` the other `NativeLibrary`
  items and the C++ library of the toolchain when the package has `CppSource` items.
- Inside the intermediate directory: `<PackageName>.c`, `<PackageName>.libc.c`, `<PackageName>.h`, `ir/` for
  `--dump-ir`, `imports/` for import stubs, `objects/` for object files.
- With `CDeltaPrefix` ([../language/modules-build.md](../language/modules-build.md#prefixes)) every
  output has this layout: an executable in `bin/`, content in `share/<PackageName>/`, and the shared
  libraries of its dependencies in `lib/` (`bin/` on Windows). An executable gets the run-time
  search path `$ORIGIN/../lib` (`@loader_path/../lib` on macOS) and a shared library `$ORIGIN`
  (`@loader_path`).
- Shared libraries of dependencies are copied next to the output by the rule of
  [../language/modules-build.md](../language/modules-build.md#linkage).
- `cdc run` runs the output with the arguments after `--` and exits with its exit code.

Exit codes: `0` success, `1` compile errors, `2` invalid invocation, `3` internal error.

`cdc init` creates, in the current directory, `<directory>.csproj` with `Sdk="CDelta.Sdk/<version>"`
of the running `cdc`, `OutputType` `Exe` (or `Library` with `--lib`), `Program.csz` with an empty
`static void Main()` (or `Library.csz` with an empty `public static class` named after the package),
and a `.gitignore` of `bin/` and `obj/`. A file of these that already exists is `CD0001` and nothing
is written. The class name is the `PackageName` derived from the directory ([../language/modules-
build.md](../language/modules-build.md#package-names)) split at `.`, `-` and `_`, with the first
letter of each part uppercased and the parts joined, so `my-lib` gives `MyLib`.

Diagnostics are printed as `path(line,col): error CD1001: message`, the format MSBuild and every
C# IDE parse.

## The driver

`CDelta.Driver` owns the pipeline of [architecture.md](architecture.md#the-pipeline).

- **Project model.** A `BuildPlan` is built from a `.csproj` read by `cdc` itself
  ([../language/modules-build.md](../language/modules-build.md#the-project-file)), from the
  evaluation MSBuild hands it through `dotnet build` ([below](#running-cdc)), or from the command
  line for single files. Package references are resolved by `cdc`, or from
  `project.assets.json` when restore wrote it ([below](#package-format)).
- **Packages.** Each package in the plan has its sources, C items, properties and references. The
  plan is ordered topologically; a cycle is `CD0001`.
- **Options.** A single immutable `CompilerOptions` record built from the plan is the only
  configuration any stage reads.

## C toolchain

`CDelta.Toolchain` hides which C compiler is used behind one interface: compile a C file, link
objects into an executable or shared library, archive a static library, and report the system
include directories for a target.

| Provider | Found by | Targets |
|---|---|---|
| `zig` | `CDELTA_ZIG`, then `zig` on `PATH` | every supported target, with its C library, from any host |
| `clang` | `CDELTA_CLANG`, then `clang` on `PATH` | the host, and other targets when a sysroot is given |
| `gcc` | `CDELTA_GCC`, then `gcc` on `PATH` | the host |
| `msvc` | `vswhere` on Windows | `*-windows-msvc` |
| `tcc` | `CDELTA_TCC`, then `tcc` on `PATH` | the host, `x86_64-linux-gnu` and `x86_64-linux-musl`; the `Debug` mode only |

`CToolchain=auto` chooses by target (D108):

| Target | Order |
|---|---|
| the host, Linux on `x86_64`, `Debug` mode | `tcc`, `clang`, `gcc`, `zig` |
| the host, Linux, otherwise | `clang`, `gcc`, `zig` |
| the host, macOS | `clang`, `zig` |
| the host, `*-windows-msvc` | `msvc`, `clang`, `zig` |
| the host, `*-windows-gnu` | `clang`, `zig` |
| any other target | `zig`, then `clang` with a sysroot given by `CDELTA_SYSROOT_<TARGET>` (the triple in upper case with `_` for `-`: `CDELTA_SYSROOT_AARCH64_LINUX_GNU`), then an installed toolchain pack |

The first one found that supports the target is used. A user who builds for the host needs no
toolchain beyond the platform's own; `zig cc` is the provider of cross compilation, because it
carries the C libraries of every target in one download, but for `*-windows-msvc`, whose C
library is the Windows SDK it does not carry. A target whose C library the toolchain found lacks is
`CD0002`, not a compiler bug. Only the `zig` provider knows about Zig.

`tcc` exists for the edit, build and run loop (D108): it compiles C an order of magnitude faster
than the others and optimizes nothing, so it serves `Debug` builds only and `--toolchain tcc` with
another mode is `CD0002`. It receives `-std=c11 -g`, with `-c` for objects; the other options of
[backend-c.md](backend-c.md#c-compiler-flags) do not exist in it and change nothing it does. Its
system include directories are read from `tcc -vv`. The object cache is keyed by the toolchain as
well as by the C, so switching modes never links objects of two compilers.

### Toolchain packs

`cdc toolchain install <target>` downloads the toolchain best suited to a target from a list
pinned in the compiler, each entry a URL and a SHA-256, into the user's cache, and verifies it:
`zig` where it covers the target, `wasi-sdk` for `wasm32-wasi-musl`, the Arm GNU toolchain for the
embedded Arm targets. When `auto` finds nothing for a target, `CD0002` names the command to run.
Nothing is downloaded without that command.

- System include directories are read from the compiler itself (`-E -v` on an empty input) and
  given to libclang, so imports see the same headers the C compiler uses, except its builtin
  headers, which belong to that compiler's version: imports read those of the libclang `cdc`
  loads, and the compiler's builtin directory comes after every other
  ([frontend-c.md](frontend-c.md#the-translation-unit)). That directory is asked of the compiler:
  `lib_dir` of `zig env` followed by `include`, `-print-resource-dir` followed by `include` for
  clang, `-print-file-name=include` and `-print-file-name=include-fixed` for gcc, the `install`
  line of `-print-search-dirs` followed by `include` for tcc (D355).
- Each provider has a minimum version, checked when it is selected (`CD0002`); the versions are
  in [engineering.md](engineering.md#environment).
- Command lines are shown with `--verbose`; a failing C compilation of generated C is `CD0003`
  (always a compiler bug), of a user C source `CD0004`, a failing link `CD0005`.

### Toolchain files

`cdc toolchain --target t --cmake` writes a CMake toolchain file for the target and prints its
path, so CMake compiles with the C compiler `cdc` uses and the libraries it builds link with the
output. The file depends only on the toolchain, its version and the target, so it lives in
`<cache>/toolchains/<id>/`, `<id>` being the first 16 hexadecimal digits of the SHA-256 of the
three, and a path written once names the same file whenever it is written again. Like every entry
of the user's cache it is deleted after 30 days unread (D319); a provider writes it on each build,
and a CMake build directory configured by hand runs `cdc toolchain --cmake` again to have it back.
It sets:

| Variable | Value |
|---|---|
| `CMAKE_SYSTEM_NAME`, `CMAKE_SYSTEM_PROCESSOR` | from the target: `Linux`, `Windows`, `Darwin`, or `Generic` for one with no OS |
| `CMAKE_C_COMPILER`, `CMAKE_CXX_COMPILER`, `CMAKE_ASM_COMPILER`, `CMAKE_AR`, `CMAKE_RANLIB` | the toolchain's programs; for `zig`, scripts written beside the file that run `zig cc`, `zig c++`, `zig ar` and `zig ranlib` with the target, since CMake takes one program per variable |
| `CMAKE_C_COMPILER_TARGET`, `CMAKE_CXX_COMPILER_TARGET` | the target as the toolchain spells it, for `clang` |
| `CMAKE_SYSROOT` | the sysroot of the target, when the toolchain uses one |
| `CMAKE_FIND_ROOT_PATH_MODE_LIBRARY`, `_INCLUDE`, `_PACKAGE` | `ONLY`, and `_PROGRAM` `NEVER`, so a cross build finds no library of the host |
| `CMAKE_TRY_COMPILE_TARGET_TYPE` | `STATIC_LIBRARY` for a target with no OS |

The mode is not in the file: it is CMake's build type, by the table of
[CMake projects](#cmake-projects) read backwards. `--json` gives the path as `cmakeToolchainFile`
once the file is written.

### Providers

`CDelta.Vcpkg` and `CDelta.CMake` are the
[dependency providers](../language/modules-build.md#dependency-providers) shipped beside `cdc`.
Each fetches its own tool, at a version and SHA-256 fixed in the provider's
release, into `<cache>/tools/`, so a build never uses a tool of the system and two machines use the
same one. A tool is installed beside its place and moved there whole, so builds that run at the same
time may share a cache.

- `CDelta.Vcpkg` reads the `vcpkg.json` beside the project, or `VcpkgPackage` items with their
  `Features`, and installs them into `obj/cdelta/vcpkg/<target>/` with a triplet it writes:
  `VCPKG_TARGET_ARCHITECTURE` and `VCPKG_CMAKE_SYSTEM_NAME` from the target,
  `VCPKG_CHAINLOAD_TOOLCHAIN_FILE` the file of `cdc toolchain --cmake`, `VCPKG_LIBRARY_LINKAGE`
  `static`, or `dynamic` for a package referenced with the `Dynamic` linkage, and
  `VCPKG_BUILD_TYPE` `release` except in the `Debug` mode. The host triplet is written the same way
  for the host, so a port's tools run during its build. Its binary cache is `<cache>/vcpkg/`, and
  the registry is pinned by the `builtin-baseline` of `vcpkg.json`, or by the provider's own when
  there is none. It adds the installed prefix as `CIncludeDir`, `NativeLibraryDir` and
  `PkgConfigPath` items.
  - The dependencies are those of the `vcpkg.json` beside the project, or, without one, of the
    `VcpkgPackage` items, `Include` the port and `Features` its features separated by `;`, from
    which the provider writes a manifest. With a `vcpkg.json`, an item only sets the `Linkage` of a
    port, and one with `Features` is `CD0001`. A project with neither is left alone.
  - `Linkage="Dynamic"` on a `VcpkgPackage` builds that port as a shared library, not the ports it
    depends on, and `CDeltaVcpkgLinkage` set to `Dynamic` builds every port so. The `NativeLibrary`
    that names the library says `Dynamic` too.
  - The tool is the executable the provider's release pins: `build/CDelta.Vcpkg.props` holds its
    URL and SHA-256 for each host, and the registry and its commit. It is downloaded once into
    `<cache>/tools/vcpkg-<h>/`, `<h>` the first 16 digits of its SHA-256; one whose SHA-256 differs
    is `CD0010`, and nothing of it is kept. `CDeltaVcpkgUrl` and `CDeltaVcpkgSha256` together
    replace the pin, one without the other is `CD0001`, and `CDeltaVcpkgHost` picks the entry of
    another host, by default `CDeltaCMakeHost`.
  - vcpkg builds with the CMake that `CDelta.CMake` pins, so the provider depends on that package
    and takes its `CDeltaCMakeUrl` override. It is run with `VCPKG_FORCE_SYSTEM_BINARIES` and that
    CMake and the Ninja it pins first on the `PATH`, so it downloads no tool of its own and uses no
    CMake or Ninja of the system. `git` and `pkg-config` are taken from the `PATH`.
  - The ports and scripts are those of `CDeltaVcpkgRegistry` at `CDeltaVcpkgCommit`, cloned with
    `git` once into `<cache>/vcpkg/registry/`, and a `builtin-baseline` of `vcpkg.json` is fetched
    there. `CDeltaVcpkgRoot` names a vcpkg root to use as it is, instead of the clone, for a mirror
    or an offline build. `CDeltaVcpkgOverlayPorts` lists directories of overlay ports, separated by
    `;`.
  - The provider takes the architectures `x86_64`, `aarch64`, `x86` and `riscv64` and the systems
    `linux`, `macos` and `windows` (`MinGW` for `gnu`); another target is `CD0001`.
  - The recipe of the items is `obj/cdelta/vcpkg/<target>/items.props`, imported through
    `obj/cdelta/vcpkg/vcpkg.props` by the `CDeltaTarget` of the evaluation, so `cdc` alone sees the
    packages installed for the target. In the `Debug` mode the
    libraries are those of the `debug/` directory of the prefix.
  - vcpkg runs on every build and does nothing when the packages are installed. Its output is in
    `obj/cdelta/vcpkg/<target>/vcpkg.log`.
- `CDelta.CMake` takes `CMakeLibrary` items: `Include` a directory of the package or the name of a
  `SourceReference`, `Targets` the CMake targets wanted, separated by `;`, and `Options` the cache
  entries passed as `-D`, separated by `;`. It configures them with the file of
  `cdc toolchain --cmake`, reads the targets through CMake's file API and writes their recipe, as
  the providers section says, so `cdc` compiles their sources; a target CMake builds with a custom
  command is built by CMake and linked as a prebuilt library. `Targets` is required, and the targets
  the wanted ones depend on are read too, so a target left out is neither configured into the
  recipe nor compiled.
  - A directory is a `SourceReference` named after it, with `Path` set, that the provider adds. A
    `SourceReference` named by `Include` keeps its own `Path`, or its `Url` and `Hash`, which the
    provider downloads with `cdc deps` before configuring. The provider sets its `Recipe`, so a
    `Recipe` of its own is replaced.
  - The tool is the CMake the provider's release pins: `build/CDelta.CMake.props` holds, for each
    host (`linux-x86_64`, `linux-aarch64`, `macos-universal`, `windows-x86_64`, `windows-arm64`),
    the URL and the SHA-256 of the official archive, and is the only file of the package that names
    them. The archive is downloaded once into `<cache>/tools/cmake-<h>/`, `<h>` the first 16
    digits of its SHA-256, and unpacked with `tar`; one whose SHA-256 differs is `CD0010`, and
    nothing of it is kept. `CDeltaCMakeUrl` and `CDeltaCMakeSha256` together replace the pin with
    an archive at a path, a `file://` URL or an `https://` URL, for a mirror or an offline build;
    one without the other is `CD0001`, and `CDeltaCMakeHost` picks the entry of another host.
  - Ninja is pinned the same way: `build/CDelta.CMake.props` holds its URL and SHA-256 for each
    host, it is unpacked by the pinned CMake into `<cache>/tools/ninja-<h>/`, one whose SHA-256
    differs is `CD0010`, and `CDeltaNinjaUrl`, `CDeltaNinjaSha256` and `CDeltaNinjaHost` replace
    the pin as the CMake properties do.
  - CMake is configured in `obj/cdelta/cmake/<target>/<name>/build/` with the generator
    `CDeltaCMakeGenerator`, else `Ninja`, the pinned one, and the build type that the mode gives
    in the table of [CMake projects](#cmake-projects) read backwards.
  - A `CMAKE_PROJECT_INCLUDE` among the `Options` is included first by the script the provider
    adds through that variable, so both take effect.
  - A static, object or interface library is read; a target of another type is `CD0001`. Its
    C, C++ and assembly sources are `CSource`, `CppSource` and `AsmSource` items with its compile
    options as `Flags`, without the options of optimization, debug information and target, which
    the build mode and the target decide. Its `PUBLIC` and `INTERFACE` include directories are
    `CIncludeDir` items and its definitions `CDefine` items, so they reach what depends on the
    library; the `PRIVATE` ones are `-I` and `-D` in the `Flags` of its own sources, so a macro the
    library defines for itself never changes how a dependent reads its headers. A target
    with a source that a custom command generates is built by `cmake --build`
    on every build, and its library is a `NativeLibraryDir` and a `NativeLibrary`, `Static` for an
    archive. A custom target the wanted ones depend on is built the same way.
  - The recipe for the target `t` is `obj/cdelta/cmake/t/<name>.props`, and
    `obj/cdelta/cmake/<name>.props`, the `Recipe` of the item, imports the one of the target the
    build is for. CMake is configured again only when a `CMakeLists.txt`, `.cmake` or `.in` file
    of the library, `Targets`, `Options`, the mode, the toolchain or the pinned tool changes;
    otherwise the build reports that the library is up to date. An option removed from `Options`
    is not kept in CMake's cache.
  - The provider does nothing during a restore.

`cdc build`, `run`, `test` and `publish` write the recipes themselves (D332). A project has targets
of its own when its project file, or the `Directory.Build.props` or `Directory.Build.targets` above
it, holds a `Target` or an `Import` other than of an SDK file, when a restored package brings
targets, or when a `PackageReference` of it is not restored yet. For each such project of the build,
its project references and host tool projects included, `cdc` runs `dotnet msbuild -restore
-t:CDeltaPrepare` with the target and the properties of the build, once per project and target, the
projects of one command after those they reference, and then evaluates the project again. A project
without targets runs no MSBuild target. `CDELTA_PREPARED` lists, separated by `;`, the project files
that are not prepared again, and `*` names all: the SDK and `cdc` set it where MSBuild already runs
those targets. A failure of the targets is `CD0001` with their output.

### Target triples per toolchain

| CΔ target | `zig cc -target` | `clang --target` |
|---|---|---|
| `x86_64-linux-gnu` | `x86_64-linux-gnu` | `x86_64-unknown-linux-gnu` |
| `x86_64-linux-musl` | `x86_64-linux-musl` | `x86_64-unknown-linux-musl` |
| `aarch64-linux-gnu` | `aarch64-linux-gnu` | `aarch64-unknown-linux-gnu` |
| `x86_64-windows-gnu` | `x86_64-windows-gnu` | `x86_64-w64-windows-gnu` |
| `x86_64-windows-msvc` | `x86_64-windows-msvc` | `x86_64-pc-windows-msvc` |
| `aarch64-macos-none` | `aarch64-macos-none` | `arm64-apple-macos` |
| `wasm32-wasi-musl` | `wasm32-wasi-musl` | `wasm32-unknown-wasi` |
| `x86_64-freestanding-none` | `x86_64-freestanding-none` | `x86_64-unknown-none-elf` |
| `thumbv6m-none-eabi` | `thumb-freestanding-eabi -mcpu=cortex_m0` | `thumbv6m-none-eabi` |
| `thumbv7em-none-eabi` | `thumb-freestanding-eabi -mcpu=cortex_m4` | `thumbv7em-none-eabi` |
| `thumbv7em-none-eabihf` | `thumb-freestanding-eabihf -mcpu=cortex_m4` | `thumbv7em-none-eabihf` |
| `riscv32imac-none-elf` | `riscv32-freestanding-none -mcpu=generic_rv32+m+a+c` | `riscv32-unknown-none-elf -march=rv32imac` |

`gcc` builds only for the host and takes no target flag. `native` resolves to the host's
architecture and OS from the .NET runtime; on Linux the ABI is `musl` when a file matching
`/lib/ld-musl-*` exists, `gnu` otherwise; on Windows `gnu`. With `zig`, `native` is passed as
`-target native`, so the program links against the host's C library, its glibc version included, as
the libraries built on the host do. The ABI of a Linux triple may name a glibc version,
`x86_64-linux-gnu.2.34`, which `zig` receives as written and which selects the same target as
`x86_64-linux-gnu` everywhere else.

### Target tiers

| Tier | Targets | Promise |
|---|---|---|
| 1 | `x86_64-linux-gnu`, `aarch64-linux-gnu`, `x86_64-windows-gnu` | built and tested by CI on every change, tests executed |
| 2 | `x86_64-linux-musl`, `aarch64-macos-none`, `x86_64-windows-msvc`, `wasm32-wasi-musl` | built by CI on every change, tests executed when a runner exists |
| 3 | `*-freestanding-none` and the embedded targets | built by CI |

### Hosts

`cdc` and the SDK run on three hosts, each with a CI runner of its OS that runs on every change
and on demand:

| Host | Native target | CI on that host |
|---|---|---|
| Linux on `x86_64` | `x86_64-linux-gnu` | the full CI, cross targets and their runners included |
| Windows on `x86_64` | `x86_64-windows-gnu` | the build of the compiler, the conformance suite and the std's tests for the native target, the `sdk` end to end case |
| macOS on `aarch64` | `aarch64-macos-none` | the same as Windows |

A target runner such as wine or an emulator executes programs for a target from the Linux host; it
does not run `cdc` on that OS, so it validates the generated program and not the host.

## Before the SDK package

Until M7 the SDK exists only as files in `sdk/CDelta.Sdk/Sdk/`. From the first step of M7 the
build also packs it, with `cdc`, the corelib and the std, into
`artifacts/packages/CDelta.Sdk.<version>.nupkg`, which the end to end cases restore through a
`nuget.config` naming that directory; the metadata for publishing comes with NuGet packaging.

A CΔ project in this repository (the std, samples, end to end cases) starts with `<Project>` and
imports `Sdk.props` and `Sdk.targets` by relative path. Before M7 these files contain the
`Sdk.props` settings below and only the `CDeltaImports` target, which runs the `cdc` built in
`artifacts/`. `dotnet build` on such a project therefore checks it with Roslyn and
produces no native output; `cdc build` produces it.

## The MSBuild SDK

`CDelta.Sdk` makes a `.csproj` a CΔ project for `dotnet build` and for every C# IDE.

### `Sdk.props`

- Imports the standard .NET SDK props, then sets `TargetFramework` to `net10.0` with
  `DisableImplicitFrameworkReferences`, `NoStdLib`, `NoCompilerStandardLib`, `ImplicitUsings`
  disabled and `Nullable` disabled, so Roslyn sees no BCL.
- References the corelib and the std reference assemblies shipped in the SDK.
- Adds the global usings file of [frontend-csharp.md](frontend-csharp.md#roslyn-compilation).
- Adds the sources in `obj/cdelta/generated/` to `Compile`, so the IDE sees what the compilation
  hooks generate. It adds no analyzer, suppressor or generator: no code of CΔ runs inside the IDE's
  C# language service (D245).
- Sets `LangVersion` from `CDeltaEdition`, `AllowUnsafeBlocks`, the promoted warnings in `WarningsAsErrors` and the
  suppressed ones in `NoWarn`.
- Sets `DefineConstants` to the build symbols of the target and mode, so the IDE evaluates `#if`
  as the build does.

### `Sdk.targets`

| Target | Hooks | Does |
|---|---|---|
| `CDeltaImports` | before `BeforeCompile`, also in design-time builds | runs `cdc cimport` for the `CDeltaTarget` with inputs and outputs for incrementality; adds the stubs to `Compile` |
| `CDeltaGenerate` | after `CDeltaImports`, in design-time builds | runs `cdc generate`, so a project opened in the IDE has its generated sources before `cdc lsp` starts |
| `CoreCompile` | replaced when not a design-time build | runs `cdc build` on the project file through `Exec`, [below](#running-cdc) |
| design-time `CoreCompile` | unchanged | the IDE still gets the Csc command line it needs for its language service |
| `Run` | `RunCommand` | points `dotnet run` at the native output |
| `VSTest` | replaced | runs `cdc test`, so `dotnet test` works |
| `Pack` | extended | packs a CΔ package, with `PackageType` `CDelta` |
| `CDeltaHostTools` | an initial target, so before every provider's targets, also in design-time builds | runs `cdc host`, reads `HostTool` from `obj/cdelta/host-tools.proj` and removes the host `ProjectReference` items from the references MSBuild builds |
| `CDeltaSources` | before restore and before `CDeltaImports`, also in design-time builds | runs `cdc deps`, which downloads the source references while it resolves the graph |
| `CDeltaPrepare` | run by `cdc` (D332) | depends on `CDeltaHostTools` and `CDeltaSources`, so every provider that hooks before them runs |

Outputs go to `bin/<Configuration>/<Target>/`, or where `UseArtifactsOutput` puts them
([above](#outputs-and-intermediate-files)). The targets that need the intermediate directory, the
imports, the generated sources and the pack directory among them, read it from the same rule.

#### Running `cdc`

Every target that runs `cdc` uses `Exec` with `IgnoreExitCode` and `ExitCode`. `Exec` turns each
diagnostic line of `cdc`, in the format above, into an MSBuild error or warning and fails the target
when it logged an error; an exit code other than `0` with no error logged, such as an internal
error, fails the target through an `Error` task that names the code. The target writes MSBuild's
evaluation of the properties and items of
[../language/modules-build.md](../language/modules-build.md#the-project-file) to
`obj/cdelta/evaluation.json` and passes it as `--evaluation`, so `cdc` reads that instead of the
project file and the command line carries only it, the project file and the options the target sets.

#### The evaluation

`evaluation.json` is an object with `format`, `1`; `project`, the full path of the project file;
`properties`, an object from each property of
[../language/modules-build.md](../language/modules-build.md#the-project-file) that has a value to
that value as a string; and `items`, an object from each item type of that document to an array of
its items in order, each an object with `include`, the full path or the value, and `metadata`, an
object of the metadata it documents. Nothing else is written, so the file changes only when what
`cdc` reads changes. `cdc` builds the same value when it reads a project file itself, and passes it
to `cdelta-roslyn`.

### Package format

A CΔ NuGet package has the NuGet package type `CDelta`, so feeds can filter CΔ packages and a
reference to a package without it is `CD0001` with a note that it is not a CΔ package, unless the
package holds only MSBuild files under `build/`, as a [dependency
provider](../language/modules-build.md#dependency-providers) does. It carries the package as its project directory, so a consumer
builds it exactly as a `ProjectReference` to that directory, and no second description of its items
exists:

| Path | Contents |
|---|---|
| `cdelta/<PackageName>.csproj` and every file under it | the project file, the files of its items and the files its sources embed, under their paths from the project directory |
| `ref/net10.0/<PackageName>.dll` | its Roslyn reference assembly, written by `cdc refasm`, which NuGet gives the consumer's IDE |
| `build/<PackageId>.props` | one item, `<CDeltaPackage Include="$(MSBuildThisFileDirectory)../cdelta/<PackageName>.csproj" />` |

`Pack` copies the project file, the files its items name and every file an `Embed` call of its
sources reads, and refuses with `CD0001` an item outside the project directory, whose path would not
survive the copy. `cdc` lists the embedded files from the constant path of every call (`CD4003`),
also in code that comptime prunes for some target, so the package holds what each target embeds and
no item repeats what the source already says; files generated into `obj/`
are generated again in the consumer's build, and a package's compilation hooks are its sources. The
package's own `PackageReference` items become the dependencies of the NuGet package. A
`ProjectReference` becomes a dependency on the package of the referenced project, whose project must
pack as a CΔ package, or it is `CD0001`: the copied project file has the `ProjectReference` replaced
by a `PackageReference` to that package id and version, with the same `Linkage`, so the package's
project file stays the one description of its references. Through MSBuild, the consumer's `cdc`
reads the `CDeltaPackage` items of MSBuild's evaluation, matches each to its `PackageReference` by
package id through `project.assets.json`, which gives its `Linkage`, and evaluates the project file
as for a `ProjectReference`. Building alone, `cdc` resolves the `PackageReference` items
itself and reads each package's `cdelta/` directory directly, with no `.props` and no
`project.assets.json`, over a subset of NuGet:

- The feeds are the `packageSources` of the `nuget.config` files NuGet finds, with `clear`; a feed
  is a v3 service index whose package base address it downloads from. Credentials, package source
  mapping and v2 feeds are not read; a project that needs them builds through MSBuild.
- A version is exact, `[1.2.3]`, or a minimum, `1.2.3`, which takes the lowest version the feeds
  have at or above it, as NuGet does; any other range and floating versions are `CD0001`.
- Dependencies resolve transitively; a package reached twice takes the version of the reference
  nearest the project, and between references at one depth the highest minimum, as NuGet does. The
  result depends only on the feeds' contents, so there is no lock file.
- Packages go to NuGet's global packages folder, `NUGET_PACKAGES` or `~/.nuget/packages`, in its
  layout, so `cdc` and `dotnet restore` share one cache. In
both cases the IDE binds against the reference assembly, and `cdc` compiles the sources, so
whole-program compilation holds across packages.

## CMake projects

`cdc cmake` prints the directory of the CMake package `CDelta` shipped with `cdc`; with
`CDelta_DIR` set to it, `find_package(CDelta)` gives a CMake project the function
`cdelta_add_library(<target> <project> [SHARED])`:

```cmake
find_package(CDelta REQUIRED)
cdelta_add_library(parser src/parser/Parser.csproj)
target_link_libraries(app PRIVATE parser)
```

- It runs `cdc build` of the project as a step of the CMake build, rerun when a file under the
  project's directory changes, into the CMake binary directory, with `LibraryKind=Shared` for
  `SHARED` and `Static` otherwise, passed as `-p:LibraryKind=`, so it wins over the project's own
  value. The command is `CDelta_CDC`, a CMake list, which defaults to
  the `cdc` of the directory that holds the package's `lib/`, else the one found on `PATH`.
- The target is the CMake project's (`CMAKE_C_COMPILER_TARGET`, else `native`), the toolchain its C
  compiler's (`MSVC` gives `msvc`, `GNU` gives `gcc`, `Clang` gives `clang`), and the mode its
  build type: `Debug` gives `Debug`, `RelWithDebInfo` gives `ReleaseSafe`, `Release` gives
  `ReleaseFast` and `MinSizeRel` gives `ReleaseSmall`. The build type is read when CMake
  configures, so a multi-configuration generator builds `Debug`.
- The library's `<PackageName>Config.cmake` is written by `cdc build`, so when it does not exist
  yet in the output, configuring runs that build once to write it, and the package name is the
  one it finds there, whatever the project file is called.
- `<target>` is an interface library that links the imported target `<PackageName>::<PackageName>`
  of the library's own `<PackageName>Config.cmake` and depends on the build step, so its include
  directory and link libraries come with it.

A CMake project adopts CΔ one library at a time, and the build system changes only when the owner
chooses.

## Distribution

- An archive of `cdc` per host, `cdc-<version>-<host triple>.tar.xz`, or `.zip` on Windows: `bin/`
  holds the native `cdc` and the self-contained `cdelta-editor`; `lib/` holds the library
  `cdelta-roslyn` ([frontend-csharp.md](frontend-csharp.md)), the pinned libclang and its builtin
  headers under `lib/clang/include/`, taken from the LLVM release of that version (D355), the corelib, and
  the std sources and reference assembly. It is unpacked anywhere and `bin/` put on `PATH`; there
  is no install script. It runs without .NET installed (D245).
- `CDelta.Sdk` on NuGet contains the same files for each host, under `tools/<host triple>/`, for
  `dotnet build` and the IDE.
- A project with targets of its own builds through MSBuild, which reads it and passes
  `--evaluation`; `cdc` reading a project alone takes the properties and items of
  [../language/modules-build.md](../language/modules-build.md#the-project-file), and a project
  that imports a target or a property file is `CD0001` with a note that it builds through
  `dotnet build`.
- None contains a C toolchain; `cdc toolchain` explains what is missing and `cdc toolchain
  install` adds a toolchain pack.

Until M10 `cdc` is a .NET program, framework-dependent on the .NET that runs MSBuild, and the .NET
tool `CDelta.Cli` installs it for command-line use. The release that ends M10 deprecates that tool
on NuGet in favor of the archives, and no later release publishes it.

### Bootstrap

`cdc` builds from source with a .NET SDK and a C compiler, and no `cdc` binary. `cdc` is written in
CΔ, so it needs a compiler of CΔ to build; `cdelta-roslyn` is C# and builds with the .NET SDK, which
is why building from source needs it while running `cdc` does not.

- The source archive of each release holds `bootstrap/cdc-<target>.c`, the C that release
  generates for `cdc` on each tier 1 target, since the generated C resolves the target at
  comptime. The repository does not hold it: generated C in history would be out of date at every
  commit and would bury its diffs.
- The bootstrap C compiles with `gcc` and with `clang` of the host as C11 with the flags of [the
  providers](#toolchains), into `cdc`.
- CI builds `cdc` from the bootstrap C with `gcc`, builds the compiler's source with it, and
  requires the same C byte for byte, so anyone can check that the archive holds what its source
  generates.
- From a checkout, `eng/bootstrap.sh` fetches the bootstrap C of the previous release, which the
  source compiles with ([../roadmap.md](../roadmap.md#m10-self-hosting)), builds `cdelta-roslyn`
  with the .NET SDK, takes libclang from the pinned runtime package of NuGet, and builds `cdc` with
  the C compiler of the host, and then builds the checkout with it. It installs nothing: a missing
  .NET SDK or C compiler is reported with the package to install.
- The first native release has no previous bootstrap C: its `cdc` is built by the C# `cdc` of the
  same commit, which is the reference the acceptance of M10 compares against once.
- The release workflow runs on Linux x86_64, Windows x86_64 and macOS aarch64, each building and
  testing the archive of its host, since NativeAOT publishes only for the OS it runs on; the
  bootstrap C is generated on Linux for every tier 1 target. The CI job `bootstrap` builds `cdc`
  from that C with `gcc` and compares the C it regenerates.

## IDE

What works with no IDE plugin, because CΔ is C#:

- syntax highlighting, completion, navigation, find references, rename and refactorings;
- Roslyn errors as you type, and the members the compilation hooks generate, through the sources the
  SDK adds from `obj/cdelta/generated/`;
- C import declarations, through the design-time stubs, with C doc comments;
- formatting with `cdc fmt` or the IDE's C# formatter;
- debugging the native output with a native debugger (GDB, LLDB, the Visual Studio debugger),
  stepping through `.csz` sources thanks to `#line`.

The diagnostics of CΔ come from `cdc lsp`, a language server that runs beside the C# one and
publishes only diagnostics: the subset rules, comptime errors, and what the compilation hooks
report. It keeps a session of `cdelta-roslyn` per project, so a change rebinds only what it touches,
runs the hooks again when a source or input they read changes, and writes their sources to
`obj/cdelta/generated/`, where the C# language server sees them. The CΔ extension for VS Code
starts it in a workspace that holds a project of `CDelta.Sdk`; any editor with an LSP client starts
it by configuration. A file inside a project that is not of `CDelta.Sdk` gets nothing; a file with
no project file in its directory or above is checked as the one-file program `cdc build <file>`
builds, and gets every error of that build, those of C# included (D310).

The extension lives in `editors/vscode/`. It is JavaScript, which VS Code requires of an extension,
with no package dependency and no build step: since `cdc lsp` only publishes diagnostics, the
extension speaks the protocol itself over the standard input and output of `cdc lsp`, sending the
opened, changed, saved and closed documents and showing the diagnostics it receives. It runs `cdc`
from the setting `cdelta.cdcPath`, or from `PATH`. When `cdc lsp` cannot start, or stops without
being asked, the extension shows an error with its exit code or signal and the first line it wrote
to its standard error, and a button that opens the output channel `CΔ`. It contributes the language `cdelta` (alias `CΔ`)
for the `.csz` files, with a language configuration for comments, brackets and auto-closing as in C#
and a TextMate grammar of its own, so highlighting needs no other extension, and it serves only the
documents of that language: a `.cs` file is left to the C# tooling. Until it is published, it runs from its directory
with `code --extensionDevelopmentPath=editors/vscode`.
The editor services are Roslyn's (D315): completion, hover, signature help, definitions,
references, rename, formatting and code actions run in `cdelta-editor`, a .NET program that
`cdc lsp` starts and that ships self-contained with the compiler, so neither building nor editing
needs .NET installed. Formatting, of a document, a range or what is typed at `}`, `;` and a new line,
is Roslyn's formatter with the options of the `.editorconfig` files above the file, as `dotnet format`
reads them. A `.csz` file takes the options of the same path named `.cs`, so the sections `[*.cs]`
and `[*.{cs,vb}]` of the file `dotnet new editorconfig` writes apply to it, and the sections that
match `.csz` are applied over them (D324). The same options reach the analyzers of a build, where
`dotnet_diagnostic.<id>.severity` sets the severity of a warning or of a Roslyn diagnostic, and the
code actions. No option lowers an error of CΔ (D327): an option that names one changes nothing and
the build reports `CD0015` at the line of the option. The code actions are Roslyn's code fixes and refactorings of C#, for the diagnostics and
the selection of the request. Each is applied in memory and the errors `cdc build` reports, the
compiler's, the subset analyzer's and the stored-array filters', are computed on the result: the
action is offered only when every error found was there before, so `readonly` on a member that
writes an array field, a conversion to a query or a generated class are not. An action that edits
a file outside the package, adds or removes a file, or asks for options is not offered. The list
carries no edit; `codeAction/resolve` returns it, for the text the list was made for. `cdelta-editor`
adds the fix of a `CD` diagnostic where one change fixes it: `CD2014` becomes `Mem.Copy` into the
field when the right side is an array of the same constant length, and `CD1028` takes
`ReadOnlySpan<T>`. The other `CD` diagnostics have several fixes or none that keeps the meaning of
the code, so they have no fix of their own.

Code lenses (D312) put actions over what a document can run. `textDocument/codeLens` answers, in
document order, two lenses over each of:

- the entry point: a `static` method named `Main`, the lens over its name, or, in a file of
  top-level statements, over the first statement. The lenses are `Run` (`cdelta.run`) and `Debug`
  (`cdelta.debug`);
- each test of the package: a `static` `[Test]` method with no parameters, the lens over its name,
  and each `[InlineData]` of a `[Theory]`, the lens over that attribute. A `[Theory]` with
  `[MemberData]` has one lens pair over its name, whose test name ends at the opening parenthesis
  of its cases, so the filter selects every case. The lenses are `Run test` (`cdelta.test`) and
  `Debug test` (`cdelta.debugTest`).

A method of a generic type, a generic method and a local function have none, as they are not tests
(`CD0013`), and neither has a file with no entry point and no test. The lens of a test carries the
name that `cdc test --list` prints and `cdc test --filter` matches: the fully qualified name of the
method, nested types joined by `.`, and for a case the arguments written as C# literals, as in
`Parser.Tests.ParseTests.DecimalValues("7", 7)`.

`cdc lsp` advertises `codeLensProvider` and `executeCommandProvider`, and answers
`workspace/executeCommand` for the four commands. The first argument of each is the path of the
project file, or of the source file for a file with no project; a test command adds the test name as
its second argument. The command is not done by the editor but by what the result says:

| command | arguments | result |
| --- | --- | --- |
| `cdelta.run` | `[project]` | runs `cdc run <project>` in its directory and answers `{ "exitCode": n }` |
| `cdelta.test` | `[project, test]` | runs `cdc test <project> --filter <test>` and answers `{ "exitCode": n }` |
| `cdelta.debug` | `[project]` | answers `{ "debug": { "program": project } }` |
| `cdelta.debugTest` | `[project, test]` | answers `{ "debug": { "program": project, "test": test } }` |

While `cdelta.run` and `cdelta.test` run, each line the process writes, standard error included, is
sent as a `window/logMessage` notification of type Info, and the answer follows when it exits; other
requests are served meanwhile. The two debug commands start nothing: the client starts a debug
session of type `cdelta` whose launch configuration takes the members of `debug`, `program` and,
for a test, `test`, as the members of the same names. The debug adapter that serves that session is
`cdc dap`. A command with other arguments than these is answered with the error `-32602`.

`cdc dap` (D312) is a Debug Adapter Protocol server on standard input and output, one session per
process, so an editor configures one command for every target. It does not debug by itself: on
`launch` it builds the program, starts the native debugger's own adapter and relays the session.
It answers `initialize` itself, with `supportsConfigurationDoneRequest` and
`supportsTerminateRequest`, because the adapter is chosen by the `launch` that follows; the
capabilities of the adapter reach the client in a `capabilities` event once it is started.

The arguments of `launch`:

| argument | meaning |
| --- | --- |
| `program` | required: a project file, a directory holding one, or a `.csz` file |
| `test` | the full name of one test, as `cdc test --list` prints it and the debug lens of the test gives it; the session debugs only that test |
| `args` | the arguments of the program; a test gets `--run <test>` in their place |
| `cwd` | the working directory of the debuggee, the directory of the project by default |
| `env` | an object of environment variables of the debuggee |
| `stopOnEntry` | stop at the start of the program (`stopOnEntry` of `lldb-dap`, `stopAtBeginningOfMainSubprogram` of GDB) |
| `debugger` | `lldb` or `gdb`, to pick the adapter |
| `initCommands` | LLDB commands run after the formatters are loaded; any other member is passed to the adapter |

The build is `cdc build` in Debug, whatever `OptimizeMode` the project sets, for the host, into a
temporary directory that is removed when the session ends. With `test` it is the build of
`cdc test`, which holds the tests, and the debuggee is started with `--run <test>`, so only that
test runs; a name the package does not have is an error. The diagnostics of a failed build are sent
as `output` events of category `stderr` and come back as the error response to `launch`, with
`success` false, the message `the build failed` and every diagnostic, one per line, in
`body.error.format`.

The adapter is `debugger` when given. Otherwise it is `lldb-dap` on macOS and Windows, and on
Linux `lldb-dap` if found, else `gdb -i dap`. They are found on `PATH` as `lldb-dap`, then as
`lldb-dap-<n>` from the newest version to 14, and `gdb`. When none is found, or the one asked for
is not, the response to `launch` says what to install: LLDB, which ships `lldb-dap`, or GDB 14 or
newer, which has the server.

The formatters of the build ([backend-c.md](backend-c.md#debug-information)) are loaded before
the program starts. For LLDB, `initCommands` begins with a `script` command that executes
`<PackageName>.lldb.py` as the module `cdelta_formatters` and calls its `__lldb_init_module`;
`command script import` cannot be used, because it refuses the dot of the file name. For GDB the
adapter is started as `gdb -i dap -cd <directory> -iex "source <PackageName>.gdb.py" <program>`,
so the symbols are there when the client sets its breakpoints, and the `launch` is sent to GDB
when the client sends `configurationDone`, because GDB runs the program as soon as it launches.
The `configurationDone` follows the `launch` at once; a GDB that has already started the program
by then answers it `notStopped`, and the relay gives the client success instead, since a GDB
that runs the program on `launch` does nothing on `configurationDone`.
A build that wrote no formatters, with `DebugSymbols` false, loads none.

The relay keeps each message as it came, in order, but for the `launch` it rewrote and that
answer of GDB. Each side
numbers the messages it receives in its own sequence, so those the server adds, the `output`
events, the answers it gives and the `initialize` it sends the adapter with the arguments of the
client's, fit in; `request_seq` is mapped back to the request that was answered, in both
directions, requests of the adapter such as `runInTerminal` included. `disconnect` is relayed and
the adapter, with the debuggee, is ended once it answers; `terminate` is relayed, and after its
answer the adapter and the debuggee are ended and a `terminated` event is sent if the adapter did
not send one. The end of standard input ends both at once. No process outlives the session.

`samples/` includes a VS Code launch configuration for LLDB.

`cdc init` writes `.vscode/launch.json` with one `cdelta` configuration whose `program` is the
project file, unless the directory already has that file, which it leaves as it is.

#### VS Code extensions

VS Code has two extensions, both in `editors/`:

- `cdelta` (`editors/vscode`) is the language. It holds the grammar, the client of `cdc lsp`
  (diagnostics, completion, hover, navigation, rename, formatting, code actions) and the code
  lenses. `cdelta.run` and `cdelta.test` are answered by `workspace/executeCommand`: the server
  runs `cdc run` or `cdc test` and its lines reach the `CΔ` output channel. `cdelta.debug` and
  `cdelta.debugTest` take the `{ "debug": { program, test } }` result to the command
  `cdelta.startDebugging` of the devkit; without the devkit they show a message that debugging
  needs it. It needs no other extension, and `cdelta.cdcPath` names the `cdc` that both use.
- `cdelta-devkit` (`editors/devkit`) depends on `cdelta` and adds:
  - the debug type `cdelta`, whose adapter is `cdc dap` started as a `DebugAdapterExecutable`. Its
    configuration attributes are the arguments of `launch` in the table above, with an initial
    configuration and snippets for a project and for one test. Pressing F5 with no `launch.json`
    debugs the project of the active file, or the file itself when it has no project;
  - the Test view: one item per project, its children the tests that `cdc test <project> --list
    --json` prints, refreshed when a `.csz` file changes. Running runs `cdc test <project> --json`,
    with `--filter` for a selection that is not the whole project, and turns each `end` event into
    a pass, a failure or a skip, with the output the test wrote, a passing test's included. The
    debug profile starts a `cdelta` session with the project and the `test` of the item;
  - `CΔ: Run Project`, which runs `cdc run` in a terminal for the project of the active file.

Both are packaged with `npx --yes @vscode/vsce package --allow-missing-repository --skip-license`
run in `editors/vscode` and in `editors/devkit`, which writes a `.vsix` in the directory. The
`vscode-extensions` end-to-end case does it and runs the unit tests of the devkit with `node
--test`; the `vscodium` case installs both packages into an isolated editor and starts a session
that stops at a breakpoint. Publishing the two to the Open VSX registry and to the VS Code
Marketplace, with `ovsx publish` and `vsce publish`, is a step of a release, never of a build.


The SDK ships a test adapter that lists the tests through `cdc test --list` and runs them through
`cdc test --json`, so the test explorers of VS Code and Visual Studio show and run each test.
