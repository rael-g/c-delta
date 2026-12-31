# Modules, packages and builds

## Namespaces and modules

- Namespaces organize names, as in C#. `using`, `using static` and aliases bring them into scope.
- A `static class` is a module: functions, globals and nested types. It is the unit `using static`
  imports.
- Every source file of a package is compiled together; order of files does not matter.

## Visibility

| Modifier | Visible to |
|---|---|
| `public` | the package and every package that depends on it |
| `internal` (default for types) | the package |
| `private` (default for members) | the containing type |
| `file` | the source file |

Fields take a visibility like any member, `private` by default (D317). Visibility limits which code
names a field, never the layout: a struct keeps every field in its C declaration, its size and its
projection.

## Packages

A package is one project file and the sources under its directory. It builds to an executable, a
library, or nothing (a source-only library consumed by others).

Compilation is whole-program: a build compiles the sources of the root package and of every
package it depends on, transitively, in one run of the compiler. There is no binary package
format for CΔ code, so generics, comptime and inlining cross package boundaries with no
restriction. Each package is still bound by Roslyn as its own compilation, so `internal` holds
between packages.

There is no CΔ ABI: the only binary contract is the C ABI of `[Export]` (D162). A library shipped
as a compiled static or shared library is consumed through its generated header, by CΔ with
`[Import]` like any C library, and its idiomatic surface (spans, `Result`) is recovered by the CΔ
projection ([../kabic-migration.md](../kabic-migration.md#what-cδ-gains)). Rebuilding
unchanged dependencies costs little because their generated C, and therefore their cached
objects, do not change ([../compiler/driver-toolchain-sdk.md](../compiler/driver-toolchain-sdk.md)).

Dependencies are ordinary MSBuild references, references to sources, or libraries compiled elsewhere:

| Dependency | How |
|---|---|
| a package in the same repository | `<ProjectReference Include="../Lib/Lib.csproj" />` |
| a published package | `<PackageReference Include="Name" Version="1.2.3" />`, restored from NuGet |
| sources at a URL (a CΔ package not published, a C library, a git commit) or vendored in the repository | `<SourceReference Include="name" Url="..." Hash="sha256-..." />`, or `Path="vendor/name"` |
| a library compiled elsewhere: the system's, a provider's, a CΔ shared library | `<NativeLibrary Include="name" PkgConfig="name" />` |

C code comes from one of three places: the package's own C items, the sources of a package it
depends on, or a library compiled elsewhere. Its declarations always come from an `[Import]`
class, written by the package that uses them or by the package that wraps the library.

A published CΔ package carries its sources, its C headers and C sources, and a Roslyn reference
assembly for the IDE. The format is in [../compiler/driver-toolchain-sdk.md](../compiler/driver-toolchain-sdk.md).

### Resolution

- The SDK turns on NuGet lock files (`RestorePackagesWithLockFile`), so every restore is
  reproducible; CI restores in locked mode. The lock records each package's hash.
- A build has one version of each package: whole-program compilation would make two collide.
  NuGet unifies versions; a conflict it cannot unify is `CD0001`.
- A package's references are its dependencies wherever it is used: `PackageReference` and
  `ProjectReference` are transitive, a CΔ package referenced by its sources brings its own references, and a
  recipe holds the `SourceReference` and `NativeLibrary` items of the libraries it needs. A recipe
  holds no `PackageReference`, which no restore would see: a C library that needs a CΔ package is a
  project.
- Where two references to one package disagree, on a hash or a linkage, the one nearest the root
  wins, as NuGet chooses versions; two at the same distance are `CD0001`.
  When one command builds several projects, every project is a root at distance 0, and the
  distance of a reference is the least of its distances from the roots. The nearest wins for all
  of them, and two at the least distance that disagree are `CD0001`. For a package restored by
  NuGet the distance counts the dependencies between the project's own `PackageReference` items
  and the package.
- A package's `CIncludeDir` and `CDefine` items apply to its imports and C sources and to those of
  every package that depends on it, transitively, so a header is read the same way everywhere.
  Its `CSource`, `CppSource` and `AsmSource` items, their `Flags`, and its `CConfigHeader` items
  stay its own.
- The `NativeLibrary` items of every package reach the one link of the program.
- A C library is best shipped inside a CΔ package (its sources as `CSource` items, its `[Import]`
  class, and a projection on top), referenced by its sources, or linked from the system through
  `NativeLibrary`.

### Source references

A `SourceReference` item names an archive (`.tar.gz`, `.tar.xz`, `.zip`) or a
`git+https://...#<commit>` URL and the hash of its content (D164). A `file://` URL names a local
archive, as tests and offline mirrors use. It is downloaded once into a cache addressed by that
hash; the hash is its lock, and content that does not match is `CD0010`. A single directory at the
top of an archive is removed, so the content root is what that directory holds. A commit is fetched
with `git` alone, without its submodules, through the refs and tags of the repository when its
server does not serve a commit by its name, and checked out with no conversion of line ends; its
content root is the checkout without `.git`.

The hash is of the files of the content root, not of the bytes that carried them, so the same files
hash alike as a `.tar.gz`, a `.zip` or a commit, and a host that compresses an archive again changes
nothing. It is the SHA-256 of a listing with one line per file, sorted by the ordinal bytes of the
path: `f`, or `x` for a file with an execute permission as the archive or the commit records it, on every
host, or `l` for a symbolic link, then a space,
the SHA-256 of the file's bytes or of the link's target, a space, the path from the content root
with `/` separators, and `\n`. Directories appear only through their files. `Hash` is `sha256-` and
64 lowercase hexadecimal digits.

- If the content root has a project file, it is a CΔ package and a dependency like a project
  reference.
- Otherwise it is a C library, and the item carries its recipe: a package without a project
  file. A short recipe is metadata of the item: `Sources` (globs of C files to compile),
  `IncludeDirs` and `Defines`. A longer one lives in a `.props` file named by `Recipe`, holding
  the same items, conditions on `$(CDeltaTarget)` for what differs by target, the `CConfigHeader`
  items for the headers the library's own build would generate, and the dependencies of the
  library. Paths of a recipe, in metadata or in its file, are relative to the content root.
  `PkgConfig` names the library on the system, for the `System` [linkage](#linkage).
- A package may carry an annotation manifest (D170), as a `CAnnotations` item, with or without a `SourceReference` recipe; a
  package with only a manifest annotates a library already on the system, such as the C library
  or GTK.
- `cdc add <url>` adds the item with the hash it computed. The same name and hash reached twice is
  one dependency.
- A vendored library is a `SourceReference` with `Path`, a directory of the package, in place of `Url`
  and `Hash`: the repository is its lock. Its recipe is written as for one at a URL. A `Path` to a
  directory with a project file is `CD0001`, since that is a `ProjectReference`.

```xml
<SourceReference Include="zlib"
             Url="https://github.com/madler/zlib/releases/download/v1.3.1/zlib-1.3.1.tar.gz"
             Hash="sha256-..." Sources="*.c" IncludeDirs="." PkgConfig="zlib" />
```

### Linkage

The C items of the root package are always linked into its output. Every other C is linked as
the reference that brings it says with `Linkage`:

| Reference | `Linkage` | Without it |
|---|---|---|
| `PackageReference`, `ProjectReference`, `SourceReference` | `Static`: the package's C sources in the output; `Dynamic`: the package's C sources as a shared library of their own; `System`: the library of the system named by the package's `PkgConfig`, and `CD0001` without one; `pkg-config` then gives all of its C, so only the package's CΔ sources and annotation manifest remain | `Static` |
| `NativeLibrary` | `Static`, `Dynamic` | the one the linker finds first, which is the shared one when both exist |

- `Linkage` applies to C. The CΔ code of every package is compiled into the output, so a shared
  library carries only the C ABI (D162), and every name of it that is not an export is `static`, so
  two CΔ libraries link into one program. The C the std vendors is private to each output as
  well: compiled with hidden visibility, its external names renamed with the output's prefix
  `<Package>_<hash>_`, the package name with every character that cannot be in a C identifier
  replaced by `_` and the first eight hexadecimal digits of the SHA-256 of the package name, through
  a header the build generates and forces into the std's C units and the generated C, and carries
  with the sources when it emits C for another build system (D356). Exports and the C of `Static`
  dependencies stay external symbols: two outputs that carry the same such dependency collide when linked together, as two C
  libraries that vendor one do, and the dependency is then given `Dynamic` or `System` linkage. The
  header of an output declares the exports of its root package only.
- A `Dynamic` package's C is built into `lib<PackageName>.so` (soname the same),
  `lib<PackageName>.dylib` (install name `@rpath/lib<PackageName>.dylib`) or `<PackageName>.dll`,
  without a version, since it travels with the output and is never installed for others. Its C keeps
  the default visibility, since C sources carry no export marks of CΔ: every external symbol is
  exported, on Windows through `--export-all-symbols` on `gnu` and, on `msvc`, a module definition
  file the driver writes from the external symbols of its objects.
- The packages a `Dynamic` package depends on are `Dynamic` as well, unless `System`, so no C is
  linked into two binaries; one that a nearer reference makes `Static` is `CD0001`.
- A package linked as `System` keeps none of its C items: not its sources, `CConfigHeader`,
  `CIncludeDir`, `CDefine` or `NativeLibrary` items, which describe how its own sources build, while
  the system's library was built by the system with its own, and publishes what a user of its
  headers needs in the `Cflags` and `Libs` of its `pkg-config` file. Mixing the package's headers or
  macros with the system's library could read a struct as another version declares it.
- A `Static` library with `PkgConfig` is resolved with `pkg-config --static`, so the libraries it
  needs privately are linked too.
- `pkg-config` is asked only when the target is the host, or when a `PkgConfigPath` holds files
  for the target; otherwise a `PkgConfig` that decides the link is `CD0001`.
- A shared library the build produces, or finds through a `NativeLibraryDir` item or a
  `PkgConfigPath` directory, is copied next to the output, `lib/` of a library's prefix or `bin/`
  on Windows, and the output finds it there: `$ORIGIN` on Linux, `@loader_path` on macOS, and the
  directory of the executable on Windows. A library of the system's own directories is the
  system's to provide.

### Dependency providers

A dependency provider is a package whose MSBuild targets run before the SDK's `CDeltaSources`, also in
design-time builds, install C libraries with another package manager, and add the installed
prefix as items: `CIncludeDir` for its headers, `NativeLibraryDir` for its libraries and
`PkgConfigPath` for its `pkg-config` files. The libraries are still named by `NativeLibrary`
items, usually with `PkgConfig`, and its shared libraries travel with the output by the rule
[above](#linkage). A provider may also write the recipe of a `SourceReference` item, as `.props` in
the intermediate directory: a provider for CMake configures the library's own `CMakeLists.txt`
with a toolchain file for the target, reads the targets it asked for through CMake's file API, and
writes their sources, flags, include directories and libraries as the recipe, so `cdc` compiles a
CMake library as it compiles any other. Providers read the target and the C toolchain from
`cdc toolchain --json`. The SDK knows no package manager and no build system; a provider is
referenced like any package, and `#:package` adds one to a file-based program.

### Host references

A reference with `Host="true"`, of any of the four kinds, is built for the host and in the
`ReleaseFast` mode, whatever the target and mode of the build, and is never linked into the output:
it is a tool that runs during the build, such as a code generator. A host reference to an `Exe`
project or package is built before the package that names it, and its output is the item
`HostTool`, its `Include` the package name and its `Path` the executable, which the package's own
MSBuild targets and its providers run. A provider installs what a host tool needs for the host as
well, beside what the output needs for the target. Host references form a graph of their own,
resolved as the target's is, so a package may be both a host tool and a dependency of the output,
built once for each. `cdc deps` prints them with the kind `host`.

- A host reference to a `Library` project, a `SourceReference` or a `NativeLibrary` is accepted and
  resolved for the host, and a library project is built for the host, but it gives no `HostTool`
  item, since there is no executable to run.
- The SDK builds the host references before every other target of the project, with `cdc host`,
  so the items exist for targets that run before `CDeltaSources`, and takes a `ProjectReference`
  with `Host="true"` out of the references MSBuild builds for the target. `cdc build`, `cdc run`,
  `cdc test` and `cdc publish` build them too, and run the MSBuild targets that read `HostTool`
  through `CDeltaPrepare` (D332).
- A host build always uses `ReleaseFast` and the target of the host, whatever `OptimizeMode` or
  `CDeltaTarget` its own project file sets.

### Prebuilt libraries

A `PrebuiltLibrary` item names a library compiled elsewhere for one target: its `Url` and `Hash`
are those of a `SourceReference` (D164), its `Targets` a triple or a list of them separated by `;`
(MSBuild reserves `Target`), and its `Include` the name the link uses, as for `NativeLibrary`.
Several items of one name give the library for several targets, and the build takes the one whose
`Targets` lists the resolved target; none is `CD0001`, unless an item of that name has
`Optional="true"`, and two are `CD0001` as well. Its content is a prefix: `include/`
becomes a `CIncludeDir`, `lib/` a `NativeLibraryDir`, `bin/` the directory of its Windows DLLs and
`lib/pkgconfig/` a `PkgConfigPath`, so the library is then linked as a `NativeLibrary` of that name
with its `Linkage`, and a shared one travels with the output by the rule of [Linkage](#linkage).

### Content files

A `Content` or `None` item with `CopyToOutputDirectory` set to `PreserveNewest` or `Always` is
copied next to the output, at its path relative to the project, or at its `Link` metadata when set,
as MSBuild does. The content items of a dependency, a package's `contentFiles` with `copyToOutput`
included, are copied as well, so an asset travels with the library that reads it. In a library's
prefix they go under `share/<PackageName>/`. Two items copied to one path with different contents
are `CD0001`. `PreserveNewest` copies a file whose size or time differs from the copy, `Always`
every time, and `cdc publish` takes them into its archive. An item outside the project directory
is copied under its file name when it has no `Link`, and an item whose file does not exist is
`CD0001`.

### Prefixes

`CDeltaPrefix` names a directory that several outputs share, as an engine and its plugins do. An
output built with it is laid out as an installed prefix rather than in `bin/<Configuration>/`: an
executable in `bin/`, a shared library in `lib/` (`bin/` on Windows), headers in `include/` and
content in `share/<PackageName>/`, and the shared libraries of `Dynamic` dependencies are copied
into `lib/` once. An executable of the prefix finds them through `$ORIGIN/../lib` on Linux,
`@loader_path/../lib` on macOS and its own directory on Windows, and a shared library through its
own directory, so a plugin loaded at run time finds the libraries the engine already holds. Two
outputs that put different files at one path of the prefix are `CD0001`, and the same file twice is
written once.

A relative `CDeltaPrefix` is relative to the project directory. A static library, its headers and
its CMake and `pkg-config` files land in the prefix as they do in the prefix of a library output
([driver-toolchain-sdk.md](../compiler/driver-toolchain-sdk.md#outputs-and-intermediate-files)). An
output built again replaces its own files, which the build records in its intermediate directory;
a file of the prefix that no earlier build of this output wrote and whose contents differ is
`CD0001`. `-o` names the output and takes the place of the prefix.

### Editions

An edition fixes the C# language version a package is bound with and the version of CΔ's own
rules: the subset, the intrinsics, the attributes and the diagnostics (D161).

| Edition | C# `LangVersion` | Introduced |
|---|---|---|
| `1` | `14`, or the newest reviewed C# version when 1.0 is declared | 1.0 |

- Every package of a build is bound by Roslyn as its own compilation with its own edition's
  `LangVersion` and rules, and all of them meet in Delta IR. A package of one edition depends on
  packages of any other.
- A compiler supports every edition before its newest, for ever. A new edition follows every C#
  version, as soon as its constructs have been reviewed (D003); there is no preview edition and no
  long-term edition, the newest is the one to use. A new edition is the only place where a rule
  of CΔ may change incompatibly; `cdc fix --edition <n>` rewrites a package to it with the code fixes of
  the rules that changed.
- Raising a package's edition is its author's choice; `cdc init` writes the newest.
- Compatibility goes forward through the compiler: a package of edition 1 that depends on a
  package of edition 2 builds with any compiler that knows edition 2, and stays edition 1 itself.
  It consumes the dependency's declarations like any others; using a construct of the newer C#
  in its own code needs its own edition raised, which Roslyn reports. A compiler that does not
  know an edition reports `CD0009`. There is no binary format between CΔ packages, so there is no
  CΔ ABI to break; the only binary contract is the C ABI of exports.
- These guarantees start at 1.0. The 0.x releases promise no compatibility with each other or
  with 1.0: whatever was deprecated or replaced before 1.0 is deleted when 1.0 is declared, and
  edition `1` is the language as it is then, with no trace of its history.

## The project file

```xml
<Project Sdk="CDelta.Sdk/0.1.0">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <CDeltaTarget>x86_64-linux-gnu</CDeltaTarget>
  </PropertyGroup>

  <ItemGroup>
    <CSource Include="native/**/*.c" Flags="-DFAST_PATH" />
    <CIncludeDir Include="native/include" />
    <NativeLibrary Include="z" Linkage="Static" />
  </ItemGroup>
</Project>
```

It is an MSBuild SDK-style project with the `.csproj` extension, so every C# IDE opens it.

`cdc` reads the project file itself, with no MSBuild: the properties and items of the tables below
in `PropertyGroup` and `ItemGroup`, a `Condition` that compares `$(Name)` expansions with `==` or
`!=`, joined by `and` and `or`, `Include`, `Exclude` and `Remove` with wildcards, and the
`Directory.Build.props` files of the directories above it. Any other element, such as `Import`,
`Target` or `Choose`, or a property function, is `CD0001` when `cdc` builds alone. Through
`dotnet build` the SDK hands `cdc` MSBuild's evaluation of the same properties and items instead,
and a project with targets of its own, a [dependency provider](#dependency-providers) among them,
has `cdc` run the SDK's `CDeltaPrepare` target through MSBuild before it builds (D332).

### Properties

| Property | Values | Default |
|---|---|---|
| `CDeltaEdition` | an edition of [the table below](#editions) | the newest edition the compiler knows |
| `OutputType` | `Exe`, `Library`, `None` | `Exe` |
| `LibraryKind` | `Static`, `Shared` | `Static` |
| `CDeltaTarget` | a target triple, or `native` | `native` |
| `OptimizeMode` | `Debug`, `ReleaseSafe`, `ReleaseFast`, `ReleaseSmall` | `Debug` for `Configuration=Debug`, `ReleaseSafe` for `Release` |
| `LinkLibC` | `true`, `false` | `true` unless the target OS is `freestanding` |
| `CToolchain` | `zig`, `clang`, `gcc`, `msvc`, `tcc`, `auto` | `auto` |
| `CDeltaPrefix` | a directory that several outputs share ([below](#prefixes)) | none |
| `EmitC` | `true` to keep the generated C next to the output | `false` |
| `AllocationPanics` | `Allow`, `Deny`: whether the program may reach methods that panic when incidental growth runs out of memory; the root package's value applies to the whole program ([memory.md](memory.md#where-memory-comes-from)) | `Deny` on `freestanding`, otherwise `Allow` |
| `Sanitize` | `None`, `Thread`, `Address`, `Undefined`: a sanitizer of the toolchain, in `Debug` only, where the toolchain has it | `None` |
| `PackageName` | the C-visible name of the package (header name, library name), [below](#package-names) | the project name |
| `Version` | the version of a library, `major.minor.patch`: its soname, and the version of its CMake and `pkg-config` files | `1.0.0` |
| `Soname` | the soname of a Linux shared library; set, the library is written under that name alone, with no links, as a plugin loaded by name needs | `lib<PackageName>.so.<Major>` |
| `ErrorReturnTrace` | `true`, `false` | `true` in safe modes |
| `DebugSymbols` | `true`, `false`: the debugger formatters written next to the output ([backend-c.md](../compiler/backend-c.md#debug-information)) | `true` in Debug and ReleaseSafe |
| `StackTraces` | `true`, `false`: frame pointers kept and frames captured on a panic ([errors.md](errors.md#stack-traces)) | `true` in Debug and ReleaseSafe |
| `EntrySymbol` | the symbol the linker starts at, for freestanding targets | the toolchain's default |
| `LinkerScript` | a linker script, relative to the project | none |
| `LinkerArgs` | extra arguments passed to the linker unchanged | none |
| `IsTestProject` | `true` for a package of tests, which has no `Main` and whose output runs its tests | `false` |
| `TestRunner` | the command that runs a test executable of a target the host cannot run | `qemu-<arch> -L` with `CDELTA_SYSROOT_<TARGET>` for Linux on another architecture, `wine` for Windows on Linux, none otherwise |
| `PkgConfig` | the `pkg-config` name of the library the package's C sources build, for the `System` [linkage](#linkage) | none |

`OutputType` `None` is a package that produces nothing of its own: a build binds and checks its
sources, runs the subset checker and stops, `cdc run` of it is `CD0001`, and `cdc test`, `Pack` and
a reference to it work as for a `Library`, whose CΔ is compiled into each consumer's output. It is
how a package meant only for other CΔ packages is built and checked alone.

In a [file-based program](../compiler/driver-toolchain-sdk.md#file-based-programs), the properties
`CSource`, `CIncludeDir`, `CDefine` and `NativeLibrary` hold lists separated by `;`, globs allowed
for `CSource` and `NAME` or `NAME=value` for `CDefine`. The SDK turns them into the items of the
same name, without metadata, and the list `NativePkgConfig` into `NativeLibrary` items whose
`PkgConfig` is each name, so the file builds the same under `cdc`, the IDE and `dotnet run`.

### Package names

A `PackageName` is made of ASCII letters, ASCII digits, `.`, `-` and `_`, and starts with a letter,
since it reaches linker flags, `pkg-config` files and package ids; a property that breaks this is
`CD0001`. A name derived from a project file or a source file, when the property is not set, has
every other character written `_`, and one that does not start with a letter is `CD0001`, which asks
for the property. Two packages of one dependency graph whose names differ only in case are `CD0001`,
since package ids and the file systems of Windows and macOS ignore case. Where the name reaches C,
in the include guard and the names of the libc helpers, every character outside `[A-Za-z0-9]` is
written `_xHH`, as the C names of the backend are, so two names never give the same C name.

### Items

| Item | Metadata | Meaning |
|---|---|---|
| `Compile` | | CΔ sources; by default every `*.csz` under the project directory, and every `*.cs` while it is still accepted; a file included twice, by the default and by an item or by two items, is `CD0001`, as .NET reports duplicate `Compile` items |
| `CSource` | `Flags` | C sources compiled and linked |
| `AsmSource` | `Flags` | assembly sources (`.s`, `.S`) assembled by the toolchain and linked |
| `CppSource` | `Flags` | C++ sources compiled by the toolchain's C++ compiler (`clang++`, `g++`, `zig c++`, `cl`) and linked with its C++ library; CΔ reaches them only through `extern "C"` declarations |
| `CIncludeDir` | | include directories for imports and C sources, also of dependents ([resolution](#resolution)) |
| `CHeader` | | the public headers of a library, installed in `include/` of its prefix under their path relative to the `CIncludeDir` that holds them, else by file name; two headers installed under one path, the generated `<PackageName>.h` included, are `CD0001` |
| `CDefine` | `Value` | macros for imports and C sources, also of dependents |
| `NativeLibrary` | `Linkage` ([below](#linkage)), `PkgConfig`, `Host` ([below](#host-references)) | libraries compiled elsewhere; with `PkgConfig="name"`, flags and paths come from `pkg-config` |
| `SourceReference` | `Url` and `Hash`, or `Path`; `Linkage`; `Host`; and for a C library `Sources`, `IncludeDirs`, `Defines`, `Recipe`, `PkgConfig` | a dependency given by its sources, [below](#source-references) |
| `PackageReference`, `ProjectReference` | `Linkage`, `Host` | as in MSBuild; `Linkage` chooses how the package's C is linked, and `Host` builds it for the host as a tool ([below](#host-references)) |
| `PrebuiltLibrary` | `Url`, `Hash`, `Targets`, `Linkage`, `Optional` | a library compiled elsewhere for a target, [below](#prebuilt-libraries) |
| `Content`, `None` | `CopyToOutputDirectory`, `Link` | files copied next to the output, [below](#content-files) |
| `NativeLibraryDir` | | library search directories |
| `PkgConfigPath` | | directories `pkg-config` searches before `PKG_CONFIG_PATH` |
| `CConfigHeader` | `Style` (`CMake`, `Autoconf`), `Header`, `Values` | a header generated from a template, [below](#generated-c-headers) |
| `BuildOption` | `Value`, `Type` | a value read by `Builtin.Option<T>(name)`, and a field of `BuildOptions` |
| `CDeltaInput` | | a file the [compilation hooks](comptime.md#compilation-hooks) of the package read; one outside the project directory is read where it is, and refuses `Pack` as any item outside it does |
| `CAnnotations` | | an annotation manifest of the package ([../compiler/ir.md](../compiler/ir.md#annotations)), applied to the declarations of every C import of the package and of its consumers |
| `CProjection` | | the options of the projections of the package's imports ([c-interop.md](c-interop.md#projection)) |

A test evaluates every item of this table with all its metadata, as an attribute and as a child
element, through MSBuild, so no name MSBuild reserves reaches a project.

### Build options

The `Type` of a `BuildOption` is a C# type as written in source: a keyword (`bool`, `int`,
`ulong`, `double`, `string`, ...) or the fully qualified name of an enum, without `global::`. It
is resolved like a type in source and compared as a type, so `int` and `System.Int32` are the
same. An option without `Type` accepts any `T` its text converts to. `--option name=value`
replaces the value of the item of that name and keeps its `Type`, or defines an option without
`Type`.

`cdc` declares `internal static class BuildOptions` in the global namespace, as a generated source,
with one `public static readonly` field per `BuildOption` that has a `Type` and whose name is a C#
identifier, of the option's `Type`, initialized with `Builtin.Option<T>(name)`:

```csharp
internal static class BuildOptions
{
    public static readonly bool EnableLogging = Builtin.Option<bool>("EnableLogging");
}
```

### Generated C headers

A `CConfigHeader` fills the template a C library's build would turn into a header, such as a
`config.h.in`, without running that build. `Values` holds `NAME=value` pairs separated by `;`; an
empty value means not defined, and a `NAME` without `=` is listed but not answered yet.

| `Style` | Replaces |
|---|---|
| `CMake` | `#cmakedefine NAME` and `#cmakedefine NAME text` by `#define`, or by `/* #undef NAME */` when `NAME` is not defined; `#cmakedefine01 NAME` by `#define NAME 1` or `0`; `${NAME}` and `@NAME@` by the value |
| `Autoconf` | `#undef NAME` by `#define NAME value`, or by `/* #undef NAME */` when `NAME` is not defined |

The header is written at the path `Header` gives under `config/` in the intermediate directory,
which is a `CIncludeDir` of the package. A name of the template that `Values` does not list, or
lists without `=`, is `CD0012`, so a recipe never leaves a setting undefined by omission. The draft
of `cdc recipe` lists every name of its templates without `=`.

## Targets

A target is `<arch>-<os>-<abi>`: `x86_64-linux-gnu`, `x86_64-linux-musl`, `aarch64-linux-gnu`,
`x86_64-windows-gnu`, `x86_64-windows-msvc`, `aarch64-macos-none`, `wasm32-wasi-musl`,
`x86_64-freestanding-none`, and the embedded targets `thumbv6m-none-eabi`, `thumbv7em-none-eabi`,
`thumbv7em-none-eabihf` and `riscv32imac-none-elf`. `native` is the host. Cross compilation is the normal case: the
default C toolchain carries the C library headers of every target it supports
([../compiler/driver-toolchain-sdk.md](../compiler/driver-toolchain-sdk.md)).

## Conditional compilation

Comptime `if` on `Builtin` is the default way to vary code by target and mode
([comptime.md](comptime.md#platform-code)). When a branch would not type-check on every target,
`#if` uses the symbols the build defines, and only those (`CD1023`):

| Symbol | Defined when |
|---|---|
| `OS_LINUX`, `OS_WINDOWS`, `OS_MACOS`, `OS_FREEBSD`, `OS_WASI`, `OS_FREESTANDING` | the target OS |
| `ARCH_X86_64`, `ARCH_AARCH64`, `ARCH_X86`, `ARCH_ARM`, `ARCH_RISCV64`, `ARCH_WASM32` | the target architecture |
| `ABI_GNU`, `ABI_MUSL`, `ABI_MSVC` | the target ABI |
| `MODE_DEBUG`, `MODE_RELEASE_SAFE`, `MODE_RELEASE_FAST`, `MODE_RELEASE_SMALL` | the build mode |
| `DEBUG` | the build mode is Debug, as C# defines it in its Debug configuration |
| `LINK_LIBC` | libc is linked |
| `TEST` | building tests |

A source file named `*.<os>.csz` (for example `Fs.windows.csz`) is compiled only for that OS.

## Tests

```csharp
static class ParseTests
{
    [Test]
    static Result DecimalDigits()
    {
        Assert.Equal(42u, Assert.Ok(Parse.Decimal("42")).Try()).Try();
        return Assert.Error(ParseError.Empty, Parse.Decimal(""));
    }

    [Theory]
    [InlineData("7", 7u)]
    [InlineData("4096", 4096u)]
    static Result DecimalValues(string text, uint expected)
        => Assert.Equal(expected, Assert.Ok(Parse.Decimal(text)).Try());
}
```

- A test is a `static` method with `[Test]`, no parameters, returning `void` or any `Result` type,
  whose value is discarded. A `[Theory]` has parameters and runs once per case: each
  `[InlineData]` gives the arguments of one case, and `[MemberData(nameof(Cases))]` names a
  `static readonly` array whose elements are cases, a tuple of the arguments or the argument itself
  for one parameter. A generic method, a method of a generic type, a local function, or any other
  form, and a case whose values do not convert to the parameters, are `CD0013`.
- The name of a test is the fully qualified name of its method, nested types joined by `.`:
  `Parser.Tests.ParseTests.DecimalDigits`, or `Program.Name` for a method of the class of
  top-level statements. A case of a theory adds its arguments written as C# literals:
  `ParseTests.DecimalValues("7", 7)`. Tests are run and listed in ordinal order of their names.
- Tests live beside the code they test, in the same file and even the same type, where they see
  its private members; or in a test project, a package with `IsTestProject` that references the
  package under test and sees only its public surface. There is no `InternalsVisibleTo`: a test
  that needs internal members lives in the package.
- `cdc test` (and `dotnet test` through the SDK) builds the root package with `Builtin.IsTest` and
  the `TEST` symbol, generates a `Main` that runs every test of the root package, never those of
  its dependencies, and reports each one. Tests are not compiled into non-test builds.
- A test fails by returning an error or by panicking. Each test runs in its own process when the
  target OS has processes, so a panic fails that test only: `cdc test` starts the test executable
  once per test with `--run <name>`, through the `TestRunner` when there is one, with its standard
  output and standard error on one pipe, so what it wrote keeps the order it was written in, and
  reads that output and its exit code, so the executable holds no code to start processes. Otherwise
  all tests run in one process, their output is printed as written between the lines of the results,
  and the runner stops at the first panic.
- `cdc test` prints one line per test on standard output, `ok <name>` or `fail <name>`, followed for
  a failure by everything the test wrote (its own output, then the error name, or the panic message
  and trace), then `<n> passed, <m> failed`, with `, <k> not run` when a target has no runner. The
  output of a passing test is discarded. It exits `0` when nothing failed or was left not run, also
  when there are no tests or the filter matches none, `1` for compile errors or a failed or not run
  test, and `2` for an invalid invocation.
- `[Test(Panics = "text")]` passes only when the test panics with a message containing the text.
  Where tests share one process it is not run, since its panic would stop the others: its line is
  `skip <name>`, the summary adds `, <k> skipped`, and a skipped test does not change the exit
  code.
- `Assert` of `Std.Testing` keeps the names of xUnit: `True`, `False`, `Equal`, `NotEqual`, `Null`
  and `NotNull` on optionals, `Error` with the expected error, and `Ok`, which gives the value. An
  assertion does not panic: it writes what failed to standard error, with the values formatted by
  `Std.Fmt`, and returns the error `AssertError.Failed`, which the test propagates with `Try`. So a
  failing test still runs its `Defer` and the leak check of its allocator, the error return trace
  names the line of every `Try` it went through, the test's own line included, in every safe build
  and with no debug information, and tests that share one process go on after a failed assertion;
  only a panic ends them.
- `Testing.Allocator` is a `DebugAllocator` per test; a leak fails the test.
- A `ProjectReference` to an `Exe` project builds that executable first, for the same target and
  mode, and `Testing.Executable("name")` gives the path of its output, resolved when compiling; a
  name that is no such reference is `CD0013`. A test starts it with the child processes of
  `Std.Process` and checks its output and exit code. The current directory of a test is its
  project's directory, and `Testing.TempDir()` gives a new directory per test, deleted when the
  test passes.
- A reference with `Test="true"`, of any of the four kinds, is bound by Roslyn in every build, so
  tests beside the code can use it, but its C sources, link inputs and native libraries reach only
  test builds, and the packages that depend on this one never see it: a dependency's own `Test`
  references are dropped from the graph, and `Pack` leaves them out of the package's dependencies.
  They apply when that package is the root. A package reached both through a `Test` reference and
  a normal one is a normal dependency. A call or reference to a CΔ declaration of a `Test` package
  from code reached by a non-test build is `CD0014`, at that call; a C symbol that only a `Test`
  reference provides, reached by a non-test build, fails the link as any missing symbol does
  (`CD0005`).
- `cdc test --filter <text>` runs the tests whose full name contains the text. `--target t` runs
  them on `t` through the `TestRunner` property; a target with no runner is built and reported as
  not run, which fails the command.
- `cdc test --list` builds and runs nothing: it prints one line per test, in the order tests run,
  with its full name, the full path of its file and the line of its method, separated by a tab. A
  case of a theory is a test of its own, on the line of its `[InlineData]`, or of the method for a
  case of `[MemberData]`. The names are those `--filter` matches and the code lenses of `cdc lsp`
  give.
- `--json` prints, in place of the lines of the results, one JSON object per line as the tests run:
  `{"event": "start", "name"}` before a test, then `{"event": "end", "name", "outcome", "output",
  "durationMs"}`, where `outcome` is `passed`, `failed`, `skipped` or `notRun` and `output` is what
  the test wrote, kept for a passing test too, so an editor can show it; then a last
  `{"event": "summary", "passed", "failed", "skipped", "notRun"}`. With `--list`, it prints
  `{"name", "file", "line"}` per test. Compile errors go to standard error as in every build, and
  the exit codes are those of the text form.
- `--report junit <file>` writes, besides the usual output, a JUnit XML report: one `testsuite`
  named after the package, one `testcase` per test with its `classname` (the name up to its last
  `.`) and `name`, a `failure` with the output for a failed test, `skipped` for a skipped or not run
  one, and `time` in seconds.

## Generated sources

Declarations that comptime cannot express, because they are new types or members, are generated by a
[compilation hook](comptime.md#compilation-hooks): CΔ code of the package or of a package it
references, run by the compiler's interpreter in `cdc` and, through `cdc generate` and `cdc lsp`,
for the IDE, never in the program. Its output is CΔ source in `obj/cdelta/generated/`, checked like
any other. No .NET assembly runs as part of a build: an `Analyzer` item and a
`ProjectReference` with `OutputItemType="Analyzer"` are `CD0001`.

A tool that must run as a process, such as a compiler of schemas, writes source to `obj/` through an
MSBuild target and adds it to `Compile`. There is no macro system.
