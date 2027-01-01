# Diagnostics

## Format

```
src/Program.csz(12,9): error CD3004: a 'Result' is discarded
src/Program.csz(12,9): note: 'Close' returns 'Result'; handle it or write '_ ='
```

- Path, line and column of the start of the offending code; the MSBuild format, so every C# tool
  links it. The path is the one the driver received: full paths for project items, as typed for
  files on the command line. Line and column are 1-based; the column counts UTF-16 code units.
- Every registered code is an error, except `CD0015`, the one warning of CΔ: a rule is either a
  rule or not.
- The message of a code is fixed: exactly the registry text, with each pair of backticks written
  as single quotes. It never contains names or values from the program.
- What is specific to the occurrence (names, the expected set, the other declaration) goes in
  notes, each on its own line with its own location or the diagnostic's. A diagnostic has zero or
  more notes, in a fixed order chosen by the rule.
- A diagnostic about a file as a whole, such as a project file, a C source the C compiler rejected
  or an output that failed to link, has the path and no position: `app.csproj: error CD0001: ...`.
  One about no file, such as a toolchain error, starts with `cdc` instead:
  `cdc: error CD0002: no C toolchain supports the target, ...`. No line is written `(0,0)`.
- Roslyn's errors and warnings keep their codes and messages (`warning CS0168: ...`), and so do the
  warnings a [compilation hook](../language/comptime.md#compilation-hooks) reports, with its `id`.
- The C compiler's and the linker's own messages become notes of `CD0004` or `CD0005`, each with the
  location the tool gave, so they are read the same way; the tool's raw output is printed only with
  `--verbose`.
- Diagnostics go to standard error, and nothing else a build prints shares their format. Within a
  stage they are ordered by path in ordinal order, then line, column and code, each followed by its
  notes, so two builds of the same input print the same lines.
- `--color` colors only the severity word and never changes the text, so a tool that strips the
  escape sequences reads the same line. `auto` colors only when standard error is a terminal.

One line per diagnostic in the format of MSBuild is the interface of every consumer that is not an
editor: MSBuild, the CI, scripts and agents read it with no configuration. Editors get the same
diagnostics from `cdc lsp` ([driver-toolchain-sdk.md](driver-toolchain-sdk.md#ide)), so `cdc` has
no machine-readable format of its own.

## Ranges

| Range | Area | Produced by |
|---|---|---|
| `CD0xxx` | driver, project, toolchain | driver, except `CD0014` (core) |
| `CD1xxx` | removed C# constructs | subset analyzer (IDE and build) |
| `CD2xxx` | types and memory | subset analyzer, except `CD2008` and `CD2012` (core) and `CD2011` (both) |
| `CD3xxx` | errors and panics | subset analyzer, except `CD3010` (core) |
| `CD4xxx` | comptime | core (build only) |
| `CD5xxx` | generics, interfaces, delegates | subset analyzer, except `CD5005`, `CD5008` and `CD5009` (core) |
| `CD6xxx` | C interop | C frontend and subset analyzer, except `CD6010` (core) |
| `CD9xxx` | internal compiler errors | driver |

A code is never reused for another meaning. A retired code stays in this table marked retired.

## Registry

| Code | Message | Document |
|---|---|---|
| CD0001 | invalid project, option or package graph (including a dependency cycle) | [driver-toolchain-sdk.md](driver-toolchain-sdk.md) |
| CD0002 | no C toolchain supports the target, or the toolchain is older than the minimum | [driver-toolchain-sdk.md](driver-toolchain-sdk.md#c-toolchain) |
| CD0003 | the C compiler rejected generated C; this is a compiler bug | [driver-toolchain-sdk.md](driver-toolchain-sdk.md#c-toolchain) |
| CD0004 | the C compiler rejected a C source of the project | [driver-toolchain-sdk.md](driver-toolchain-sdk.md#c-toolchain) |
| CD0005 | linking failed | [driver-toolchain-sdk.md](driver-toolchain-sdk.md#c-toolchain) |
| CD0006 | the target is not supported | [../language/modules-build.md](../language/modules-build.md#targets) |
| CD0007 | an executable has no `Main` and no C sources | [../language/errors.md](../language/errors.md#main) |
| CD0008 | the corelib does not match the compiler | [frontend-csharp.md](frontend-csharp.md#the-corelib) |
| CD0009 | a package uses an edition newer than this compiler; update the compiler | [../language/modules-build.md](../language/modules-build.md#editions) |
| CD0010 | a source reference does not match its hash | [../language/modules-build.md](../language/modules-build.md#source-references) |
| CD0011 | invalid directive of a file-based program | [driver-toolchain-sdk.md](driver-toolchain-sdk.md#file-based-programs) |
| CD0012 | a name of a `CConfigHeader` template has no value | [../language/modules-build.md](../language/modules-build.md#generated-c-headers) |
| CD0013 | invalid test: a `[Test]` or `[Theory]` method, one of its cases, or a name given to `Testing.Executable` | [../language/modules-build.md](../language/modules-build.md#tests) |
| CD0014 | a `Test` reference is used by code outside tests | [../language/modules-build.md](../language/modules-build.md#tests) |
| CD0015 | the severity option `<option>` cannot lower an error of CΔ; errors of CΔ cannot be lowered | [driver-toolchain-sdk.md](driver-toolchain-sdk.md#ide) |
| CD0016 | a `dotnet` command or template that CΔ does not have; the note says why | [dotnet-parity.md](dotnet-parity.md) |
| CD1000 | the C# construct `<construct>` is not part of CΔ | [../language/subset.md](../language/subset.md) |
| CD1001 | classes are not part of CΔ; use a struct, or a static class for a module | [../language/subset.md](../language/subset.md#types) |
| CD1002 | record classes are not part of CΔ | [../language/subset.md](../language/subset.md#types) |
| CD1003 | inheritance modifiers and `base` are not part of CΔ | [../language/subset.md](../language/subset.md#members) |
| CD1004 | a property cannot be of type `Result`; what can fail is a method | [../language/subset.md](../language/subset.md#members) |
| CD1005 | retired: indexers have setters (D392) | [../language/subset.md](../language/subset.md#members) |
| CD1006 | retired: events are kept (D393) | [../language/subset.md](../language/subset.md#members) |
| CD1007 | retired: implicit conversions and the operators `true`, `false`, `++`, `--` and compound assignment are kept (D392) | [../language/subset.md](../language/subset.md#members) |
| CD1008 | finalizers are not part of CΔ | [../language/subset.md](../language/subset.md#members) |
| CD1009 | static constructors are not part of CΔ; initialize statics with comptime | [../language/subset.md](../language/subset.md#members) |
| CD1010 | `try` is not part of CΔ; return a `Result` | [../language/errors.md](../language/errors.md) |
| CD1011 | `throw` only accepts `Panic(...)` or `Unreachable()` | [../language/errors.md](../language/errors.md#panics) |
| CD1012 | `async` and `await` are not part of CΔ; a function that waits takes an `IIo`, and `Task.Run` starts concurrent work | [../language/concurrency.md](../language/concurrency.md) |
| CD1013 | iterators are not part of CΔ | [../language/subset.md](../language/subset.md#statements) |
| CD1014 | query expressions are not part of CΔ | [../language/subset.md](../language/subset.md#expressions) |
| CD1015 | `lock` is not part of CΔ; hold a `Std.Threading.Mutex` with `using var scope = mutex.EnterScope()` | [../language/concurrency.md](../language/concurrency.md#threads-and-shared-memory) |
| CD1016 | `dynamic` is not part of CΔ | [../language/subset.md](../language/subset.md#types) |
| CD1017 | `object` and boxing are not part of CΔ | [../language/subset.md](../language/subset.md#types) |
| CD1018 | anonymous types are not part of CΔ; use a tuple | [../language/subset.md](../language/subset.md#types) |
| CD1019 | arrays are only allowed as initialized `static readonly` fields, or created with `new T[n]` where they convert to a span | [../language/types.md](../language/types.md#arrays) |
| CD1020 | retired: `string` is a run-time type (D148) | [../language/types.md](../language/types.md#text) |
| CD1021 | only constant strings concatenate, and interpolation needs a handler type | [../language/types.md](../language/types.md#text) |
| CD1022 | retired: top-level statements are kept (D155) | [../language/subset.md](../language/subset.md#namespaces-and-compilation-units) |
| CD1023 | `#define` and `#undef` are not part of CΔ, and `#if` only tests build symbols | [../language/modules-build.md](../language/modules-build.md#conditional-compilation) |
| CD1024 | retired: `Deconstruct` methods are kept (D392) | [../language/subset.md](../language/subset.md#members) |
| CD1025 | retired: fields take a visibility (D317) | [../language/modules-build.md](../language/modules-build.md#visibility) |
| CD1026 | `as` is not part of CΔ | [../language/subset.md](../language/subset.md#expressions) |
| CD1027 | `TypedReference` constructs are not part of CΔ, and `__arglist` is only for variadic C functions | [../language/c-interop.md](../language/c-interop.md#what-a-header-becomes) |
| CD1028 | `params` arrays are not part of CΔ; use `params ReadOnlySpan<T>` | [../language/subset.md](../language/subset.md#members) |
| CD1029 | delegates do not combine | [../language/generics-interfaces-delegates.md](../language/generics-interfaces-delegates.md#delegates) |
| CD1030 | a function pointer with the default calling convention is written `delegate*<...>` | [../language/generics-interfaces-delegates.md](../language/generics-interfaces-delegates.md#function-pointers) |
| CD1031 | `char` only exists as a constant; use `Rune` or `byte` | [../language/types.md](../language/types.md#text) |
| CD1032 | only a constant `string` converts to `byte*` or `CString`; use `ToCString` | [../language/types.md](../language/types.md#text) |
| CD1033 | the `args` of top-level statements is an array; use `Process.Args()` | [../language/errors.md](../language/errors.md#main) |
| CD1034 | `string` counts no UTF-16 units; positions and counts are bytes in `s.Bytes`, characters are `EnumerateRunes()` | [../language/types.md](../language/types.md#text) |
| CD2001 | this switch does not cover every value; add the missing members or `default` | [../language/types.md](../language/types.md#enums) |
| CD2002 | a capturing lambda cannot outlive the function that created it | [../language/generics-interfaces-delegates.md](../language/generics-interfaces-delegates.md#lambdas-and-closures) |
| CD2003 | an opaque type can only be used behind a pointer | [../language/types.md](../language/types.md#opaque-structs) |
| CD2004 | invalid bit-field | [../language/types.md](../language/types.md#layout) |
| CD2005 | `[ThreadStatic]` applies only to static fields | [../language/memory.md](../language/memory.md#threads-and-atomics) |
| CD2006 | this returns memory of the current stack frame | [../language/memory.md](../language/memory.md#lifetimes) |
| CD2007 | this string literal is not valid UTF-16 and cannot be encoded as UTF-8 | [../language/types.md](../language/types.md#text) |
| CD2008 | a reference or pointer cannot be taken to a field that is not aligned | [../language/types.md](../language/types.md#layout) |
| CD2009 | a lambda that captures a loop variable cannot be stored outside the loop | [../language/generics-interfaces-delegates.md](../language/generics-interfaces-delegates.md#lambdas-and-closures) |
| CD2010 | a `Task` must be held by a `using` declaration, so it is joined before its scope ends | [../language/concurrency.md](../language/concurrency.md#tasks) |
| CD2011 | this reaches a method that panics when memory runs out, and `AllocationPanics` is `Deny`; call its `Try` twin, or reserve with `TryEnsureCapacity` and use `AddWithinCapacity` | [../language/memory.md](../language/memory.md#where-memory-comes-from) |
| CD2012 | `Unsafe.BitCast` needs two types of the same size | [../language/types.md](../language/types.md) |
| CD2013 | `<member>` is not `readonly`, and C# would call it on a copy of this read-only struct; make it `readonly`, the receiver writable, or the copy explicit | [../language/subset.md](../language/subset.md) |
| CD2014 | an array field holds its elements in the struct, so the field itself is not assigned; assign its elements or `Mem.Copy` into it | [../language/types.md](../language/types.md#arrays) |
| CD2015 | the elements of an array field are read-only where its struct is read-only | [../language/types.md](../language/types.md#arrays) |
| CD2016 | a `ref` taken through a handle is checked only where it is taken; use the member through the handle | [../language/memory.md](../language/memory.md#handles) |
| CD2017 | a slot whose callback C keeps past the call is called through its extension method, which takes the allocator of the callback's cell | [projection.md](projection.md#tables) |
| CD3001 | `Try` needs the function to return a `Result` | [../language/errors.md](../language/errors.md#try) |
| CD3002 | the error set returned here lacks errors `Try` can propagate | [../language/errors.md](../language/errors.md#try) |
| CD3003 | `ErrDefer` needs the function to return a `Result` | [../language/errors.md](../language/errors.md#errdefer) |
| CD3004 | a `Result` is discarded | [../language/errors.md](../language/errors.md#a-result-cannot-be-dropped) |
| CD3005 | `Defer` and `ErrDefer` need a lambda written in place | [../language/errors.md](../language/errors.md#errdefer) |
| CD3006 | invalid `Main` signature | [../language/errors.md](../language/errors.md#main) |
| CD3007 | `Panic` and `Unreachable` must be thrown | [../language/errors.md](../language/errors.md#panics) |
| CD3008 | more than one `[PanicHandler]`, or a handler with the wrong signature | [../language/errors.md](../language/errors.md#the-panic-handler) |
| CD3009 | `Try` cannot be used in a deferred body | [../language/memory.md](../language/memory.md#defer) |
| CD3010 | the program has more than 65535 error names | [../language/errors.md](../language/errors.md#error-unions) |
| CD4001 | comptime code cannot call an extern function or read an extern global | [../language/comptime.md](../language/comptime.md#what-comptime-code-can-do) |
| CD4002 | comptime branch quota exceeded | [../language/comptime.md](../language/comptime.md#what-comptime-code-can-do) |
| CD4003 | this argument must be known at comptime | [../language/comptime.md](../language/comptime.md#comptime-parameters) |
| CD4004 | compile error raised by `CompileError` | [../language/comptime.md](../language/comptime.md#errors-at-comptime) |
| CD4005 | a comptime-only value reaches run time | [../language/comptime.md](../language/comptime.md#comptime-only-values) |
| CD4006 | this static initializer cannot be evaluated at comptime | [../language/comptime.md](../language/comptime.md#what-runs-at-comptime) |
| CD4007 | illegal behavior during comptime | [../language/comptime.md](../language/comptime.md#what-comptime-code-can-do) |
| CD4008 | `Embed` path not found or outside the package | [../language/comptime.md](../language/comptime.md) |
| CD4009 | a comptime result points into a comptime stack frame | [../language/comptime.md](../language/comptime.md#results-of-comptime) |
| CD4010 | this operation is not available at comptime | [../language/comptime.md](../language/comptime.md#what-comptime-code-can-do) |
| CD4011 | the method's signature does not match the delegate it is bound to | [../language/comptime.md](../language/comptime.md#comptime-only-values) |
| CD4012 | a `[Comptime]` parameter is passed by value and never assigned, and its method cannot be a delegate, a function pointer, an export or part of an interface value | [../language/comptime.md](../language/comptime.md#comptime-parameters) |
| CD4013 | a comptime region reads a value that is not known at comptime | [../language/comptime.md](../language/comptime.md#comptime-parameters) |
| CD4014 | the build option is not defined or does not convert to the requested type | [../language/comptime.md](../language/comptime.md#builtin) |
| CD4015 | this type does not implement the interface whose implementation is asked for | [../language/comptime.md](../language/comptime.md#comptime-only-values) |
| CD4016 | a diagnostic id of a compilation hook must be a letter followed by letters and digits, and not start with `CD` | [../language/comptime.md](../language/comptime.md#compilation-hooks) |
| CD4017 | this compilation hook reaches a declaration that a hook of its own package generates | [../language/comptime.md](../language/comptime.md#compilation-hooks) |
| CD4018 | the name of a generated source must be letters, digits, `.`, `_` and `-`, not start with `.`, and be unique in its hook | [../language/comptime.md](../language/comptime.md#compilation-hooks) |
| CD4019 | a compilation hook is a static, non generic `void` method taking `Compilation`, `SourceOutput` and `DiagnosticOutput`, or `Compilation` and `DiagnosticOutput` | [../language/comptime.md](../language/comptime.md#compilation-hooks) |
| CD4020 | a method returning an array runs only at compile time, for a `static readonly` initializer | [../language/types.md](../language/types.md#arrays) |
| CD5001 | a struct converts to an interface only through `Interface<I>.Of(ref x)`, or to a `[Union]` interface | [../language/generics-interfaces-delegates.md](../language/generics-interfaces-delegates.md#2-as-a-value-dynamic-dispatch) |
| CD5002 | a `[Union]` member must be a non-generic, non-ref struct of the same package | [../language/generics-interfaces-delegates.md](../language/generics-interfaces-delegates.md#3-as-a-tagged-union-union) |
| CD5003 | variance is not part of CΔ | [../language/subset.md](../language/subset.md#types) |
| CD5004 | type patterns only apply to `[Union]` values and type parameters | [../language/generics-interfaces-delegates.md](../language/generics-interfaces-delegates.md#3-as-a-tagged-union-union) |
| CD5005 | generic instantiation nested too deeply | [../language/generics-interfaces-delegates.md](../language/generics-interfaces-delegates.md#generics) |
| CD5006 | `Interface<I>` needs an interface that is not a `[Union]` | [../language/generics-interfaces-delegates.md](../language/generics-interfaces-delegates.md#2-as-a-value-dynamic-dispatch) |
| CD5007 | a delegate cannot be made from an instance method of a struct; use a lambda | [../language/generics-interfaces-delegates.md](../language/generics-interfaces-delegates.md#delegates) |
| CD5008 | this type defines its own `Equals` and does not override `GetHashCode`, so the std has no hash that agrees with it; give the table an `IEqualityComparer<T>` | [../std.md](../std.md#equality) |
| CD5009 | the fields of this type overlap, so the std cannot compare or hash it field by field; implement `IEquatable<T>` or give the table an `IEqualityComparer<T>` | [../std.md](../std.md#equality) |
| CD6001 | the C header could not be read | [frontend-c.md](frontend-c.md#the-translation-unit) |
| CD6002 | `[Import]` applies only to a `static partial class` | [../language/c-interop.md](../language/c-interop.md#importing-a-header) |
| CD6003 | this C declaration could not be translated | [../language/c-interop.md](../language/c-interop.md#what-a-header-becomes) |
| CD6004 | an exported signature uses a type C cannot represent | [../language/c-interop.md](../language/c-interop.md#exporting) |
| CD6005 | two exports have the same name, other than a weak one and a strong one with one signature | [../language/c-interop.md](../language/c-interop.md#exporting) |
| CD6006 | generic and variadic functions cannot be exported | [../language/c-interop.md](../language/c-interop.md#exporting) |
| CD6007 | this `DllImport` option is not supported | [../language/c-interop.md](../language/c-interop.md#declaring-a-c-function-by-hand) |
| CD6008 | `[CMacro]` applies only to `static extern` methods | [../language/c-interop.md](../language/c-interop.md#macros) |
| CD6009 | two imports define the same macro differently | [frontend-c.md](frontend-c.md#the-translation-unit) |
| CD6010 | two `[DllImport]` declarations of one C function have different signatures | [../language/c-interop.md](../language/c-interop.md#declaring-a-c-function-by-hand) |
| CD6011 | a `[CMacro]` template names an argument or a type argument the method does not have | [../language/c-interop.md](../language/c-interop.md#macros) |
| CD6012 | a `[CMacro]` field has no address | [../language/c-interop.md](../language/c-interop.md#what-a-header-becomes) |
| CD6013 | this interrupt handler is not supported on the target | [../language/c-parity.md](../language/c-parity.md#alignment-aliasing-and-interrupts) |
| CD6014 | retired: `[Align]` is removed (D376) | [../language/c-parity.md](../language/c-parity.md#alignment-aliasing-and-interrupts) |
| CD6015 | `[Weak]` applies only to an exported symbol | [../language/c-interop.md](../language/c-interop.md#exporting) |
| CD6016 | this section is not valid on the target | [../language/c-interop.md](../language/c-interop.md#exporting) |
| CD6017 | invalid annotation: an `@ann` doc tag or a manifest line that does not parse, or names a declaration, parameter, field or annotation that does not exist | [ir.md](ir.md#annotations) |
| CD6018 | invalid projection option: a `CProjection` line that does not parse, or names a declaration that does not exist; a `type` whose types are not interchangeable; an option in a file that does not take it; no `library` for `cdc project --lang csharp`; a `CProjection` file no import projects into; two imports projecting into one namespace | [../language/c-interop.md](../language/c-interop.md#projection) |
| CD6019 | a class carries more than one `[Import]` | [../language/c-interop.md](../language/c-interop.md#importing-a-header) |
| CD6020 | a struct with explicit layout implements an interface projected from a C table of the form `self`, `object` or `context field` | [projection.md](projection.md#tables) |
| CD6021 | an interface extends an interface projected from a C table of the form `self`, `object` or `context field` | [projection.md](projection.md#tables) |
| CD6022 | `ann.default` on a parameter followed by a projected parameter without one | [projection.md](projection.md#parameters) |
| CD6023 | an export implements a function an import declares with a signature that is neither the declared one nor its projection | [../language/c-interop.md](../language/c-interop.md#exporting) |
| CD6024 | `ann.typed(table)` instantiated with an interface that is not projected from a table of the `self` or `object` form | [projection.md](projection.md#parameters) |
| CD6025 | the export header would have to include a C header of its own name; rename the header or the package | [../language/c-interop.md](../language/c-interop.md#compiling-c-sources) |
| CD6026 | this method implements an optional slot that no implementation can answer, so C would find the slot null; remove it | [projection.md](projection.md#tables) |
| CD6027 | this struct implements two interfaces projected from C tables that live ahead of its fields, and only one fits there; implement the other on a struct of its own | [projection.md](projection.md#tables) |
| CD9001 | internal compiler error | [architecture.md](architecture.md#internal-errors) |
| CD9002 | internal IR verification failure | [ir.md](ir.md#verifier) |

## In the code

`CDelta.Diagnostics` is portable and references no Roslyn assembly. It contains:

- `DiagnosticCode`, an enum with one member per code (`CD3004`), the numeric value being the code's
  number, and `DiagnosticRegistry`, one static table from code to message, both generated by
  `CDelta.Diagnostics.Generator` from the [Registry](#registry) table of this document, given
  to the project as an `AdditionalFile`; a row of that table is the only place a code is added,
  and a malformed or duplicated row fails the build;
- `Diagnostic` (code, `Location`, list of `Note`), `Note` (optional `Location`, text) and
  `Location` (path, line, column);
- `DiagnosticBag`, which a stage appends to, and which reports whether it holds an error.

The C# `CDelta.Diagnostics` and its generator are built into `cdelta-roslyn` with the host
frontends. The native `CDelta.Diagnostics` generates its registry with the compilation hook
`CDelta.Diagnostics.RegistryHook.Generate` from the same table, read as its `CDeltaInput`. Both read
the table by the same rules, and a missing heading, an empty table, or a malformed or duplicated row
fails the build in both; the hook reports it as `REG001`. CI compares the two registries code for
code and message for message.

`CDelta.Frontend.CSharp.Rules` builds one Roslyn `DiagnosticDescriptor` per code from the registry
(id `CDnnnn`, category `CDelta`, severity error, title and message format both the fixed message).
An analyzer rule reports notes as additional locations and carries their texts in the diagnostic's
properties under the keys `note0`, `note1`, ...; `cdc` converts Roslyn diagnostics back into
`Diagnostic` with their notes, and the IDE shows the message.

A test reads this document and checks that the table lists the same codes with the same messages,
so neither can drift from the other.
