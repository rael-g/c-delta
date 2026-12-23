# Decisions

Each decision has a number that never changes. A decision that is reversed stays here, marked
superseded, with the number of the one that replaces it.

## Language

**D001. A CΔ program is a valid C# program.** Roslyn reports no error on it. This gives every C#
editor, formatter, refactoring and analyzer to CΔ for free, and it is what "no new symbols" means
in practice.

**D002. Missing meanings come from intrinsics, attributes and reused C# names, in this order of
preference: an existing C# name with that meaning, a CΔ attribute, a CΔ intrinsic.** Examples:
`DllImport` for externs, `Unsafe.SkipInit` for undefined, `[Export]`, `Defer`.

**D003. The subset checker is an allowlist.** New C# versions add nothing until reviewed.

**D004. No user code can make syntax call user code invisibly.** Properties, indexer setters, implicit
conversions, events, finalizers and `Deconstruct` are removed. The corelib declares such members
because Roslyn needs them, and the compiler implements them as intrinsics. Exceptions kept:
`using` (the keyword announces the `Dispose` call), interpolated string handlers (the `$`
announces the formatting calls), operators and explicit conversions on user types (D143),
indexer getters (D150), and getter-only static abstract properties with their implementations
(D153).

**D005. `static class` is the module.** C# requires functions to live in a type; a static class
has no instances, so keeping it costs no object model.

**D006. Fields are always public.** No encapsulation of data.

**D007. Structs use C layout by default.** It is already the C# default for structs, and it makes
every struct C compatible.

**D008. `ref T` is the non-null single-item pointer, `T*` the C pointer, `Span<T>` the slice.** All
three exist in C# with these meanings.

**D009. `Span<T>` and `ReadOnlySpan<T>` are ordinary structs, not `ref struct`.** Slices must be
storable in structs. Escape checking for them is limited to obvious stack escapes (`CD2006`).

**D010. `Span<T>.Length` is `int`.** C# semantics, index and range support depend on it. The cost is
a 2^31 element limit per slice.

**D011. Text is UTF-8 bytes. `string` exists only as a constant.** A literal converts to
`ReadOnlySpan<byte>` and to `byte*` (NUL-terminated). This is the one place where CΔ defines what a
C# construct is in memory, because C#'s answer (a UTF-16 heap object) requires a runtime.

**D012. Integer arithmetic has three contexts, as C# has: default, `checked`, `unchecked`.** The
default context is illegal behavior on overflow (checked in safe modes), the choice C# already
leaves to a build option. `unchecked` wraps, `checked` always traps.

**D013. Build modes are Debug, ReleaseSafe, ReleaseFast, ReleaseSmall.**

**D014. No exceptions; errors are `Result` values.** Error sets are enums; error identity is the
member name across the program; codes are assigned globally by the compiler.

**D015. `Try` is an intrinsic extension method that returns from its caller: `r.Try()`.** C# has
no expression that can, and `try` is taken. Its name states the control flow. It is postfix, as
`Catch` is, so a chain reads in the order it runs instead of nesting calls inside out, and the
operation comes first with the propagation after it. A postfix `?` would be lighter but is not C#
syntax, so Roslyn could not parse it, and `!` keeps its operand's type; a method name of the
corelib is CΔ's own, so no version of C# can give it another meaning.

**D016. `throw` survives only as `throw Panic(...)` and `throw Unreachable()`.** It gives the
noreturn flow analysis of C# for free.

**D017. A discarded `Result` is an error.**

**D018. Unused locals and unreachable code are errors.** The corresponding Roslyn warnings are
promoted.

**D019. Generics are always monomorphized and type-checked once, by C# rules.** Duck-typed
generics would break D001.

**D020. Interfaces have three uses: constraint (static dispatch), `Dyn<I>.Of(ref x)` (fat
pointer), and `[Union]` (tagged union by value).** The implicit struct to interface conversion
exists only for `[Union]`, where its C# meaning (a copy) is kept without the heap.

**D021. Delegates are values of two pointers (function and context), never multicast.**
Capturing lambdas capture variables by reference into a stack frame struct; escaping the frame is
the programmer's responsibility except for the direct escapes `CD2002` rejects.

**D022. Comptime is CΔ code interpreted over IR with target semantics.** Static initializers always
run at comptime; there is no static initialization at run time. The std relies on it for what .NET leaves to run time: a format specifier, literal in every
interpolation, is checked against its type when compiling, and Unicode tables are computed from
the Unicode data files read with `Embed`, so no generated file is kept and no table is built at
startup.

**D023. Comptime does not create types or declarations; Roslyn source generators do.** Roslyn
must see every declaration before comptime runs. A tool outside the compiler sees no semantic
model and no IDE; an incremental generator sees both and already runs in the IDE, because a CΔ
project is a C# project. `cdc` runs a project's generators as the IDE does, and their output is
CΔ checked like any other source. A generator writes declarations and comptime computes what can
be computed from `TypeInfo`. The repository and the SDK use them where a name must exist:
`CDelta.Diagnostics` from the registry of `diagnostics.md`, so the normative table is the only
place a code is added; typed fields for build options, so their names are checked by C#; and
later, a member per asset file.

**D024. `#if` is kept for build symbols only.** Roslyn type-checks every branch of a comptime `if`,
so code that only exists on one platform needs `#if` or a per-OS file.

**D025. Panics do not unwind and run no `Defer`.**

**D026. The language never allocates.** Every allocating std function takes an `IAllocator`.
Where allocating is the purpose (an allocator's `Alloc`, `Create<T>`, `Dupe`, `EnsureCapacity`),
failure is a `Result`; where it is incidental to another operation (`List.Add`, `Insert`,
`StringBuilder.Append`, a growing `Dictionary`), failure panics, as an unhandled
`OutOfMemoryException` ends a C# program. Memory rarely runs out where most code runs, so making
every growth fallible is noise; code that must survive reserves first, after which `Add` does not
allocate, and `AllocationPanics` set to `Deny`, the default on `freestanding`, makes every call
that could panic a compile error.

**D027. Imported C declarations keep their C names.** Idiomatic renaming is the job of projection
backends, not of the import.

**D028. `[Import]` is an attribute on a `static partial class`, not an expression.** An expression
cannot introduce declarations that Roslyn must see.

**D029. Imports are per target.** The C frontend reads headers for the build target, as the C
compiler will.

**D030. C function-like macros are not imported automatically; `[CMacro]` declares them, in
every form.** A macro has no type, so its signature is written by hand, but no shape is out of
reach: a `ref` parameter is the lvalue the macro writes, a `void` one is a statement, a generic
one is instantiated like any generic with each expansion checked by the C compiler, and a
template spells the macros that take types or are not shaped like a call. Macros that declare
need nothing, since the header is read after preprocessing.

**D031. Exported signatures use only C types.**

**D032. `char` keeps its C# meaning, a UTF-16 code unit.** It is rarely useful in CΔ, and changing
it would break D001's promise that kept constructs mean what C# says.

**D033. User-defined operators are removed, including on generic math interfaces.** Generic
arithmetic works on primitives through corelib interfaces.

**D034. Fixed-size data uses `[InlineArray]`, `fixed` buffers, `stackalloc` and `static readonly`
arrays.** C# arrays are heap objects; only the static form has a static equivalent.

**D035. Overloading, optional parameters and named arguments are kept.** They are resolved at
compile time and hide no control flow.

## Compiler

**D101. Roslyn is the C# frontend.** Parsing, binding, checking and control flow lowering are
Roslyn's; the frontend lowers Roslyn's `ControlFlowGraph`.

**D102. Delta IR is a typed CFG over named locals, not SSA.**

**D103. Frontends, core, backends and projections are separate projects, with dependencies
enforced by references.** Backends and projections see only IR. A backend receives the final IR,
bodies included, and compiles the whole program to a target; a projection reads only the
declaration layer (D168) and writes declarations in another language so that code there reaches
a surface: the import stubs, the CΔ and C# projections, Zig and plugins. Their inputs, guarantees
and users differ, so they are named apart: `CDelta.Projection.CSharp` and `CDelta.Projection.Zig`,
over the shared `CDelta.Projection`.

**D104. The first backend generates C11, and the C compiler does all optimization and code
generation.**

**D105. One translation unit per program, plus a second with what needs libc headers.** The
program's unit includes no header that declares functions, so `[DllImport]` prototypes never
conflict with libc's (D129).

**D106. Every computed layout is asserted in the generated C.**

**D107. libclang reads C, through ClangSharp until the port of D119.** It also answers sizes, offsets and constant
values; nothing of C is reimplemented. ClangSharp is only the binding of `Frontend.C`: the raw
layer of the C# projection is written from the IR, as the import stubs are, since a second reader
of the header could disagree with the IR and would not see its annotations. What .NET adds is
`LibraryImport` with the library name, accessors for bit-fields, and a C shim built with the
package that exports the `static inline` functions and call-like macros P/Invoke cannot reach.

**D108. The platform's C compiler builds for the host; `zig cc` is the provider of cross
compilation**, because it carries the C libraries of every target in one download. A user who
never cross-compiles never needs Zig, and only one provider knows about it, so it can be replaced
by clang with sysroots or by toolchain packs. `Debug` builds of the host on `x86_64` Linux compile with tcc, first in
`auto`: compiling the generated C is the largest share of a rebuild, tcc does it an order of
magnitude faster, and it optimizes nothing, so `ReleaseSafe` keeps the optimizing compilers.

**D109. The project file is an MSBuild SDK-style `.csproj` using `CDelta.Sdk`.** IDEs open it, NuGet
distributes packages, MSBuild orders builds. The target is the property `CDeltaTarget`: MSBuild reserves `Target`, the names .NET
already uses (`RuntimeIdentifier`, `PlatformTarget`) carry other meanings, and the `CDelta`
prefix, as in `CDeltaEdition`, marks a property no other SDK defines.

**D110. Compilation is whole-program from sources.** Packages ship sources plus a reference
assembly for the IDE.

**D111. The same analyzer runs in the IDE and in `cdc`.**

**D112. `cdc` runs out of process from MSBuild.** MSBuild carries its own Roslyn.

**D113. The compiler is deterministic: identical inputs give identical C.**

**D114. The IR has one text format, printed and parsed, used for tests and dumps.**

**D115. kabic becomes the C frontend's tag reader plus projections, then is archived.**

**D116. The compiler is ported to CΔ, except a .NET host.** The host keeps what needs Roslyn or
MSBuild: `Frontend.CSharp`, `Frontend.CSharp.Rules` and `Build.Tasks`. Every other project is
written in C# until M7 and then ported to CΔ one component at a time. Writing the compiler in the
CΔ subset from the start is rejected: `Try`, `Defer` and spans as fields cannot run on .NET, and
the subset still changes before M7.

**D117. The IR is the boundary between the host and the native compiler.** The host lowers to IR
and passes it to the native core, a CΔ library with an `[Export]` C API that the host calls through
`[DllImport]`. The IR gains a binary format for that call. The text format of D114 stays the
format of tests and dumps.

**D118. Portable projects are written in a data-oriented style from the start**, so that porting
them is mechanical: structs and integer indices into arenas instead of object graphs, errors as
values, no exceptions for control flow, no LINQ, no reflection, no `async`.

**D119. The ported C frontend imports `clang-c/Index.h` with `[Import]`**, replacing ClangSharp.

**D120. The MVP is M0 to M3 plus a minimal C import, before generics.** Reading C is the reason to
pick CΔ, and command line tools over C libraries need no user generics: results, spans and
optionals are IR types.

**D121. The IR in memory is interned tables of structs addressed by integer ids, and every
declaration has a unique key.** It follows D118 and makes type equality an id comparison.
Integer constants are 128 bits, the widest IR integer.

**D122. Diagnostic messages are fixed per code; details go in notes.** The registry test can
then compare messages exactly, and `CDelta.Diagnostics` needs no Roslyn.

**D123. The compiler is single-threaded until M9.** Determinism is designed for parallelism,
which is an optimization.

**D124. Target data is a fixed table in the core, checked against clang by tests.** The core
knows no C compiler.

**D125. CI is `eng/ci.sh` in the distrobox `dev` until the repository has a remote.** Foreign tier
1 targets run under `qemu-aarch64` and `wine`.

**D126. A handled error removes its entries from the error return trace.** `Catch` and `TryGet`
save and restore the trace length, so a trace shows only the error in flight.

**D127. Implementation follows the documents and never decides design.** A gap or a conflict in
the documents is answered by a change to the documents, and the affected work waits for it.

**D128. `stackalloc` has only its pointer form.** Roslyn converts `stackalloc` to a span only when
the span is a ref struct, and spans as fields of ordinary structs (D009 and the slice model) matter
more than that shorthand. A span over stack memory is `new Span<T>(p, n)`; constant data on the
stack uses collection expressions.

**D129. The prelude takes from libc only two functions, in their own translation unit.**
`cd_libc_write_stderr` and `cd_libc_abort` live in `<PackageName>.libc.c`; the rest of the prelude
is plain C and builtins. A `[DllImport]` whose name an imported header declares uses the header's
declaration.

**D130. A build from files has the directory of the first file as its package root.** Display
paths of its sources are relative to it, with `..` segments when a file is outside it.

**D131. `ref`, `in`, `out` and `this` are pointer-typed parameters with a mode in the IR.** The
IR makes every indirection explicit; the mode remains for diagnostics and projections.

**D132. Pointer arithmetic and comparison are `binop`s on pointers, scaled as in C, with no
check.**

**D133. Every IR array value is a wrapper struct in C**, so arrays assign and return; only
imported structs keep C array fields.

**D134. Bit-fields record their bit offset.** Comptime and projections need the exact position;
the C compiler still lays them out and the catalog test compares bit offsets with clang.

**D135. Misaligned explicit field offsets are valid and packed in C; references to such fields
are rejected (`CD2008`).** C headers contain packed layouts, and a misaligned reference would be
illegal behavior that is always wrong.

**D136. `const` declarations take any visibility; every field is public.**

**D137. Stack memory of constant size outside loops is a function-wide array local; otherwise an
`alloca` rvalue.** Each `stackalloc` evaluation gets new memory, as in C# (D156); a collection
expression reuses one storage, as Roslyn's inline array does. `alloca` names its initialization
so Debug can fill it.

**D138. Slicing is one IR rvalue over a slice or array place.** It never copies an array, gives
the core one place to check bounds, and replaces the `array.slice` cast.

**D139. An optional's payload is variant `0`, and every read of it is checked in safe modes.**
The core does no flow analysis to elide checks.

**D140. The generated C silences GCC's built-in declaration mismatch in the file itself.**
`[DllImport]` prototypes keep the IR's types, the ABI is the same, and the C file stays
compilable without toolchain flags.

**D141. The development environment grows as the documents need.** A missing tool is added to
`eng/setup-dev.sh`; tests and checks are never weakened to fit what the container has.

**D142. No garbage collection or automatic reference counting in the language or the std.**
Automatic strategies need hidden calls or a runtime, and their explicit versions remove no work.
Arenas and pools with handles remove the work instead, and are the std's answer; a conservative
collector can only be a package, behind `IAllocator`.

**D143. User types declare arithmetic, bitwise and comparison operators and explicit
conversions.** An operator on a user type is visibly an operation on that type, receives nothing
but its operands, and returns a value, never a `Result`: it can neither allocate behind the
caller's back nor fail silently. Forbidding operators would force every numeric type (vectors,
matrices, fixed point, colors) into the compiler as intrinsics, which does not scale. Implicit
conversions stay removed because nothing in the text shows the call; `true`, `false`, `++`, `--`
and compound assignment operators stay removed to keep one spelling.

**D144. `delegate*<...>` is the C function pointer.** CΔ has no managed code, so C#'s managed
and unmanaged function pointers mean the same thing; the plain form needs no
`[UnmanagedCallersOnly]` on callbacks. The unmanaged form remains only to name a non-default
calling convention.

**D145. Errors are symbolic values in the IR; enums become errors through casts by member name.**
The frontend cannot know the program-wide numbers, and an enum's declared values are not error
codes, so the IR names errors until the core numbers them. A `result` is read with the same
projections as an optional, and every read is checked in safe modes, leaving the redundant test
after a branch to the C compiler.

**D146. No borrow checker; memory safety help is opt-in and lives outside the compiler.** A
borrow checker needs move semantics and lifetime syntax that C# lacks, and an optional one
proves little. Roslyn's ref safety on `ref struct` types gives checked views for free, an
analyzer package gives lints, and the debug allocator and pools catch the rest at run time.

**D147. The std grows by projecting C libraries that meet CΔ's rules.** Projection lets a small
std close the largest gaps left by the BCL with mature code. A library qualifies only with a
permissive license, allocation through per-context hooks, no hidden global state, errors as
return values and reentrancy; otherwise it gives nothing over `[Import]`. Modules needed at
comptime, on freestanding targets or generically stay CΔ.

**D148. `string` is UTF-8 text: a corelib struct of pointer and length.** Text is too common for
`ReadOnlySpan<byte>` and free functions; Roslyn accepts a struct `System.String`, so CΔ keeps C#'s
own name, literals, `==`, `switch` and `foreach` with no class, no GC and no hidden allocation.
Bytes are reached through `Bytes` and `Slice`, never through C#'s `Length` and indexers (D156); characters are `Rune`, and
`char` remains only for constants. Positions and counts in text live in `s.Bytes`, never on
`string`: C# counts UTF-16 units and CΔ UTF-8 ones, so any accented letter would make the same
member give another number. Members that expose no unit (`StartsWith`, `Split`, `Trim`, `==`)
behave as in C#, and `EnumerateRunes()` keeps its BCL name and result.

**D149. Std types take the BCL's names when they keep its meaning.** `Dictionary`, `HashSet`,
`Queue`, `Stack`, `StringBuilder`, `Random`, `Stopwatch` are structs over explicit allocators, but
a C# programmer finds them where expected (D002).

**D150. User indexers have a getter only, by value or by `ref`.** `x[i]` reads as element access
of a type the reader sees, like an operator; a setter would hide insertion, and insertion
allocates. A collection whose C# indexer setter inserts, as `Dictionary`, gets a value getter, so
the assignment does not compile.

**D151. Iterators are struct state machines generated by the frontend.** They give lazy sequences
without allocation; the result stays a concrete value because an interface value would need
boxing.

**D152. Concurrency is a library: an `IIo` interface passed like an allocator.** Code written
against it runs blocking, on threads or evented, as its caller chooses, so functions are not
colored. In order: `Std.Io` with a thread pool backend, no compiler work; an evented backend over
fixed-size stacks (a fixed stack needs no garbage collector, a growing one does); and only if
still needed, `async` and `await` as the iterator transform, with struct task types, frames as
values that never move once started, and allocation only at spawn. No runtime, no hidden
allocation. Tasks are structured: a `Task` lives in a `using` declaration, which cancels and
waits on every exit, the error returns of `Try` included, and `CD2002` keeps a value holding a
capturing lambda in its frame, so tasks capture freely with no collector. A task that is not
waited takes a `static` lambda and a copied state; a task's slot, taken at spawn from the
`IIo`'s allocator, is its one allocation. The std has the whole set under the .NET names
(threads, atomics, locks, tasks, data parallelism, channels, concurrent collections), with only
the `IIo` parameter and `Result` new; the primitives sit on the OS, and schedulers, deques,
channels and queues are CΔ. Evented stacks are carved from one reservation of address space and
committed on touch, as the virtual arena does (D174); guard pages are on by default and can be
turned off for scale, since each one splits the mapping the kernel counts. Scheduling steals by
default and is per core for servers, and io_uring is used in batches with registered buffers, which
is where servers in C gain their speed, not in the language. `CD1012` and `CD1015`
name what to write instead of `async` and `lock`.

**D153. A struct may implement getter-only static abstract properties.** Generic math names
static values as properties (`T.Zero`, `AdditiveIdentity`); without them a user type could not
implement the numeric interfaces. A static property is not read as a field of a value, so the
reason properties are removed does not apply; instance properties stay removed.

**D154. LINQ is a std module of lazy struct queries.** Each operator is a struct over its source,
so a chain is one value on the stack with no interface and no boxing; only the terminals that
need memory take an allocator. Query syntax stays removed, one spelling per meaning. `CD2002`
follows a capturing lambda into the values that hold it, so a query cannot escape its frame.

**D155. Top-level statements are kept.** Short programs and scripts are a real use, as `cdc run
file.cs` shows. C# makes them return only `void` or `int`, so `Try` goes through
`Std.Process.Run`, and the implicit `args` array is rejected.

**D156. No silent divergence from C#.** A kept construct behaves as in C#, or the difference
stops compilation; at run time CΔ differs only where C# would throw, by panicking. A familiar
name with a different behavior is worse than a missing one. So `string` has no byte `Length`,
`Dictionary` has no inserting indexer, integer to enum conversions are unchecked, `stackalloc`
gets new memory per evaluation, loop captures that would differ are rejected (`CD2009`), and the
default arithmetic context wraps when checks are off instead of being assumed not to overflow.

**D157. CΔ can do anything C can, at worst through an explicit form.** Not being specialized
means no closed door: freestanding code, vendor HALs, interrupt handlers, inline assembly, SIMD,
linker control. Every capability is listed in [language/c-parity.md](language/c-parity.md); a
missing one is a design gap.

**D158. Build speed is a requirement, measured in CI.** A warm compiler server, the generated C
split by module with cached objects, and a NativeAOT `cdc` remove most of the latency of a
rebuild. If the spike shows that MSBuild is what keeps the .NET SDK required, a reader for the
subset of the project file that [language/modules-build.md](language/modules-build.md) defines,
falling back to MSBuild for anything else, is a candidate; a build language of CΔ's own is not.

**D159. Debugging shows CΔ, not the generated C.** The IR knows every type, error name and union
member, so the build writes formatters for GDB, LLDB and Visual Studio from it.

**D160. Hot reload and the DOM are planned directions.** Both fit without a runtime: reloading a
shared library whose state lives in its host, and a projection for JavaScript glue. Hot
reload is part of M8, because it decides whether CΔ is a good language for game code.

**D161. Editions per package, meeting in Delta IR.** CΔ follows C# as it evolves without
splitting its ecosystem: each package keeps the C# version and CΔ rules it was written for, the
compiler supports every past edition, and packages of different editions form one program
because each is its own Roslyn compilation. CΔ's own rules change incompatibly only at a new
edition, with code fixes to migrate; the std only grows. 1.0 comes after months of real use, not
after a milestone, and is a reset: nothing from the 0.x releases is carried into it. Editions
follow every C# version, with no preview and no long-term edition, because staying current is
the point; the compiler runs on a long-term .NET (D202), which is independent of the C# version it
binds.

**D162. CΔ packages depend on each other as source; there is no CΔ ABI.** Monomorphized
generics, comptime and cross-package inlining need the bodies, and CΔ's own types have no C form
worth freezing. Binary distribution goes through the C ABI and the CΔ projection; the
object cache keeps rebuilding dependencies cheap.

**D163. Toolchains are installed per target on request, from a pinned list.** Mature cross
toolchains exist per target (wasi-sdk, the Arm GNU toolchain, llvm-mingw); `cdc toolchain install`
fetches the right one by hash, so no single toolchain is a dependency of CΔ.

**D164. Dependencies come from NuGet or from a URL with a hash.** NuGet carries published CΔ
packages with versions, a package type and lock files; `CDeltaFetch` carries anything else, as
`zig fetch` and CMake's `FetchContent` do: an archive or a git commit fixed by its hash, built
as a CΔ package or by a recipe for C. A C library becomes a one-line dependency without being
republished. A package may also carry an annotation manifest (D170) with the facts of a C
library, beside a `CDeltaFetch` recipe that builds it or alone, for a library of the system; one
publication then makes the library idiomatic in every projection. The packages of common
libraries come from one community monorepo, where anyone corrects a fact by a pull request and
the repository publishes each package to NuGet, so facts outlive the author who wrote them.

**D165. A CΔ library is a plain C library to C consumers.** Binary outputs come with CMake and
`pkg-config` files; the C source output comes with a `CMakeLists.txt`, so a C project uses a CΔ
library with no CΔ tooling installed.

**D166. CΔ evolves from kabic; it does not port it.** kabic was designed for another context, so
each of its pieces is evaluated against CΔ's design and redesigned or dropped. Its code and
tests are a source of cases, and neither its output nor its manifest format binds CΔ.

**D167. Projections can be plugins in any language.** As `protoc` does, `cdc` hands the
declarations and analyses to an external program over standard input and writes what it returns,
so each language's community writes its own backend in its own language.

**D168. The declaration layer of the IR is the stable interface; bodies are internal.** Plugins
and projections need declarations; nothing outside the compiler builds bodies yet, so freezing
them would only slow the compiler down.

**D169. Delta IR knows no language runtime; a frontend brings its own.** Reaching everything C
reaches is enough to express any runtime written in C, so a language with a collector or
exceptions compiles through the IR with its runtime's sources, as Nim compiles its runtime with
its programs. The IR gains only what runtimes need from C (frame addresses, guaranteed tail
calls, assembly), never a model of one language.

**D170. Annotations are language-neutral facts on IR declarations.** What enriches a C header
for C# today enriches any frontend's declarations for any backend: the vocabulary is defined on
IR concepts, and a manifest names declarations by IR key, so neither end is tied to C or to C#. The vocabulary comes from a clean room aimed at the CΔ
projection: projections of real APIs written by hand without kabic's output, each fact becoming
an annotation only if it also means something in C#; how a language shows a fact is policy of its
projection, never IR. CΔ comes first because CΔ consumes it, and the C# projection is its shape
with the std swapped for the BCL, so code over a library looks alike in both.

**D171. The IR grows by need, always lowerable to C, with dialects for single languages.** Higher
constructs save frontends from repeating lowerings and keep meaning for comptime and projections,
but each one costs every component of the compiler; so none enters without a frontend that needs
it, a C lowering and an interpreter semantics.

**D172. C++ and other languages are consumed through C, never through their own ABI.** A
generated `extern "C"` shim lets the C++ compiler resolve mangling, layout and exceptions; an
importer of a language's own interface metadata turns its C ABI into rich declarations. Either
way the result is ordinary IR declarations, so every backend and plugin serves them.

**D173. CΔ's ecosystem is every library reachable through the C ABI.** A new language needs
years to grow an ecosystem; CΔ inherits all of them by wrapping instead of rewriting. Its own
work concentrates on what wrapping cannot give: annotations and projections that make a foreign
library feel native. A large framework that fails the std's criteria (its own event loop,
allocator or global state) is not rebuilt to meet them: it is projected as it is, in a package
outside the std, and its rules are accepted at its boundary. CΔ adds on top only a thin layer
where comptime gives what the library lacks, such as routes or bindings checked when compiling.

**D174. The std has a virtual arena.** Reserving address space and committing it as it is used
gives a buffer that grows without moving and a scope freed in one store, with no new language
concept: it is one more `IAllocator`.

**D175. Flat data with offsets instead of pointers is a std library, later.** Offsets make data
copyable, position independent and serializable with one copy; they need generics and `unsafe`
only, so they wait for a program that needs them.

**D176. Comptime reflection walks fields and methods.** A loop over a comptime-only value is
unrolled, the folding of conditions extended to loops, so code that runs at run time walks a type
field by field with each description a constant. Methods bind to delegates through
`As<TDelegate>()`, whose type is a type argument, so C# type checking holds; the compiler checks
that the signatures agree, and a `void*` parameter adapted by a thunk lets a table dispatch over
methods whose types it does not know. Finding behaviours by name or attribute is comptime's, not
a generator's.

**D177. A type test on a type parameter folds through type constants.** It needs no comptime
interpreter: `typeof(X)` is a constant of type `comptime.type` that instantiation substitutes like
any type, `==` and `!=` on two of them are a `binop` that constant folding resolves, and
`value is int i` on a `T` is a `branch` on that `binop` whose taken side binds `i` with
`cast bitcast`, the other side removed before any stage checks it.

**D178. The three uses of an interface share one path in the IR.** A `union` names the interface
it came from, as a `dyn<I>` does through its type; every member gets an `Impl` like any
implementer, so default methods and constraints take the same path; and a call on a union value
is its own callee, `union(Operand, method)`, never a `dyn`: a table read at run time and a
`switch` on the tag are different operations. Its operand points at the union, so a method that
mutates its struct mutates the member held in the union, as a mutation through a C# interface
changes the object it holds. The methods of an interface are indexed bases first: each base in
`extends` order with its own bases before it, depth first, a base reached twice kept only at its
first position, then the interface's own methods, so the table of an interface begins with the
table of its first base, the layout a C programmer writes by hand. A default method body is one
generic function over the implementer, `Self`, listed by every `Impl` that does not override it,
so it is compiled once per implementing struct by instantiation and serves the three uses alike.
Its receiver follows C#, where a generic call on a struct reaching a default method boxes a
copy: a `constrained` call that resolves to a default passes a copy of the receiver, unless the
receiver is already the `this` of a default; a `dyn` passes the object it points at, and a union
the member it holds.

**D179. Code reaches the error return trace only through `PrintErrorTrace()`.** The intrinsic
writes the trace block to standard error, so `Std.Process.Run` and a `[PanicHandler]` report an
error as a failing `Main` does with no case of the compiler for them. The trace is per thread
where libc gives threads, and one global without libc, where there is no thread-local storage to
rely on; an `[Interrupt]` handler saves and restores its length, so an interrupt never changes the
trace of the code it interrupted.

**D180. A CΔ library is laid out and versioned as an installed C library.** Its output is a
prefix (`include/`, `lib/`, `bin/`, `lib/cmake/`, `lib/pkgconfig/`), so `find_package` and
`pkg-config` find it with no configuration, and it is versioned by the property `Version` as C
libraries are: a shared library carries the major version in its soname, so a consumer never
loads an incompatible one. The export header names nothing of CΔ's own: an exported struct or
enum carries its C name in the IR as an exported function does, the guard is derived from the
package name, and function pointer types are spelled in full instead of through generated
typedefs, whose names would change with unrelated edits.

**D181. A C macro is a function of the IR with linkage `c.macro`.** The linkage carries the
macro's name or template, and the function is called `direct` like any other, so generics,
instantiation and the backend take their usual path for every `[CMacro]` of D030. An object-like
macro of a constant address is such a function with no parameters, so a read of its field is a
value and never a place, and the field's address does not exist (`CD6012`).

**D182. Each capability of C parity lowers to what C already has.** `[Align]` lowers to
`_Alignas`, `[NoAlias]` to a `restrict` parameter, `[Interrupt]` to the target's interrupt
attribute for a kind the target has, `[Section]` to the section attribute, kept when nothing
refers to it, and `[Weak]` to a weak definition, through `/alternatename` on MSVC. `[Naked]`, whose
body is only `Asm`, waits for `Asm`. Against CΔ code a weak export is replaced in the compiler,
since the whole program is known and one C translation unit cannot hold a weak and a strong
definition of one name; only against C does weakness reach the linker. `[Weak]` replaces the
enum of `[Linkage]`, whose `Strong` was the default and whose `Internal` is what every symbol not
exported already is.

**D183. Doc comments are text, and doc tags wait for the clean room of D170.** No doc tag is read
before the clean room records the vocabulary, since a tag read early would fix a syntax the clean
room has not chosen. A doc comment itself is not an annotation but text, carried as the attribute
`cdelta.Doc`, so the C import, the export header and the IDE show it today.

**D184. A single file is a file-based program.** The directives C# 14 parses in file-based
programs give it properties, packages and references, the properties `CSource`, `CIncludeDir`,
`CDefine` and `NativeLibrary` its C, and `#!/usr/bin/env cdc` makes it a script. Through
`#:sdk CDelta.Sdk` the same file opens in the IDE and runs under `dotnet run`, with no syntax of
CΔ's own, and `cdc` caches its output, so a script that did not change runs at once.

**D185. C code comes from three places, linked as the reference nearest the root says.** The
package's own C items, the sources of a dependency, or a library compiled elsewhere. A
`SourceReference` replaces the `CDeltaFetch` of D164: sources at a URL fixed by their hash, or
vendored at a `Path`, built as a CΔ package or by a recipe; no build system of the library runs,
and the headers it would generate come from its own templates through `CConfigHeader`. Package
managers and build systems of C enter as dependency providers, packages of MSBuild targets from
the community monorepo that add an installed prefix or write a recipe, as a provider for CMake
does from CMake's file API; the SDK knows none of them, and a library with a `CMakeLists.txt`
needs no hand-written recipe. `Linkage`, `Static`, `Dynamic` or `System`, is chosen by the
reference nearest the root, as NuGet chooses versions, and everything else is a fixed rule:
include directories and defines reach dependents, flags stay private, a static `pkg-config`
library brings its private libraries, and a shared library found outside the system's
directories travels next to the output. A shared library carries only C, since CΔ code is always
compiled into the output (D162). Nobody writes a hash: `cdc add` writes any dependency, `cdc deps`
shows which reference decided each, and `cdc recipe` drafts a recipe from the content.

**D186. A C project moves to `cdc` unchanged, and a CMake project adopts CΔ without moving.** A
package may be C alone, with its entry point at the C `main` and its public headers as `CHeader`
items, and its C sources see the export header, so CΔ replaces its C a file at a time. A CMake
project builds a CΔ package through `cdelta_add_library` of the CMake package shipped with
`cdc`, so adoption never starts by replacing the build system.

**D187. M6 to M10 hold what the language and its self-hosting need, and the rest goes to the arcs
of M11.** The first version of the std is what the samples and the compiler of M10 need, and the
rest follows with parity with the BCL. Dependencies keep source references with recipes, system
libraries through `pkg-config` and the linkages `Static` and `System`; config headers, `Dynamic`,
dependency providers, C projects and file-based programs are arcs. Build speed is an arc of its
own, measured on a corpus of stress programs before it is optimized, and the compiler stays
single-threaded until it, in place of the M9 of D123. M8 is the CΔ projection with the
annotations of the clean room; the C# and Zig projections, plugins, KernelEngine and hot reload
are arcs, in place of the M8 of D160. M9 keeps GCC and the differential test of toolchains, while
MSVC, tier 2 and the rest of C parity are arcs. A portable project an arc adds is written in CΔ
from the start.

**D188. An interface value is made with `Interface<I>.Of(ref x)`.** It replaces the `Dyn<I>.Of`
of D020, which named a mechanism a C# programmer does not know and reads like C#'s `dynamic`; the
new name says what is made, a value of the interface, from `x`. Only interfaces are made this way,
so the name never stretches to anything else. The IR keeps its `dyn` type, the compiler's name for
the mechanism.

**D189. Tests are methods beside the code or in a test project, and assertions panic.** A
`[Test]` lives in the package it tests and sees its private members, or in a package with
`IsTestProject` that sees its public surface, as C# programmers expect. `Assert` keeps the names
of xUnit and panics with the values and the line of the call, in place of `Expect` functions
returning `Result`, since each test already runs in its own process. `[Theory]` takes its cases
from `[InlineData]` and `[MemberData]`, `[Test(Panics = ...)]` expects a panic, `Testing.Executable`
and `Testing.TempDir` serve integration tests, and `cdc test --target` runs on the target's
runner. A reference with `Test="true"` is bound in every build but brings its C only to test
builds, so a helper package of tests never reaches the program. Substitutes of interfaces come
from a package outside the std, `CDelta.Testing.Substitutes`. The compiler's own unit tests move
into the files they test as each component becomes CΔ in M10.

**D190. Gaps close by projection first, then by the std or an official package.** Three levels
answer what C# programmers reach for, each with its parity document: the std for the BCL, the
official packages `CDelta.<area>` for the packages outside it, from Microsoft or the community, and
the projections `CDelta.Native.<library>` for the bindings of native libraries. The package name is
the root of its namespace. Official packages live in an official monorepo with the dependency
providers, in place of the community monorepo of D185; projections live in the community monorepo of
D164 and depend only on the std, while an official package may build on a projection. Since a
projection of a C library that does the job takes no design, it fills a gap of the std or of the
official packages partially at once, and the parity row says so until the std or the package answers
it, often over the same projection.

**D191. Every package of the project is under the prefix `CDelta.`, reserved on NuGet.** The
official packages and the projections, under `CDelta.Native.`, are published by the CI of their
monorepos from the project's account, so contributors change them by pull request and no other
publisher can take a name that looks like theirs. The .NET tool is `CDelta.Cli`, since the id
`cdelta` already belongs to another package; the command it installs is still `cdc`.

**D192. Only exports and two libc helpers are external symbols, and a package name has one form.**
Every package is compiled into one translation unit, so every name that is not an export is `static`
in it, and two CΔ static libraries link into one C program; splitting the unit later must keep it
so, by linking the units of a package into one object with local internal symbols. The libc helpers
of D129 live in another unit and keep external linkage, so their names carry the package. A
`PackageName` is limited to what linker flags, `pkg-config` files and package ids accept, a name
derived from a file or directory is coerced into that set instead of rejected, so `cdc my-tool.cs`
keeps working, and where the name reaches C it is written with the injective `_xHH` escape of the
backend, replacing the guard of upper case and `_`, under which `my-lib` and `my_lib` collided.
Exports and the C of static dependencies stay external, as in C: two outputs that carry one such
dependency collide, and the fix is `Dynamic` or `System` linkage for it.

**D193. M11 is a review of everything built, fed by findings recorded since M7, and the arcs of D187
move to M12.** After self-hosting, the design, the decisions, the choices and the implementation are
evaluated together by the criteria of a quality review and refactored, the documents, decisions,
diagnostic codes and every name a user sees as much as the code, before any arc extends them, since
the compiler of M10 is the first large program that tests the design by use and an arc built on a
flaw multiplies it. The review starts before M11: every defect or friction met from the std of M7
on, and above all while porting in M10, is recorded when met and left as the documents say unless it
blocks, so the port does not chase a moving design and what use teaches is not lost by the time M11
starts. Its acceptance records that every layer was reviewed and every finding ended in a commit or
a decision, and adds measures with thresholds fixed from what M11 measures. Each arc of M12 ends
with the same review scoped to what it changed, and 1.0 is declared after M11, since a design change
found later costs an edition.

**D194. A panic flushes C's buffered streams before its message, in every build.** CΔ's own streams
write without a buffer, but C code a program links may write through `stdio`, and `abort` discards
what is buffered, so the libc helper that writes to standard error calls `fflush(NULL)` first.
Flushing only in test builds is rejected, since a test would then show output the real program loses
when it panics; a flush that faults on corrupted state loses the message, which the process was
losing anyway.

**D195. The SDK runs `cdc` with `Exec`, and `CDelta.Build.Tasks` is removed from the host projects
of D116.** `cdc` reads the project itself and prints diagnostics in the canonical format `Exec`
already reports, so a task assembly adds an MSBuild package pinned to one SDK, a `netstandard2.0`
assembly loaded into every MSBuild and IDE process, and nothing a build needs.

**D196. The IR has a table of packages, and every source declaration belongs to one.** Each package
is its own Roslyn compilation, so two packages may declare one full name, as C# assemblies may, and
only the export header of the root package is generated; both need the package in the IR, not in a
flag or in keys made unique only where they collide, which would rename declarations when an
unrelated package is added. The corelib is a package of the table; tuple structs, whose identity is
their structure, and C and synthetic declarations belong to none. A key is unique within its
package, references to other packages are written `<PackageName>::<Key>`, since keys already contain
`/`, and C names and caches hash the qualified key of every package, the root included, so they do
not change with the package being built.

**D197. Exported types of dependencies reached by root exports are declared in the header, each in a
guard of its own with the major version.** Rejecting them would forbid a library from using the
types of its own dependencies in its API, and including the dependency's header has no header to
include, since the CΔ code of every package is compiled into the output. A guard per type lets two
headers carry one type, and the major version in it makes an incompatible pair fail to compile
instead of mixing layouts.

**D198. The std's signatures are derived from .NET by fixed rules, the rest are written in std.md,
and baselines show every change.** Writing every member by hand would copy .NET with noise, and
letting the implementer choose would make design of implementation. The rules turn a .NET signature
into a CΔ one (allocator first, `Result` for what throws, illegal behavior for ranges), the members
.NET lacks are given in full, one equality serves every comparison, so `IEquatable<T>` joins the
corelib and the span extensions need no constraint, and the baselines of the std and the corelib put
every change to their surface in a reviewed diff.

**D199. Panics capture stack frames portably and the host resolves them, and assertions return
errors.** A stack trace needs two things that platforms give unevenly: walking the frames and
reading debug information. Walking needs only frame pointers, which every target can keep in safe
modes at a small cost, so the program captures return addresses itself, on consoles and bare metal
too; reading debug information is left to the host, where `cdc` already runs the program or is given
its report, so no target carries a symbolizer. `[StackTraceHidden]`, the .NET name, then moves a
helper's panic to its caller without a hidden argument. Assertions follow errors, not panics: they
write the failure and return `AssertError.Failed`, so a failing test runs its `Defer` and its leak
check, the error return trace names its line in every safe build, and tests that share one process
survive a failed assertion.

**D200. The std turns a .NET property into a parameterless method of the same name.** Properties
stay out of the language because they make syntax call code (D004), and the std gets no exemption. A
public field would let a program write a value its type maintains, such as the count of a
`DebugAllocator`, and a choice per member would make every port a design question. A method keeps
the .NET name and shows the call, and a C# reader who writes `list.Count` gets a compile error,
never another meaning.

**D204. Every std type is in namespace `Std`, a module only groups, and a field outside a type's
contract starts with `_`.** One namespace keeps `using Std;` the only import a program needs and
lets a module be split or merged without breaking a program. Fields are public in CΔ (D136), so the
state of a type cannot be hidden; the leading `_`, which marks a private field in C#, shows at every
use that the field is not contract, and exempting such fields from the growth rule of 1.0 lets the
std change its representations.

**D205. `PageAllocator` gives any power-of-two alignment by mapping more and keeping the aligned
part.** Refusing alignments above 4096 failed requests the OS can serve and was wrong on targets
with larger pages. Mapping `size + alignment` costs only address space, which POSIX trims and
Windows keeps reserved, and the page size is read from the OS. An alignment that is not a power of
two is illegal behavior for every allocator, since none can meet it.

**D206. Generic code compares and hashes through `EqualityComparer<T>.Default`, which the core
writes per type, and a type with its own equality is hashed only by a comparer.** C# checks a
generic body once, so no CΔ code can ask whether `T` implements `IEquatable<T>` and call it, and
reflection that could would be a second way to call members. The .NET name is what C# code already
writes and needs nothing new in the language, and the core, which sees every concrete type, writes
the equality and the hash the std defines. A type with its own `Equals` has no hash that agrees with
it, since there is no `GetHashCode` to override, so the std refuses to hash it instead of building a
table that loses keys; `IEqualityComparer<T>` replaces `IHasher<T>` and pairs equality with hashing
as .NET does.

**D207. A type parameter constrained to `struct, Enum` is an error set, which the IR carries until
instantiation.** The corelib's `Fail<E>` already needs the constraint and generic helpers over
errors, such as `Assert.Error<T, E>`, are ordinary C#, while instantiating such functions in the
frontend would give generics two paths through the pipeline. `errorset(param E)` follows `param T`:
it exists only in `Lowered` and becomes the set of its argument's member names.

**D208. The std surface .NET lacks is written in std.md, with one error set per module, `Console`
for standard output, `Debug.Assert` as illegal behavior and `<math.h>` in the corelib.** One set per
module, mapped from `errno` and Win32 by a table, lets a caller match errors without reading every
member, and since errors are identified by name, `NotFound` is one error from every module. Standard
output returns its errors, because a closed pipe is a real failure, while `Debug.Print` drops them,
since it reports other failures. An assertion states a fact the code relies on, so a false one is
illegal behavior: checked where safety is on and assumed where it is off, which is what the modes
are for. .NET's `Math` and `MathF` are corelib names already, so `<math.h>` is reached through them,
and the std adds only overflow as a value, since `unchecked` already wraps and `checked` already
panics. A type that keeps an allocator frees what it holds in `Dispose`, the .NET name for giving
resources back.

**D209. `foreach` over an enumerator is kept, and `Current` is the one instance property CΔ
declares.** Restricting `foreach` to spans turned every walk over a dictionary, a set, a directory
or the runes of a string into a `while` loop over `MoveNext`, in exactly the code the compiler of
M10 is made of, and the walk cannot be written as C# without a `Current` property. The keyword
announces the calls to `GetEnumerator`, `MoveNext`, `Current` and `Dispose` as `using` announces
`Dispose`, which D004 already keeps, and the exception is one name in one shape whose meaning C#
fixes, so no other property returns with it.

**D210. The stack traces of D199 are a step of M7, and every decision that adds work names its
milestone.** The std's tests and the port of M10 are where panics happen and where their frames pay,
and resolving them needs the toolchains and runners of the step before. Work in no milestone is
invisible to the implementer, which is how D199 went unplanned.

**D211. `AllocationPanics` belongs to the program and covers every way a method is reached.** The
setting promises that the program cannot panic by running out of memory during growth, and a promise
that a delegate, an interface value, an export or a dependency escapes promises nothing. The root
package's value decides, the core checks what is reached after instantiation, and a method that
carries the attribute passes the risk to whoever reaches it instead of reporting its own calls.

**D212. std.md fixes the hash exactly and gives every kind of value an equality or a diagnostic.**
The hash is observable through `GetHashCode` and fixed so that tables built at comptime stay valid,
so its constants are part of the surface and two implementations must agree on them. Values with
identity, such as delegates and interface values, compare by address as pointers do, and a struct
whose fields overlap has no meaning field by field, so it is refused instead of compared by
whichever field is read. `EqualityComparer<T>` implements `IEqualityComparer<T>` so that the default
table is the general one with the default comparer.

**D213. The first `Std.Collections` is listed in std.md, enumerates in insertion order, and
allocates only through `Add` and `EnsureCapacity`.** The derived rules give the signatures but not
which members exist, and listing them makes the baseline a review instead of a guess. Insertion
order makes output and golden files the same on every run, which the compiler of M10 needs. A
constructor with a capacity would allocate where no `Result` can come back, so reserving is
`EnsureCapacity`; `List<T>.Items` was a public field whose write broke the list, so the span is
`AsSpan()`, as .NET's `CollectionsMarshal` gives it. A dictionary key the indexer does not find is
illegal behavior as an index out of range is, which reconciles the derived rules with D150.

**D214. Text is formatted into a `string` by `string.Format`, and text other than the default comes
from a formatter, any type that implements `IFormattable`.** No call gave formatted text owned by an
allocator, and C# programmers look for formatting on `string`, so `string.Format` takes a buffer or
an allocator with an interpolated string, and `Fmt.To` goes so that one call does one thing.
`ToString()` stays not overridden: it returns text with nowhere to keep it, so a formatter writes to
the `IWriter` it is given, with no limit on its length and reusing the formatting of the fields, and
a static `IsValidFormat` keeps its specifiers checked at comptime as the primitives' are. Formatting
is a service over data, as equality is with `IEqualityComparer<T>`: a separate formatter gives one
value several texts and formats types its package does not own, and a data type that is its own
formatter is the shortcut for its one usual text, as `IEquatable<T>` is for equality.

**D215. A mistake of the calling code is illegal behavior, and only conditions of the input or the
environment are results.** .NET throws `ArgumentException` for an enum outside its members or a mode
its other arguments exclude, and rule 2 turned every throw into a result, which would give `IoError`
a member that no handling can recover from, since only changing the code does. Such arguments are
mistakes as an index out of range is, so they take its answer; seeking before the start of a file or
on a pipe depends on the file and stays an error, with members of its own.

**D216. A buffered line is read with its terminator.** A reader with a full buffer cannot look past
it to learn whether the line ends there, so the only rule that a fixed buffer can keep is that the
line and its terminator fit; the caller then sizes the buffer for its longest line plus the
terminator, and the same answer covers a last line without one. The start of a long line stays
readable, so `StreamTooLong` loses nothing the caller might want.

**D217. Comptime code finds the interfaces of a type through `TypeInfo.Implements` and
`Implementation`.** C# checks a generic body once, so neither the hole of an unconstrained
`AppendFormatted<T>` nor a field known only as a `TypeInfo` can call `IFormattable`, and matching
methods by name would make formatting structural where the interface makes it declared. The std
already walks values by `TypeInfo`, so the query belongs beside `Fields` and `Methods` and gives the
methods as delegates through `As<TDelegate>()`; equality stays with the core (D206) because there
the .NET name already exists and needs nothing new, while formatting is std code that needs a
general answer, which any program walking types can use too.

**D218. Every kind of value has a text without specifier or is `CD4004`.** The text is written once
and read by people and by golden files, so each kind gets the text C# or .NET already gives it where
one exists, `True`, a record's `Name { X = 1 }`, a `ValueTuple`'s `(1, 2)`, the float notation of
the invariant culture, so that the compiler of M10 writes on CΔ what it wrote on .NET. Fields that
start with `_` are left out because a program relies on nothing about them (D204). Results, errors
and values with identity are refused instead of given an arbitrary text: a result is handled before
it is shown, and an address is written only when a cast asks for it.

**D219. The arithmetic context of an operator on a type parameter is the context where it is
written.** C# has two operator names for three CΔ contexts, so a generic `unchecked(a + b)` called
the primitive's default operator and panicked on `int`. The context belongs to the expression, and
instantiation replaces a primitive's operator by the operation itself anyway, so the constrained
call carries the mode and the primitive's operation takes it; a struct's operators keep deciding for
themselves, as C# lets them.

**D220. `IAllocator.Free` takes a read-only span.** The std hands out allocated text as `string`,
which converts only to a read-only span, and freeing writes nothing to the memory, so the honest
signature is the read-only one; it accepts both views with no new member. Every allocating member
returns exactly its allocation, which `Free` needs.

**D221. A panic report is plain text a handler can reproduce, and the symbols file is versioned and
tab separated.** A program far from its host sends its frames home, so the block it writes must be
what the default handler writes, which needs the build identifier at run time and an exact spelling
of it and of the offsets. The symbols file starts with its own version so that `cdc` can refuse a
file of another version, and puts the IR name last since only it holds spaces.

**D222. `cdc` builds from source with a .NET SDK and a C compiler, from bootstrap C in each
release's source archive.** Self-hosting makes `cdelta-core` need a compiler of CΔ to build, and
someone who rebuilds their programs from source should not have to trust a binary of ours for it.
The host stays .NET (D116), which every package manager carries and distributions already build from
source, so only the CΔ part needs a bootstrap, and generated C is the form any C compiler reads. It
goes in the release archive and not in the repository, so history holds sources only, one file per
tier 1 target because the C resolves the target at comptime, and CI proves that it regenerates
itself, so anyone can check it against its source. `cdc` does not fetch .NET itself: without the
host it cannot run, and installing an SDK is the package manager's job. Built in M10.

**D223. A file opened with `Append` writes at its end, whatever the position.** Append exists for
logs and for files that several processes extend, and only the OS knows the end at the moment of a
write: `O_APPEND` and `FILE_APPEND_DATA` give it in one step, while .NET's rule, writes at the
position and no seek before the length on open, keeps a second field that another appender makes
wrong. A C# program that seeks within an appended file and writes there behaves differently, a
departure the `File` paragraph states.

**D224. A public std type that is not contract starts with `_`, as such a field does.** A field that
is not contract is still public, and a public field needs a public type, so state shared by several
std types needs one; the rule that already marks such fields marks it too, the baseline still lists
it, and the 1.0 rule exempts it, instead of repeating the state in every type that holds it.

**D225. `TypeInfo` describes the layout of optionals and unions as fields, and arrays by `Length`
and `Element()`.** Generic code reads values by offset, so every kind it must read needs offsets;
giving them as `Fields` reuses the struct walk and leaves the layouts free, since the compiler
computes the offsets and no document fixes them. An `[InlineArray]` struct is an `Array` because it
is used as one, and `Flags` is a member because the attributes of the corelib are not listed.

**D226. `[CompileErrorAtCaller]` reports a library's `CompileError` where its user called it.** A
comptime check in a library is about its caller's code, and an error inside the library points the
user at code they did not write; the attribute moves it out through every method that carries it, so
a chain of std helpers reports at the hole, and the note keeps the library's place for whoever
maintains it.

**D227. A fast check runs before every commit and the full CI before every push.** The full CI took
ten minutes, and run on every commit it slowed the work more than any defect it caught: half of it
ran the host conformance a second time, and the rest ran 684 independent cases one after another on
a machine of twelve threads. Removing the repetition and running cases side by side keeps every
check and makes it fast, and a check of the build, the unit tests and one mode catches most
regressions in seconds, leaving the other modes and targets for the push, which is when others see
the work. Budgets keep both fast as the suite grows. Built in M7, before its next step.

**D228. WebAssembly builds capture no stack trace and keep their function names.** The call stack of
wasm is outside linear memory, so no frame chain exists to walk, and a shadow stack would cost every
call of every build that keeps stack traces, Debug included. Refusing `StackTraces` there would fail
every Debug build for wasm. The runtime already prints a trace when the panic traps, and it only
needs the module's names.

**D229. `StackTrace.BuildId()` is an IR intrinsic the C backend answers.** The identifier hashes the
generated C, so it exists only after the backend runs and cannot be an IR constant; the backend
reads it from the constant it already emits.

**D230. The hash of a source reference is of the files it delivers, in a listing CΔ defines.** A
digest of an archive's bytes breaks when a host compresses it again, and a commit has no bytes of
its own; hashing what lands in the content root gives one rule for every form, independent of any
tool's output format, and lets an archive and a commit of the same files share a lock.

**D231. `ReadAllText` drops a leading UTF-8 mark without allocating it.** .NET programs expect the
mark gone, and a string that starts after it could not be freed as returned (D220); reading the
first bytes before allocating keeps both, with no copy.

**D232. The file of a `CConfigHeader` is its `Header`, and a test evaluates every documented item in
MSBuild.** MSBuild reserves `Output`, and the documents named it because nothing checked a name
against MSBuild; the test makes the table of items a contract MSBuild has accepted. Built in M7.

**D233. A `Dynamic` package's C is an unversioned shared library that exports every external
symbol.** It travels next to the output and is never installed for others, so a version in its name
only adds links, and C sources carry no export marks, so the default visibility is the only one that
lets the program reach them.

**D234. A fallible enumerator is a `Next()` that returns the item or `null`, not `MoveNext` and
`Current`.** The property is kept only for what `foreach` reads (D209), and `foreach` would drop the
error; `Next()` is the shape `ReadLine` already has, needs no exception to the subset, and has no
state between two calls to get wrong.

**D235. `File.GetStatus(path)` follows symbolic links, as opening the path does.** A status that
describes something other than what `Open` would open misleads, and the one walk that must not
follow links, a recursive delete, already sees a link as the kind of its directory entry.

**D236. The numeric parsers are .NET's with the invariant culture and default styles.** A grammar of
CΔ's own would make `int.Parse(" 42")` mean something else than in C#, which the review counts as a
defect; .NET's styles already accept every text the formatting writes, and culture is the only part
CΔ drops.

**D237. `StringBuilder`, `Split` and the case mappings are listed in `Std.Text`, and the Unicode
data files are kept in `lib/std/Unicode/` with their license.** The rules cannot derive members
whose .NET versions return the builder, an array or culture-dependent text, so they are listed. The
data files are the definition of the characters, not code of anyone's, and the std must compute its
tables with no dependency on the host or the network, so they are the one exception to keeping
third-party work out of the repository. `EqualsIgnoreCase` maps to uppercase, as .NET's
`OrdinalIgnoreCase` does, so no case folding file is needed.

**D238. The `deps` end to end case packs a C library of its own, and takes zlib from the system.**
Committing a release of zlib would bring third-party work into the repository and downloading it
would need the network; a small library of the case exercises the same `SourceReference`, archive
and hash, and the system's zlib exercises `PkgConfig`.

**D239. A flexible array member is described as the last field of its struct, an `Array` of length
`0`.** It is layout, which `TypeInfo` gives as fields (D225), so `CInterop.Flexible` is CΔ over
`Fields` and the corelib's attributes stay unlisted.

**D240. A CΔ NuGet package carries its project directory, and a consumer builds it as a
`ProjectReference`.** A `package.props` would describe the package a second time, in a format of its
own that drifts from the project file; the project file already holds everything, including
conditions on the target.

**D241. `cdc publish` archives the output with the licenses of every package it carries, and keeps
symbols beside it.** Distributing a program means distributing the notices of the code linked into
it, found by the names every license file uses, while the symbols serve the publisher, not the user.

**D242. `cdc fetch` downloads the source references, and the SDK target runs it.** Fetching needs a
command of its own so that a build can run offline afterwards and CI can fetch once; `cdc build`
fetches too, so a build without MSBuild needs no extra step.

**D243. A package linked as `System` keeps none of its C items, and `pkg-config` gives all of its
C.** Its include directories and defines describe how its own sources build; the system's library
was built with its own, which its `pkg-config` file publishes, and mixing the two can read a struct
as another version declares it.

**D244. `cdc add` and `cdc remove` take `--project` or `--file`.** A directory may hold several
file-based programs and none is the default, so only a named file says which one to edit.

**D245. `cdc` is a native CΔ program, Roslyn is a native library, and compilation hooks replace
generators and analyzers.** CΔ is C with the face of C#, so its compiler is a CΔ program and every
extension of the compiler is CΔ code: nothing that compiles CΔ runs on .NET. Roslyn is reached
through `cdelta-roslyn`, the C# frontend and the subset checker published with NativeAOT as a
self-contained library whose C API keeps a session per project, so an editor rebinds only what
changed; it loads no assembly. If NativeAOT cannot compile Roslyn, the same library ships as
self-contained .NET hosted by `cdc` through the .NET hosting API, behind the same C API, and nothing
outside the library changes; a spike decides this before any other work of this decision. `cdc`
reads the subset of the project file and resolves CΔ packages from their feeds itself, so the `cdc`
that is distributed runs without .NET installed, while building `cdc` from source still needs the
.NET SDK for `cdelta-roslyn`. MSBuild and the C# language service stay as faces: `dotnet build`
runs `cdc`, and completion and navigation come from the C# language server. What a generator wrote
and what an analyzer checked come from a method marked `[CompilationHook]`, run by the comptime
interpreter over a read-only view of the package: one given a `SourceOutput` writes CΔ source before
a second binding, one given only a `DiagnosticOutput` checks the final program, and a hook may live
in the package it serves when it binds without generated code. The use of an API is checked at its
call by comptime, the rules of CΔ belong to the compiler, and a Roslyn diagnostic that CΔ decides
otherwise is turned off by the SDK's configuration and decided by a rule of the compiler, never by
a suppressor. `cdc lsp` gives editors the diagnostics the C# language server cannot know, beside
it, and writes the hooks' sources again as files change. This replaces D023 and D116 and turns the
NativeAOT spike of D158 into the spike above; the hooks and `cdc lsp` come in M7, over the
interpreter of today, and `cdelta-roslyn` with the native `cdc` in M10.

**D246. The numeric `Parse` is one generic static extension over `INumber<T>`.** C# lowers each
static extension member to a method of its class, so one `Parse(string)` per receiver collides by
return type; a class per receiver would add a public name per type that no caller writes. One
generic extension keeps `int.Parse(s)` and dispatches on `TypeInfo` at comptime.

**D247. The interpolated `StringBuilder.Append` panics when a formatter fails.** Its writes fail only
by running out of memory, already the allocation panic, so another error is a broken formatter;
returning a result would break the shape of .NET's `Append`, and `Fmt.Write` exists for formatters
that can fail.

**D248. A file-based program reaches `pkg-config` through the list property `NativePkgConfig`.** A
directive carries no metadata, and probing `pkg-config` for every `NativeLibrary` would make the
link depend on what the machine has installed.

**D249. Packing turns a `ProjectReference` into a `PackageReference` in the copied project file.**
The package's project file stays the one description of its references, and the consumer needs no
rule for a reference whose path is missing.

**D250. A recipe holds no `PackageReference`.** Restore never reads a recipe, so such a package would
be neither restored nor locked.

**D251. `cdelta-roslyn` is published with NativeAOT, and the hosted fallback of D245 is dropped.**
The spike published the frontend and the subset checker for `linux-x64` as a library of 36 MB that
depends only on libc and libm, bound a project with the std in about 0.15 s, and gave diagnostics
and IR byte identical to the managed frontend over every conformance source. Trimming warns inside
Roslyn without any case hitting it, so a CI comparison over the conformance sources, not a
suppression, is what keeps that true.

**D252. A package carries the files its sources embed, listed by `cdc` from the `Embed` calls.**
The path of an `Embed` is a constant, so the compiler knows every file without an item that could be
forgotten and break the package only for its consumers.

**D253. Comptime results are cached per user, and the interpreter has a budget for the std's
tables.** The tables depend only on the std, the compiler and the target, so one result serves every
project and every clean build; a scan of 2 MB that takes 49 s and 800 MB is a defect of the
interpreter, and an intrinsic for that scan would hide it from every other comptime program.

**D254. The pre-push level runs conformance in two modes, and no case pays twice for the same
work.** The level took 404 s against 3 minutes: one case recomputed the Unicode tables in each of
its 13 runs, the strict C check built every case a second time, one end to end case chained 25
commands, and conformance and end to end ran one after the other. `Debug` and `ReleaseFast` hold the
checks and the optimizer, so `ReleaseSafe` and `ReleaseSmall` move to the hosted level, by the rule
that what grows moves to a later level.

**D255. Strict C is one Clang build under ASan and UBSan, with the function sanitizer, and a GCC
syntax check, both with `-Werror`.** Clang's sanitizers cover GCC's and add the check of calls
through a function pointer of another type, so a second sanitized build would only cost time.
Turning the checks fully on found backend defects, not defects of the check: functions called
through pointers of another type in `dyn`, allocators and closures, a zero offset added to the null
pointer of an empty slice, and `__int128` rejected by `-pedantic`. The backend calls only functions
of the pointer's exact type, never offsets a null pointer, and names extension types through
`__extension__` typedefs.

**D256. `cdelta-roslyn` is the project `src/CDelta.Roslyn`, and the `roslyn` end to end case runs
only at the hosted level.** Publishing takes about 60 s, more than an end to end case may take, so
`eng/ci.sh --full` publishes it as a step and the case runs the C program; trimming changes only
with Roslyn or the frontend, which the managed suite already checks before every push. Until `cdc`
is native nothing else calls the library, so it has the spike's functions now and the rest of its
API in M10.

**D257. Builds that miss the same comptime result compute it once.** The six builds of the case
mapping case started together and each computed the tables, so a lock beside the entry makes the
others wait for the first and read its result.

**D258. A compilation hook is ordinary comptime over a hook view of the IR.** The interpreter
already runs IR and answers reflection from IR declarations, so a hook needs only what the IR
lacked: the namespace and the `partial` of a declaration, a type the binding could not resolve, and
intrinsics for references and for what a hook writes. The view is lowered from the first binding,
holding every declaration but only the bodies the hooks reach, so the errors of code that waits for
generated sources never stop the hooks. A hook whose own code has errors does not run, and its
errors are reported by the second binding, which alone can tell a reach into a generated source.
Its output is cached in the project, keyed by what it can read, positions included, since a stored
diagnostic points at them; editing a body that moves no declaration reruns no hook that did not ask
for references.

**D259. The VS Code extension is JavaScript with no package dependency.** VS Code runs extensions
only as JavaScript, but `cdc lsp` publishes nothing but diagnostics, so speaking the protocol takes
a few messages and needs neither a client library nor Node packages in the repository. It is not
published in M7, and the editor part of the acceptance is checked by hand.

**D260. Synthetic code reaches libc only through the helpers of `<PackageName>.libc.c`.** A test
build stopped because its runner called `printf`, which the program also declared with another
signature. The program's unit already declares no libc name for that reason; the test runner now
follows the same rule, with one more helper that writes to standard output.

**D261. `cdc` prints diagnostics only as lines in the format of MSBuild, and editors read them from
`cdc lsp`.** That line is what MSBuild, the CI, scripts and agents already parse, and the language
server is the protocol every editor speaks, so a JSON or SARIF output would be a third format for no
new reader. The format now also covers diagnostics with no source location, the warnings of Roslyn
and of hooks, the messages of the C compiler and the linker, the stream, the order and color.

**D262. `OutputType` `None` checks a package and produces nothing.** A CΔ package for other CΔ
packages is compiled into each consumer, so built alone it has nothing to emit; `None` binds and
checks it, which a `Library` would do while also writing a C library nobody asked for.

**D263. A library validates a type at comptime as an analyzer would, so generation is the
exception.** Most of what a source generator writes is tables and dispatch computed from a type's
declaration, which comptime computes from `TypeInfo` with no generated source; a hook is left only
for declarations the IDE must see. Three gaps kept such a library behind an analyzer, and close
here: `CompileError` takes the location of the field or method it rejects, `AttributeInfo.Is` takes
the attribute's class through `typeof`, generic ones included, instead of comparing names, and
`TypeInfo.DeclaringType` lets a hook complete a nested type. Helpers for writing the declarations a
hook generates wait for real hooks to show what they need.

**D264. `cdc` loads no extension.** The migration plan had `cdc project` load extensions such as
kabic's factories, which a native `cdc` could only do by loading foreign native code into the
compiler, against the reason for D245. An extension of the CΔ projection is a compilation hook of
the library's package, which the interpreter runs sandboxed; an extension of another language is
part of that language's plugin, which already runs as its own process.

**D265. The comptime interpreter executes a decoded form over frames of bytes.** Measured on the
Unicode tables, it spent most of its time walking the IR and asking the module for types and
layouts at every statement, and allocating managed objects for values. Each function is decoded
once per build into a linear form with operations specialized by type and operands resolved to
offsets; frames are bytes with scalar locals split into slots, so the record of written bytes is
kept only where pointers reach. An embedded file is one `bytes` constant and a memoized argument
names a global instead of printing it. Compiling comptime code to native code is not done: it would
be a second execution of the semantics to keep equal, for a gain the decoded form may already give.
Decoding the scalar statements and embedding files as one constant brought the Unicode tables from
5.2 s to about 2.2 s, under the budget of M7, so the rest of the form belongs to the build speed
arc, where a comptime stress program measures it.

**D266. `cdc` is validated on each host it runs on by a CI runner of that OS.** Wine and emulators
execute the programs built for a target from the Linux host, which validates the generated code but
never runs `cdc`, the SDK or the processes they start on Windows or macOS. Each host gets a runner
that builds the compiler and runs the conformance suite, the std's tests and the `sdk` end to end
case for its native target, on every change and on demand. A macOS virtual machine outside Apple
hardware is not an option under Apple's license, and a local Windows machine is only for debugging
what the runner reports.

**D267. The annotation vocabulary is the facts the clean room found.** Projections of zlib, sqlite,
Vulkan and KernelEngine written by hand in CΔ, without kabic's output, differed from the raw import
in 83 places; each was asked which fact the header did not say and how C# would show it. They reduce
to the directions of a pointer, optional and required pointers, sequences with their count, the
two-call enumeration, text, flags, chains of extending structs, owners and what ends them, borrowed
pointers and how long they live, pinned structs, status conventions, closures of a callback and its
context, callbacks that ask to stop, and tables of function pointers over a `self`. A fact a header
already states, through `const` or an attribute, is read from it; facts written only in a
specification, such as packed versions or threading rules, are left out. Doc tags take the
`@param[out]` and `@param[in,out]` many headers already write, and `@ann` for the rest, which
closes D183. Read against kabic's tags afterwards, the vocabulary gained the facts kabic had found
and the clean room had missed or left out: an integer holding an enum member, a boolean or an
identifier, a default value, a callback called once after its function returns, and a pointer the
callee keeps until a release with a key.

**D268. The CΔ projection is made in every build, from annotations, by compiler code.** kabic
committed its generated output and needed drift, reconstruction and coverage checks to trust it,
and still met stale files and hand edits. An import with `Project` is projected in the build as its
stubs are, so it never drifts; a library's annotation package commits only the surface of its
projection, which `cdc project --check` compares, so a corrected fact is reviewed as a diff. The
projection generates declarations, since comptime creates none, with bodies over generic helpers of
the std; it is compiler code, so the interpreter is not on its path. kabic's reader, classifier,
conventions and checks survive as cases, analyses, options and `--check`; its model, its ClangSharp
bindings and its extensions are dropped.

**D269. The CΔ projection has fixed forms, and what it cannot yet project it refuses.** Each
annotation projects to one form of [compiler/projection.md](compiler/projection.md): an owner is a
struct with `Handle` and `Dispose`, a status a `Result` over a generated error enum with `Unknown`,
a two-call enumeration a pair of members over a span the caller owns, a text parameter a `CString`,
since a run-time `string` has no NUL and copying it would allocate behind the caller. A declaration
whose projection would expose a raw pointer, or needs a form not designed yet, keeps its raw import
and is listed as a refusal in the surface, so the projection grows by diffs of that file instead of
by guesses.

**D270. What a projection cannot show, the manifest removes by its default.** A parameter with
`ann.default` whose type has no projection leaves the projected signature and the call passes the
default, so `sqlite3_exec`'s error message and `vkCreateInstance`'s allocator are dropped by one
manifest line each, written by the package that chose to drop them, instead of refusing the whole
function. Callback parameters are annotated by extending the parameter's key with the callback's
parameter, so a callback is projected by the same table as a function.

**D271. The reference is generated from doc comments, and coverage is measured, not gated.** The
documents describe the design; what each declaration of the corelib, the std and the compiler is
comes from its doc comment, rendered by `docir`, which already reads C# and resolves the names
comments mention, so no reference page can drift from the code. Coverage of CΔ code reuses the
`#line` directives of the C backend: a coverage tool that reads the program's line table counts
`.cs` lines with nothing added to the compiler. Coverage is a report, since a threshold rewards
tests that reach code over tests that check it.

**D272. Hot reload patches functions inside the running process, replacing the reloaded library of
D160.** Reloading a shared library asks the program to split into a host and a library and to keep
no state in the library. Patching asks nothing: the compiler knows from the IR which functions
changed, compiles only those into a small shared library whose every other reference is an
external of the running process, and the system loader loads it, so no linker of CΔ's own is
needed and the new code has debug information. A jump written at each old entry sends calls to the
new body, so globals, function pointers and interface values stay valid. The patcher is linked only
into hot reload builds, so a normal build carries no runtime. Code signing that forbids writing
code, as on iOS and consoles, rules those platforms out. Hot reload is an arc of its own in M12,
which the KernelEngine arc uses.

**D273. The `gcc` provider builds for other targets than the host.** A cross `gcc` is found by
`CDELTA_GCC_<TARGET>`, then `<triple>-gcc` on `PATH`, after `clang` with a sysroot in the `auto`
order of a foreign target. The cross compilers of distributions and the GCC based toolchains of
vendors, embedded boards and homebrew consoles then build CΔ as they are, and a toolchain pack built
on GCC, such as the Arm GNU toolchain, is one case of it.

**D274. Zig is not a provider of CΔ.** D108 took `zig cc` for the C libraries of every target in one
download; with cross `gcc` (D273), `clang` with sysroots and toolchain packs of Linux sysroots,
llvm-mingw and wasi-sdk, every target but one keeps a cross toolchain made of real C compilers, and
CΔ depends on one foreign tool fewer. The one lost is `aarch64-macos-none` from another host, since
the SDK of its system cannot be redistributed: it builds on macOS. The `zig` provider is removed
only once every tier 1 target builds and passes without it, so no target stops working on the way.

**D275. A target is a triple and a toolchain, and its facts come from the toolchain.** The table of
targets in the compiler held, per triple, the sizes and rules its layouts need, so a triple outside
it was refused. Those facts are what a C compiler already declares: `-dM -E` gives the size of a
pointer and of `long`, the type of `wchar_t`, the signedness of `char` and the presence of
`__int128` and `_Float16`, and a probe compiled for the target and read back gives the rest, with
nothing run on the target. Any triple whose architecture the compiler knows is accepted, with its
facts read once from its toolchain and cached; its system selects the platform layer of the std,
and a system with none is `freestanding`. The toolchain comes from a provider, from project
properties that name the compiler, its dialect (`gcc`, `clang` or `msvc`), a sysroot and flags,
or from a CMake toolchain file, which CMake itself evaluates, so the toolchains the ecosystem
already ships, those of console SDKs included, serve CΔ unchanged. The listed targets become the
targets tested per tier, and the old table the facts their probes must give.

**D276. Substitutes are a package written by a compilation hook, and come before M10.** Code that
tests against interfaces and C tables needs stand-ins that answer and record, and C# gives no way
for one generic struct to implement any interface, so the test declares `[Substitute<T>] partial
struct` and a hook of `CDelta.Testing.Substitutes` writes its other part from `TypeInfo`, in test
builds only. Its storage has fixed sizes the attribute sets, so it allocates nothing, and a slot is
configured and checked through `When` and `Received` members named after it rather than by calling
it in a recording mode, which would hide control flow behind ambient state. It moves from the
arc Testing to M9 because the parts of KernelEngine written in CΔ are tested against substitutes,
and they should not wait for the end of M11.

**D277. A release is a tag, and the tag's commit must pass the hosted level before anything is
published.** The version lives only in the tag, so no commit bumps it; the packages are packed once,
tested by installing them, and attached to a GitHub release with notes written from the
Conventional Commits. Packages go to no NuGet feed until there is a reason to, and the workflow's
dry run lets a change to it be tried without publishing.

**D278. Every package of CΔ code has unit tests of its own, and coverage counts them.** The std was
tested only through conformance cases, which check the language and the compiler and reach the std
by accident. Each package of CΔ code in the repository gets `[Test]` methods beside its code, with
substitutes for the contracts it depends on, run by `cdc test` in the CI level; its coverage comes
from those runs under `kcov`, which `cdc test --runner` makes possible on the host, and the report
shows each module, so the least tested area stands out before any floor is set.

**D279. What the substitutes need comes into M9 with them.** A hook writes a substitute from the
methods of an interface, the interfaces it extends and the signature of each function pointer of a
table, so reflection describes them: `Methods` and the new `Interfaces` of an interface,
`GenericMethods` so a hook can refuse what it cannot write, and `Invoke()` of a delegate or function
pointer. `GenericMethods` is a list of its own so that code walking `Methods` to bind delegates
never meets a method it cannot bind. `[Test(Panics = ...)]` and references with `Test="true"` move
from the arc Testing to M9, since a package of substitutes is a test reference and the tests of the
std check their panics.

**D280. What KernelEngine, the first consumer, met in cdc is fixed where the documents already
decide, and decided where they did not.** A `native` build with `zig` links against the host's
glibc and a triple may name a glibc version, since a program and the libraries built beside it on
the host must agree on it. A class carries one `[Import]`, because its headers are one translation
unit, and a second is `CD6019` rather than a crash. A `static const` object of a header is imported
as a read-only field over the copy each translation unit gets, instead of being skipped silently.
`ann.default` takes a floating value. The rest of what the engine reported are defects against what
the documents say: `uint64_t` imports as `ulong`, a function address converts through the adapter
of D269's design, the parameters of a function pointer field are keyed as those of a callback, and
the usage of `cdc` lists every command the documents define.

**D281. Which type of a language stands for a C struct is an option of that language's projection,
not an annotation.** `ke_vec2` is a vector only to a language that has one: the IR and the
annotations state what C says, and a projection that prefers a type of its own language, such as a
`Vector2` of the std, names it with the option `type`. The imported struct stays the default, and
the option is accepted only when the two types are interchangeable byte for byte, checked field by
field when the projection is made, so a header that changes the struct breaks the build instead of
the data. Each language's projection carries its own `type` options.

**D282. Dependency injection is composed when compiling.** A container that resolves services at
run time reflects over types and allocates behind the caller, so CΔ keeps explicit passing as the
language's answer. When the wiring of a large program grows past what is pleasant to write, an
official package `CDelta.Composition` declares the composition with attributes and a compilation
hook writes the code that builds it, the code explicit passing would be, so a missing or ambiguous
dependency is a compile error and nothing is looked up at run time. Bindings are facts about the
container: the types it builds take their dependencies through their constructors and know nothing
of it. A composition is a root, held only by a local variable of the method that creates it, so it
cannot become a service locator: no type can reach into it for a dependency
([composition.md](composition.md)).

**D283. `Testing.TempDir` is in the first version.** The std's own tests need a directory to create
files in on every host, and a path written into a test is POSIX only, so `TempDir` leaves the BCL
parity arc and joins the first version; `Testing.Executable` stays there.

**D284. A C table of function pointers is a CΔ interface.** The projection of an `ann.table` struct
is an interface, used as any interface is, with no adapter in sight, whichever of the three ways a
slot finds its object the table states: the table is the object and the slot takes it as `self`;
a context pointer travels beside the table or in one of its fields and the slot takes the context;
or the object holds a pointer to a shared table and the slot takes the object. Only the
representation of `Interface<I>` follows the form: a pointer to the table, the fat pointer of every
interface value, or a pointer to the object, and a CΔ struct implementing it holds a copy of the
table, nothing, or a pointer to a static table. An optional slot is a method with a default body,
run when the slot is null or, with `ann.table(size)`, lies past the size the table declares
([compiler/projection.md](compiler/projection.md#tables)).

**D285. Coverage has a floor that only rises, and targets for M11.** Every part the report of
`eng/coverage.sh` totals, the compiler and each package of CΔ code, has a floor in
`eng/coverage-floor.txt`, set to its figure when the floor is introduced; the script fails when a
part falls below its floor, and raises the floor when a part rises, so coverage never goes down.
The targets are 90% of lines for the std and the corelib, the code every program carries, and 80%
for the compiler, whose correctness rests as much on the conformance suite and the differential
test; M11 is accepted with them met. Fuzzing, with comptime as its oracle, joins the arc Testing.
This replaces the "not gated" of D271.

**D286. The debug allocator checks what it promises.** `DebugAllocator` only counted its blocks,
while the language promised that it finds double frees and uses after free. It now marks each block,
guards both its ends, keeps freed blocks filled in quarantine until `Dispose` so no address is
reused, and records where each block was allocated, so a misuse is a panic at the call that made it
or at `Dispose`, and a leak names its allocation. `StackTrace.Capture` joins the corelib for it
([std.md](std.md#debug-allocator)).

**D287. A script tells which part of the design is not built yet.** Documents written before the
code never go stale, but they may describe a future, and a promise of an accepted milestone can stay
without code, as the debug allocator's did. Marking the documents would go stale in turn, so
`eng/design.sh` compares their structured parts with the code and traces their normative tables to
tests, lists what is designed and not built with its milestone, and fails for an accepted
milestone; the generated reference stays the answer to what exists. It is built in M9
([compiler/engineering.md](compiler/engineering.md#design-against-the-code)).

**D288. docir reads the IR of CΔ.** docir, the documentation compiler of the reference, gets its
core and writers rewritten as a package of CΔ code and a reader of the IR, behind `cdc doc read`,
`link`, `write` and `query`. The IR already carries every doc comment as `cdelta.Doc`, from C# and
from C headers alike, so one reader covers every frontend of `cdc` and the projections, and a name
in a comment is resolved by the declaration's key instead of by its spelling. For it the IR records
the dialect of each comment and the source signature of each declaration, and the C the backend
writes carries the doc comments of what it defines. The command line of docir keeps its own readers
for projects that are not CΔ. It is built in the arc Tooling, after M10.

**D292. An error names the condition, not what the OS said.** The std's tests under Windows
showed it answering `AccessDenied` where POSIX answers `IsDirectory`, for opening a directory as a
file, and `InvalidName` where POSIX answers `NotDirectory`, for enumerating a file as a directory.
Code written once would have to know each OS's answer, which is what the std is there to hide. On
the error path only, where it costs nothing to the call that succeeds, the std asks the file system
what the path is and reports the member that names the condition, the same on every OS; a test of
each such case runs on every target.

**D293. A test gets leak and misuse checks without asking for them.** The std's own tests were
written before D286 over an allocator of their own that counted blocks, and checked a leak only
where a test asserted the count, so a write past a block or a double free inside a collection went
unseen while every test passed. A check that each test must remember is not a check. Every test
that allocates takes `Testing.Allocator()`, whose leaks fail the test by themselves, and a test of
what happens when allocating fails wraps it in `Testing.FailingAllocator`, which fails after a
count instead of replacing the allocator that checks. No test keeps an allocator of its own, and no
test asserts a count of live blocks.

**D294. The debug allocator stops a misuse at the instruction that makes it.** D286 checked at
`Free` and at `Dispose`, so a write after free was found late and a read after free never, and a
report named who allocated a block but not who freed it. The debug allocators of other systems
programming languages catch the same set at best, and miss overflow and use after free of small
blocks. The debug allocator gains a page mode: each block ends against a page no one may touch,
and a freed block's pages become untouchable until `Dispose`, so an access past the end or after
free faults at the instruction. The runtime turns an access fault into a panic in every safe
build, and asks the debug allocators whether the address is theirs, so the panic says what the
access was and gives the frames of the block's allocation and of its free. Page mode is the
allocator of every test, where its cost of two pages a block does not matter; the cheap mode of
D286 stays for programs. Each block also keeps the frames of its `Free`, so every report gives
them. A test of the paths where allocating fails is one call, `Testing.CheckAllocationFailures`,
which runs the test once to count its allocations and then once for each, failing that one, each
run on a debug allocator of its own, so a failure path that leaks, frees twice or touches a freed
block is caught as such, with the frames of the allocation that was made to fail.

**D295. The std has a general allocator of its own, over pages of one size class.** `Heap.C()` is a
different allocator on each OS: glibc's fragments under threads and keeps memory it no longer uses,
musl's trades speed for size, and Windows' changes with its version, so the same program behaves
differently on each, and a freestanding target has none. The std gets `GeneralAllocator`, written
in CΔ over pages from the OS or from a region the program gives: segments aligned to their size, so
`Free` finds a block's page by masking its address; pages of one size class each, a class every
quarter of a power of two; each page with its own free lists, so freeing is a push and allocating a
pop. It is the allocator the std recommends; `Heap.C()` stays, required for memory C allocates or
frees. It comes single-threaded in M10, before the compiler ported to CΔ depends on it, with every
structure laid out for the heap per thread and the free from another thread that come with
Concurrency, so that step adds and rewrites nothing. It is accepted against `Heap.C()` on glibc,
musl and Windows by a benchmark kept in the repository.

**D296. A default argument of a projection is a trailing one.** A C parameter list may give a
value a caller has no reason to choose to a parameter followed by one that has none, and C# allows
a default argument only after the last required parameter. Moving parameters would break the order
C defines and the reader expects, and dropping the default would hide an annotation someone wrote.
So `ann.default` on a parameter followed by a projected parameter without one is `CD6022` on the
annotation, and the manifest says which it means: a default on every parameter after it, or none.

**D297. A `const` pointer to a plain struct is `in T`.** Most functions of a C library that take a
struct take a pointer to one they only read during the call, a descriptor or a set of options, and
refusing each as a raw pointer left whole APIs raw. A `const` pointer to a struct that is not an
owner, a table, a text or a sequence, with no `ann.optional` and no `ann.kept`, now projects as
`in T`, one element passed by address and never null, the same as a struct whose type has
`ann.tag`. A pointer the callee keeps still needs its lifetime stated, so `ann.kept` leaves it
refused; a pointer that may be null says `ann.optional` and stays refused; and a non-`const`
pointer says what the callee does with `ann.out` or `ann.inout`, since it may also be an array.

**D298. A struct of slots and data is a struct, with a method per slot.** A table is a contract of
behavior only, so a struct whose function pointers sit beside data, as the stream structs of
multimedia libraries and the context objects handed to callbacks, is not an interface: it is a
struct, and its fields are what C code reads and writes. Refusing it left every callback that
receives one raw. So it projects as the struct it is, its data fields by the rules of any struct,
each function pointer field kept as a field of its function pointer type, which C code fills and
a CΔ function may fill too; and each function pointer field with a parameter that is a pointer to
the struct itself also gives an extension method on `ref` of the struct, named as a function
would be, which passes the struct's address for that parameter and projects the rest as a
function's. A callback that receives a pointer to such a struct, or to any plain struct, receives
it as `ref T`, or `in T` when `const`, valid during the call, since the struct is the callee's to
read and C hands one element. `ann.table` stays a struct of function pointers only.

**D299. A constant array of a header is a span.** A header may define a `static const` array of
structs with a constant initializer, as a list of descriptors, and a macro giving its length with
`sizeof`. The array is imported as a `public static ReadOnlySpan<T>` property over the header's
object, of its length, and the length macro, an integer constant expression, as a constant, so
neither stays a hand-written `[CMacro]`.

**D300. A struct of data is projected.** A plain struct used raw keeps its C name and its raw
members: an enum field stays the raw enum, a text field a `char` pointer, so code casts what the
functions around it already project. A plain struct of a neutral library, a rectangle or a
descriptor, is a value type with the names and types of its projection. Every struct that is not an
owner, a table or a union is projected as a struct of the same layout, named and typed as the
projection names and types the rest: a field whose projected type has the C field's layout, an enum,
a `CString`, an owner, a table's interface value, another projected struct, is a public field; a
field whose projection needs more than its own bytes, a sequence over a pointer and a count, a
`bool` over an integer, is private, read with a method named after it and written with
`With<Field>`, which returns a copy, since CΔ has no properties (D153); an `ann.hidden` field is private. A field
no annotation gives a form refuses the struct as `raw pointer`, and the raw struct stays where it
is used; a bit-field, a flexible array member or a layout of its own, which a CΔ struct cannot
hold, refuses it as `layout`. A function pointer field that shares its name with the method D298
gives the struct is `<Name>Slot`, since a C# field hides a method of its name. The `type` option
still replaces a struct with a CΔ type of its own.

**D301. The slots that share a context field are an interface.** A struct may carry function
pointers that C calls back with one `void` pointer field the caller set, as a stream's allocator
and its opaque state, or a handle's callbacks and its data. D298 keeps a function pointer field a
field, which leaves the caller writing a C signature over raw types. `ann.context` on a field may
name several callbacks, and the slots one context field names are `public interface I<Struct>`, a
method per slot as in a table of the `context` form, an `ann.optional` slot with a default body.
The struct sets them with `With<Context>(Interface<I<Struct>> value)`, which writes every slot from
the value's table and the context field from its context, and the slots and the context field are
private. The value must outlive the scope of the `ann.context`, as any value C keeps. A slot that
no context names stays as D298 says.

**D302. A text parameter of a callback is a `string`.** A callback receives a text as a function
returns one: a `string` over the bytes up to the NUL, valid during the call, `string?` when
`ann.optional`. Refusing the callback, and the function that takes it, left a logger or a visitor
of keys raw for a parameter every projection already knows how to read.

**D303. A pointer to a value of the caller's type is a generic `ref`.** A library may hand back a
`void` pointer to one value whose type the caller chose when it stored it: a component's memory, a
user value of a registry, a slot of a table keyed at run time. `ann.typed` says so of a `void`
pointer return or parameter. The projection makes the function generic over `T : unmanaged`: a
return is `ref T`, a null one `Unsafe.NullRef<T>()`
when `ann.optional`, checked with `Unsafe.IsNullRef` as a lookup of the std is; a parameter is
`ref T`, or `in T` for a `const` pointer, its address passed. That the value is a `T` is the
caller's word, as in the C call.

**D304. The receiver is the first parameter that points to an owner.** A C library does not always
put its object first: stdio takes the stream last in `fputs`, `fread` and `fwrite`. Taking only the
first parameter as the receiver left those functions free, and a projection of stdio half methods.
The receiver is the first parameter that points to an owner, wherever it stands; the options still
make a function `free`.

**D305. A manifest names a parameter by its position too.** Parameter names belong to a header's
spelling: glibc writes `__stream`, another libc `stream` or nothing. A manifest that names them
breaks on another libc, so a manifest line may key any parameter by its zero-based position, named
or not, and a manifest meant for several headers of one interface does.

**D306. An argument the callee excludes is a check of its own.** A member of the corelib or the std
that .NET makes throw for a combination of arguments is illegal behavior. Its check is the kind
`argument`, so the panic names the rule broken, not an index out of range.

**D307. `new T[n]` converted to a span is stack memory.** A scratch buffer, `char buf[32]` in C,
took a declared `[InlineArray]` struct, a local of it and a conversion, since a span is not a ref
struct and Roslyn converts `stackalloc` only to one (D128). `new T[n]` where it converts to a span
is stack memory of the function, so `Span<byte> buffer = new byte[32];` is one line of C#. It is
zeroed and placed as a `stackalloc` is, new memory per evaluation inside a loop, so two spans of two
evaluations never share storage as two C# arrays never do; returning it is `CD2006`, the one way a
span outlives its function in C#. An array that is not a span stays removed.

**D308. Running out of memory panics, and a `Try` twin reports it.** D026 made memory that runs out
a `Result` where allocating is the purpose, and code that only uppercases a word or builds a path
carried a `Try()` for a failure it cannot handle: where most code runs, an allocation that fails
leaves the process killed later anyway, and the programs that recover from it are few and know it.
Running out of memory panics, as in C#, Go and Rust; every allocating member carries
`[AllocationPanic]`, so `AllocationPanics` set to `Deny`, the default on `freestanding`, still turns
each such call into a compile error. A member whose purpose is to allocate or to reserve has a twin
`Try<Name>` returning `AllocError.OutOfMemory`, so code that must survive reserves first and then
works within its reservation, or formats into a buffer it owns. `IAllocator` keeps returning a
`Result`: an allocator reports, the std decides.

**D309. Writing to the console does not return an error.** Most `Try()` of a CΔ program were on
`Console.WriteLine`, whose failures are a closed pipe or a full disk under redirection. `Console`
writes return nothing: a closed pipe ends the program quietly, as C's default `SIGPIPE` does, and
any other failure panics, as printing does in Rust. A program that must handle the error writes
through the `File` of `OpenStandardOutput()`.

**D310. The language server checks a file outside every project as `cdc build` does.** `cdc build`
and `cdc run` take a single `.cs` file, but `cdc lsp` published nothing for it, so a one-file program
opened in the editor showed no error. A `.cs` file with no project file in its directory or above is
checked as the one-file program `cdc build <file>` would build, directives included. For such a file
`cdc lsp` publishes every error of the build, those of C# included, since the C# language server
binds a file with no project against the .NET libraries and knows nothing of `Std` or the corelib.

**D311. A CΔ source is a `.cdl` file, and `cdc lsp` is its whole language server.** A CΔ source
named `.cs` was opened by the C# tooling as C# of .NET: it bound a file with no project against the
.NET libraries, called a needed `using Std;` unnecessary, and offered fixes that leave the subset or
change its meaning, such as `readonly` on a method that mutates a field. CΔ sources take the
extension `.cdl`; the syntax stays that of C#, and Roslyn parses and binds them as before. `cdc lsp`
serves completion, hover, signature help, go to definition, references, rename, formatting and code
actions, computed by Roslyn's editor services over the references of the CΔ build, so only what the
corelib, the std and the packages declare is offered. A code action is applied in memory and the
rules of CΔ run on the result; it is offered only when it adds no error. The server comes first, the
extension follows, so no step leaves the editor without completion.

**D312. Running, testing and debugging reach every editor through open protocols.** The editor
support of CΔ was a VS Code extension that only showed diagnostics; running, testing and debugging
needed a hand-written launch configuration or the command line, and an editor other than VS Code
had nothing. Each feature goes through a protocol any editor speaks, and the VS Code extension is a
thin client of them. `cdc lsp` puts code lenses over `Main` and over each test, to run, test or debug
it, and answers `workspace/executeCommand` for them. `cdc dap` is a Debug Adapter Protocol server: it
builds in Debug, starts the native debugger's own adapter, `lldb-dap` or `gdb -i dap`, with the
generated formatters loaded, and relays the session, so an editor configures one command for every
target. For VS Code the support is two extensions, as for C#: `cdelta` is the language, its grammar
and the client of `cdc lsp`, and needs nothing else; `cdelta-devkit` depends on it and adds running,
the test view fed by `cdc test --list` and the events of `cdc test --json`, and the debug
configuration of `cdc dap`. Both are published to the Open VSX registry as well as to the VS Code
Marketplace, so editors built on VS Code that use Open VSX install the same extensions.

**D313. What an engine needs to adopt CΔ comes before self-hosting.** KernelEngine already uses CΔ,
but its build orchestrates the rest outside it: for each target it fetches vcpkg, writes CMake
toolchain files and vcpkg triplets by hand for `zig cc`, separates the host's triplet from the
target's, fetches prebuilt libraries and host tools per platform, builds its plugins into a shared
prefix, copies assets next to the programs, and only then calls `cdc`. Until CΔ orchestrates that
itself, the engine cannot move more of itself to it, and the arcs after M11 that would do it come
too late, after M10 rewrites the compiler. Into M9 move: `CDelta.Composition`; the dependency
providers with `CDelta.Vcpkg` and `CDelta.CMake`, which fetch their own tool fixed by hash; a CMake
toolchain file written by `cdc` for any target, from which a provider derives a vcpkg triplet;
dependencies for the host beside those for the target, for tools that run during the build;
prebuilt libraries chosen by target; content files copied to the output, a dependency's included;
the `Dynamic` linkage and several outputs sharing one prefix; several projects in one build; and
C projects with `cdc cmake`. Each is designed in the build documents before it is built.

**D314. A mutating member is not called on a read-only struct.** C# runs a member that is not
`readonly` on a copy when its receiver is a struct it may not change: a `readonly` field, `this` in
a `readonly` member, an `in` or `ref readonly` value. A `readonly` method adding to a `List` field
added to a copy that C# then dropped, and CΔ, which made no copy, added to the field: the same
source meant two things (D156). CΔ refuses that call with `CD2013`, so the source means one thing:
the member is made `readonly`, the receiver writable, or the copy explicit.

**D315. The editor services of CΔ are Roslyn's own, published self-contained.** D311 has `cdc lsp`
serve what Roslyn's editor services compute; writing them again for CΔ would give fewer and weaker
ones. They run in `cdelta-editor`, a .NET program that `cdc lsp` starts, published self-contained
with the compiler, so editing needs no .NET installed. It is not NativeAOT, since those services
compose their providers by reflection; the compiler's path, `cdelta-roslyn`, stays NativeAOT. On top
of them `cdelta-editor` adds the actions of CΔ, such as the fix of each `CD` diagnostic. Writing it
in CΔ later starts from a parity table of those services.

**D316. A fixed-size array is written as an array.** An array inside a struct needed a type of its
own per length, `[InlineArray(N)] struct Buf { T _e; }`, or a `fixed` buffer, only of primitives and
only in `unsafe` code. An instance field `T[]` initialized with `new T[N]` or a collection
expression of constant length is that many elements stored in the struct, as `T x[N]` is in C; a
`static readonly` field holds static data the same way. The field indexes, has a constant `Length`
and converts to `Span<T>`, or `ReadOnlySpan<T>` where the struct is read-only; assigning the field
itself is `CD2014`, since there is no reference to rebind. Copying the struct copies the elements,
where C# would share one heap array between the copies: CΔ has no heap that C# would collect, so a
struct holds its elements and the copy is a value, as everything else in a struct is. Such a struct
needs no declared constructor, since the initializer describes storage, not code: CΔ does not report
`CS8983` for it. Roslyn takes the struct for a managed type, since an array is a reference in C#;
CΔ, which stores the elements, does not report `CS8500` for its address nor `CS0649` for its
array fields, and refuses a write to an element where the struct is read-only with `CD2015`, as C#
refuses one to a field. Roslyn still refuses such a struct for `where T : unmanaged`, which it
decides before CΔ sees the call. A method returning `T[]` runs only at compile time, where its array becomes static
data; called at run time it is `CD4020`. `[InlineArray]` and `fixed` buffers are not part of CΔ,
and the projection of C gives an array field `T x[N]` this form.

**D317. Fields take a visibility, as in C#.** D136 made every field public, so the state of a type
could not be hidden: a program could read `Names._allocator` of a `List` and allocate through it,
and completion offered every field of the std. A leading `_` marked what was not contract, but only
by convention, while C# already has the modifier for it and lowering to C does not depend on it.
Fields take `public`, `internal`, `private` and `file` like any member, with `private` the default;
`CD1025` is retired. A struct's layout still includes every field, so its size, its C header and
its projection are unchanged; visibility only limits which CΔ code names a field. A field that is
not part of its type's contract is `private`, or `internal` when other types of its package use it.

**D318. Performance is one arc over every front, measured before it is optimized.** The arc of
build speed covered only how fast `cdc` compiles, while users and contributors also wait on the
compiler's own build, the editor, the tests and CI, and pay for the size and speed of what `cdc`
produces. One arc measures all of them with one harness and one history, gives each measure a
budget that CI enforces, adds stress programs that run each limit until it breaks, and only then
optimizes, so a change that makes one front faster cannot silently make another slower.

**D319. Every cache `cdc` writes is bounded.** A cache addressed by content grows with every change:
each new version of a header makes new entries and nothing removes the old ones, which is how a
build directory of `zig` reaches tens of gigabytes. A build directory of Make or Ninja holds one
object per source, and a cache of compilations keeps a maximum size; `cdc` keeps each of its caches
bounded the same way. The caches of a project in `obj/cdelta/` keep only what the last successful
build of each configuration and target used, so they hold one build's worth, as a build directory
does. `zig` runs with its local cache in a directory `cdc` empties after the build, since `cdc`
caches objects itself, and its global cache, where the C library and runtime of each target are
built, in `<cache>/zig`. Entries of the user's cache unread for 30 days are deleted, as comptime
results already were, except packages and fetched sources; `cdc cache` prints the size of each
cache and `cdc cache clean` empties them.

**D320. A project can keep everything `cdc` writes under one directory of its own.** Outputs and
intermediate files go under each project, and caches under the user's cache directory, which suits
a single project but scatters a large tree: a repository of many packages that wants one directory
it can delete, as an engine does with `build/`, had to fight its tools to get it. MSBuild already
gathers outputs and intermediates with `UseArtifactsOutput` and `ArtifactsPath`, and NuGet's
packages with `RestorePackagesPath`; `cdc` honours both and adds `CDeltaCacheDir`, which moves
every cache of the user's directory, `zig`'s global cache included. Set in a `Directory.Build.props`
at the root, the three put everything `cdc` writes for that tree under one directory, and the
variable `CDELTA_CACHE_DIR` does the same for a build with no project.

**D321. A field takes `public`, `internal` or `private`, not `file`.** D317 listed `file` among the
visibilities of a field, but `file` applies only to a type, and Roslyn refuses it on a member. A
field private to its file is a field of a `file` type.

**D322. A CΔ source is a `.csz` file.** D311 named CΔ sources `.cdl`, an extension already taken by
the text form of netCDF and by languages that describe circuits, so an editor or a file manager may
claim it. `.csz` keeps `cs`, which says the syntax is that of C#, is not matched by the `*.cs`
patterns of the .NET tools, and names no known format. Everything D311 says of `.cdl` holds for
`.csz`.
**D323. The check before a push costs what the change needs.** The CI level had a budget of three
minutes and took eleven: about four hundred conformance cases built in two modes on the host and on
the foreign targets each lists, every case compiled again the C of the std it uses, and the hook ran
all of it for a push that changed only documentation. A push whose changes since the tree last
tested are all under `docs/` runs the checks of the documentation, `eng/docs.sh` and
`eng/design.sh`, and records the tree. Foreign targets leave the CI level for the hosted level,
which runs on every push and pull request. The object cache of D318 comes before the rest of that
arc: an object is kept by the SHA-256 of its C, its flags and the compiler, in the user's cache
bounded by D319, so the C of the std that every case shares is compiled once for each mode and
target. Each level prints the time of each phase beside its slowest cases.

**D324. The `.editorconfig` sections of C# apply to `.csz` files.** A `.csz` file took only the
sections whose pattern matched `.csz`, so the `.editorconfig` that `dotnet new editorconfig` writes,
with its `[*.cs]` and `[*.{cs,vb}]` sections, formatted and analyzed nothing of CΔ, and every
project had to repeat its rules under `[*.csz]`. The syntax of a `.csz` file is that of C#, and so are
its style options: the formatter and the analyzers read the options of a `.csz` file as those of the
same path named `.cs`, then apply the sections that match `.csz` over them. The template of .NET
serves CΔ as it is, and `[*.csz]` holds only what differs.

**D325. `cdc` answers every command of `dotnet`, and wraps it where CΔ adds nothing.** A C# developer
came to `cdc` knowing `dotnet`, and found some commands with another name, some missing, and no list
saying which. `cdc` already carries a self-contained .NET, so a command with nothing of CΔ in it,
such as `new editorconfig`, `sln` or `nuget push`, runs `dotnet` with the same arguments rather than
being written again; a command whose work differs in CΔ is `cdc`'s own, and a command for something
CΔ does not have is refused with the reason. [compiler/dotnet-parity.md](compiler/dotnet-parity.md)
is the table, and a test keeps every row true.

**D326. A dependency is checked once for its content, not once per build.** D323 expected the
object cache to compile the C of the std once, but the std is not a unit of its own: the backend
writes one unit of the program and the functions of the std it reaches, numbered over the whole
module, so the cache shares only the runtime unit and programs that do not change. The C was never
the cost anyway, at a tenth of a case or less. The cost is that every build makes the compilation of
the std again and runs every diagnostic and analyzer over all of it, to learn that the std has no
error. Within one process the compilation of a source package is shared by its content: its name, its
texts, its references, the corelib and the preprocessor symbols, so the cases of a test run, the
tests of `cdc test` and the editor make it once. Across processes the verdict of a package, the
errors it reports, is kept in the user's cache by the SHA-256 of that content and of the compiler,
and a package whose verdict is known is not analyzed again. Splitting the std into a unit of its own
waits for a measure that shows the C worth it.

**D327. No option lowers an error of CΔ.** D324 has builds read the options of `.editorconfig`, and
with them `dotnet_diagnostic.<id>.severity`, which can make any analyzer diagnostic a warning or
nothing. The rules of CΔ are analyzers to Roslyn, but an error among them says the source is not CΔ:
a `try` that no error stops reaches a compiler that has no lowering for it. A severity option
applies to a diagnostic of CΔ only when its own severity is below error, as Roslyn already holds for
its own errors; an option that names an error of CΔ is reported as a warning and changes nothing.
Warnings of CΔ and diagnostics of Roslyn keep the options .NET gives them.

**D328. A hook sees constructors and the role of each reference.** `CDelta.Composition` builds each
service through its public constructor and refuses a composition that leaves its local, but a hook
saw neither: `Methods` lists no constructor, and a `ReferenceInfo` says where a type is used, not
how. Both are facts of the program that any hook may need, so the reflection of comptime gains them
for every hook rather than the compiler learning about compositions. `TypeInfo.Constructors` lists
the constructors a struct declares, as `MethodInfo` values named `.ctor` with their parameters and
their `Passing`. `ReferenceInfo.Role` says what a use of a type is: its declaration, a creation, the
type of a local, of a parameter, of a field or of a return, a type argument, named or inferred, or
another use. A composition is a `ref struct`, so Roslyn already refuses to capture it, box it or
hold it in a field outside a `ref struct`, and the hook refuses the roles that would let it leave
its local. `Factory<T>` is a type of the package that holds the function the hook writes and an
opaque reference to the composition, which the type that receives it cannot reach through it.

**D329. A struct initialized by `new` is built where it is stored.** `T x = new T(...)` ran the
constructor on a temporary and copied the temporary into `x`, so a constructor that kept a reference
to a field of `this`, as `Interface<I>.Of(ref field)` does, left it pointing into memory the C
compiler then reused; C# builds such a value in place, and the same source meant two things (D156).
The constructor of a struct runs on the storage that receives it: the local of a declaration, the
target of an assignment to a local or a field, and the value of a `return`, so `this` in a
constructor is the value its caller sees. Where the target may be read by the arguments, as in `x =
new T(x.A)`, the arguments are evaluated before the constructor writes it, as C# does.

**D330. A CMake library keeps what it keeps private.** The `CMakeLibrary` provider (D313) turns
the targets CMake reports into a recipe, and CMake tells apart what a target uses for itself from
what it gives to those that link it. A `PUBLIC` or `INTERFACE` compile definition or include
directory becomes a `CDefine` or `CIncludeDir` item, which reaches dependents by the resolution
rules; a `PRIVATE` one becomes `Flags` of that target's `CSource` items, so a macro the library
defines for its own sources never changes how a dependent reads its headers. The provider reads
the wanted targets and those they depend on, takes static, object and interface libraries and
refuses other kinds with `CD0001`, writes one recipe per target under `obj/cdelta/cmake/`,
reconfigures only when a `CMakeLists.txt`, a `.cmake` file or the `Options` change, prefers Ninja
to Makefiles, and is overridden by `CDeltaCMakeUrl` with `CDeltaCMakeSha256` together.

**D331. A provider pins every tool the result depends on.** D313 has each provider fetch its own
tool by hash, and `CDelta.Vcpkg` (vcpkg pinned, its registry by URL and commit) shares the pin of
`CDelta.CMake` for CMake. Ninja decides nothing CMake does not, yet a build from Makefiles differs in
order and speed by machine, so `CDelta.CMake` pins Ninja the same way and no longer falls back to
Makefiles. `git` is only a transport whose result is checked by its commit, and `pkg-config` is
already the system's for `NativeLibrary` items, so both come from `PATH`. The dependencies are
given by a `vcpkg.json` or by `VcpkgPackage` items, never both: with a manifest, items only set
`Linkage`, which applies to that port alone, and `CDeltaVcpkgLinkage` to all. To learn which
definitions of a CMake target are public (D330), the provider adds a script through
`CMAKE_PROJECT_INCLUDE`; a value the library's `Options` give to that variable is included by the
script first, so neither is lost. `cdc --target` sets `CDeltaTarget` on every project it
evaluates, dependencies included, so a provider and `cimport` see the target of the build.

**D332. `cdc build` runs the providers itself.** D313 is done when an engine builds through `cdc`
with no file written by hand, but a provider is a set of MSBuild targets, so `cdc build` of a
project with a `CMakeLibrary`, a `VcpkgPackage` or a host tool failed until a `dotnet build` had
run once for that target. Providers stay MSBuild targets, written once and run the same in the IDE:
when the project, or a package it references, has targets of its own, `cdc build`, `run`, `test`
and `publish` run the SDK's target `CDeltaPrepare` through `dotnet msbuild`, once per project and
target, before they read the recipes, and that target runs `CDeltaHostTools` and every provider.
A project with no targets keeps the path with no MSBuild. The several projects of one command
(D313) prepare in dependency order, each with the target and mode of the build.

**D333. The allocator benchmark is a CΔ program run by hand, with a fixed bar.** D295 accepts
`GeneralAllocator` against `Heap.C()` by a benchmark kept in the repository, without saying where
it lives, what it runs or what passes. Timings on a shared CI runner vary more than the difference
being measured, so the benchmark is not a CI job: it is the CΔ project `benchmarks/allocators/`,
run by `eng/bench.sh`, which builds it in release for `x86_64-linux-gnu`, `x86_64-linux-musl` and
`x86_64-windows-gnu` and prints, for each workload and allocator, the time and the peak and final
memory the process holds. The workloads are the shapes a compiler makes: many small blocks freed
at the end, small blocks freed in a different order than made, blocks that grow by `Resize`, and
a mix of sizes up to the segment limit. `GeneralAllocator` is accepted when, on each target, the
geometric mean of its times is at most 1.2 times that of `Heap.C()` and the memory it holds after
the workloads free everything is no more than that of `Heap.C()`. The results of the run that
accepts it are recorded in the commit that says so.

**D334. The IR is ported first, and a ported stage runs as a program over IR text.** The order
of M10 put `Backend.C` first, but a backend reads IR and the C# one calls the printer for its
orderings, so it cannot be CΔ before the IR model, printer and parser are. The IR comes first,
with the codes, spans and severities of `Diagnostics` it uses, then `Backend.C`, then the rest in
the order of the roadmap. While the compiler is in two languages the C# driver stays the
pipeline, and D117's library called in process waits for the native `cdc` of D245: each ported
stage is reached through `cdelta-stages`, an internal CΔ program of the tree with one command per
stage, which reads the text IR of D114, already exact on a round trip, and writes what the stage
writes. It is never distributed and goes away when `Cli` is CΔ.

**D335. A CΔ component of the compiler lives in `src/native/` and is built by the `cdc` of the
same commit.** The CΔ version of a component is the project `src/native/<Project>/<Project>.csproj`
over `CDelta.Sdk`, with the same name as the C# project it replaces, and `src/native/CDelta.Stages`
is `cdelta-stages`. They are not in `CDelta.slnx`: `eng/native.sh` builds them with the `cdc` and
the SDK just built from the tree, the way samples build, and `eng/check.sh` and `eng/ci.sh` run it.
When the port ends the C# projects are gone and the native ones move up to `src/`.

**D336. Both versions of a stage are compared on what they write.** For each conformance case
and golden file, on the targets the case already runs for, the C# pipeline dumps the IR the stage
receives, `cdelta-stages` runs the CΔ stage over it, and its output must equal the C# stage's
byte for byte; nothing is compiled twice. This is a phase of `eng/ci.sh`, so it runs before every
push and on the hosted runners. A C# component passes alone when its project is deleted, the C#
driver reaches the stage through `cdelta-stages`, and `eng/ci.sh --full` and every hosted run are
green. Each of its xunit tests becomes a `[Test]` method in the CΔ file it tests or a golden file,
and the commit that deletes it says which.

**D337. A component is checked against the subset before it is ported.** The portable rules of
the architecture are kept by hand, and the C# of a component still holds LINQ and .NET string
calls the subset rejects. Before a component is ported, its C# sources are bound as a CΔ project,
and the diagnostics of the subset checker are the list of what the port changes. A std member the
port needs and the std lacks is a question for the design, never a helper written inside the
compiler.

**D338. The projections arc runs beside M10.** The C# and Zig projections waited for the end of
M10, but the engine's C# and Zig code needs them now, and kabic stays in use until they exist.
The arc of [roadmap.md](roadmap.md#projections) runs beside M10, after its own design review
(D289): `CDelta.Projection.CSharp` gains its C# mode and `CDelta.Projection.Zig` is written, both
in C# like the rest of the compiler until their turn in the port order of D334, where they are last
and so are ported once, already finished.

**D339. The C# and Zig projections are files that `cdc project` writes from the project.** kabic
grouped its imports in a manifest of domains, and the plan kept one, with a `--lang cdelta` beside
the others; but the project already says which imports are projected, and the CΔ projection exists
only in the build (D268). So `cdc project --lang csharp` or `zig` projects every import with
`Project` into `--out`, for `--target`, from the same annotations and options, with a
`<Namespace>.<lang>.projection` for what one language alone chooses. It writes the projection, its
raw layer written from the IR, a shim of what only C reaches, a refusal file and an index that
removes stale files, and nothing to build them; `--check` writes nothing and fails on any
difference. Each form of [compiler/projection.md](compiler/projection.md) has a C# and a Zig column:
a status throws in C# and is an error set in Zig, an owner is the same struct with `Dispose` or
`deinit`, and helpers are generated in each output, so no runtime package exists. The probe, zlib,
sqlite and Vulkan suites run in both languages over the CΔ suite's files
([compiler/testing.md](compiler/testing.md#projection-suites)).

## Process

**D289. The design of a milestone is reviewed before its work starts.** Before work starts on a
milestone, or on an arc of Extras or Later, its whole design is reviewed again, unhurried, and the
review ends in commits to the documents or new decisions before any implementation
([roadmap.md](roadmap.md)).

**D290. A guide shows clean CΔ, and every example in it runs.** Readers coming from C fear manual
memory and pointers, and from C# fear losing the collector; most CΔ code touches neither, and a
guide in `docs/guide/` shows it, one page per theme, each with a short before and after. Every
example is a sample the CI builds and runs, shown from its file, so a guide that stops compiling
fails the CI instead of going stale. A projection of part of libc is one of them, to show a C
library used as idiomatic CΔ. It is written in M9 ([guide/README.md](guide/README.md)).

**D291. The common case of text and memory takes one line.** Writing the guide's examples showed
CΔ longer than C# in three places that are gaps of the std, not of the language: splitting a line
into fields, iterating lines, and making an arena. `Split` gains a form that fills a span of
`string` the caller gives, since .NET's split into ranges cannot index a `string` (D156);
`EnumerateLines` keeps .NET's name; `Heap.C()` and `Heap.Page()` are interface values over the
stateless allocators, and `Heap.Arena()` an arena that keeps its state in its own first block, so
`using IArena memory = Heap.Arena(Heap.C());` needs no variable to anchor it. For it an interface
value converts implicitly to an interface its interface extends, as in C#, copying no object.

## Repository

**D201. Documents and code are in English.**

**D202. The compiler targets .NET 10 and Roslyn pinned for C# 14.**

**D203. The documents describe the design, never the state of the work.**
