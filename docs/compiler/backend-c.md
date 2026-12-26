# C backend

`CDelta.Backend.C` writes `Final` Delta IR as C11. The generated C is not meant to be edited, but
it is meant to be read: names are recognizable and `#line` maps every statement to its CΔ source.

## Output

| File | Contents |
|---|---|
| `<PackageName>.c` | the whole program as one translation unit |
| `<PackageName>.libc.c` | the functions that need libc headers, when libc is linked and the program can panic, return an error from `Main` or is a test build |
| `<PackageName>.h` | the export header, when there are exports ([../language/c-interop.md](../language/c-interop.md#generated-header)) |

One translation unit for the whole program keeps the backend simple and gives the C compiler
whole-program optimization. Splitting into several units is a later optimization of build time,
not of the design. A split keeps the internal names out of the output's symbols: the units of a
package are linked into one object whose internal symbols are made local.

The program's translation unit includes no header that declares functions, other than the user's
imports. A `[DllImport]` prototype is written with the IR's types (`int32_t puts(uint8_t*)`),
which conflicts with a libc header's declaration of the same name (`int puts(const char*)`), so
what the prelude needs from libc lives in `<PackageName>.libc.c`:

```c
#include <stdio.h>
#include <stdlib.h>
void cd_libc_write_stderr(const uint8_t* bytes, size_t length) {
    fflush(NULL);
    fwrite(bytes, 1, length, stderr);
}
noreturn void cd_libc_abort(void) { abort(); }
void cd_libc_write_stdout(const uint8_t* bytes, size_t length) {
    fwrite(bytes, 1, length, stdout);
    fflush(stdout);
}
```

`cd_libc_write_stdout` exists only in a test build, for the synthetic test `Main`. No synthetic code
calls a libc function by its own name, since the program may declare that name with another
signature; what it needs from libc is a function of this file.

Writing to standard error first flushes every C stream, in every build, so what C code wrote through
a buffered stream before a panic or an error report is neither lost to `abort` nor printed after the
message. `cd_libc_write_stderr` and `cd_libc_abort` run only on those paths.

These helpers are the only names of the program with external linkage besides exports, so their C
names carry the package: `cd_libc_write_stderr`, `cd_libc_abort` and `cd_libc_write_stdout` stand
here for `cd_<P>_libc_write_stderr`, `cd_<P>_libc_abort` and `cd_<P>_libc_write_stdout`, where `<P>`
is the package name written as
[../language/modules-build.md](../language/modules-build.md#package-names) says. The program's unit
declares their prototypes and does everything else itself: the panic and trace texts, including line
numbers, are formatted in plain C and written with `cd_libc_write_stderr`. Float functions, atomics
and traps use compiler builtins (`__builtin_fmod`, `__atomic_*`, `__builtin_trap`), never
`<math.h>`, `<stdatomic.h>` or `<threads.h>`.

A `[DllImport]` function whose C name an imported header also declares gets no prototype: calls go
through the header's declaration, with arguments cast as for any imported function. Two
`[DllImport]` declarations of one C name must have identical IR signatures (`CD6010`).

GCC knows libc functions as built-ins and warns when a prototype differs from the built-in's
type (`-Wbuiltin-declaration-mismatch`), even when the ABI is the same. When the unit has
`[DllImport]` prototypes, they are preceded by:

```c
#if defined(__GNUC__) && !defined(__clang__)
#pragma GCC diagnostic ignored "-Wbuiltin-declaration-mismatch"
#endif
```

so the generated C compiles under `-Werror` with every toolchain and needs no extra flag.

The translation unit is ordered:

1. `#include <stdint.h>`, `<stddef.h>`, `<stdbool.h>`, `<stdalign.h>`, `<stdnoreturn.h>`, which
   declare no functions.
2. The prelude: only the helpers the program uses (overflow arithmetic, saturating conversions,
   the default panic handler, `alloca`).
3. The C imports: their defines and `#include` lines, in import order.
4. Forward declarations of every struct.
5. Type definitions in dependency order.
6. Layout assertions.
7. Prototypes of every function, and of every `[DllImport]` function.
8. Globals, with constant initializers. A read-only global imported from a header's `static const`
   object is not declared: each unit reads the object its header defines.
9. Function definitions.

No external runtime file exists. Everything the program needs is in these generated files or in
libraries the program chose to link.

## Names

| What | C name |
|---|---|
| exported symbol | the export name |
| imported C declaration | its C name, or its typedef name when the IR says so |
| `[DllImport]` function | its C name |
| other function or global | `cd_` + path segments joined by `_`, characters outside `[A-Za-z0-9]` written `_xHH` |
| functions sharing a `Name` | every one of them gets `__` + 8 hex digits of a hash of its key qualified by its package, `<PackageName>::<Key>` ([ir.md](ir.md#module)) |
| generic instance | + `__` + 8 hex digits of a hash of its instance key, written as in the text format with every key qualified by its package (`<PackageName>::<Key><targs>`) |
| type | the same scheme with `cd_T_` |
| local | its source name if it is a valid C identifier, not a C keyword and not shadowing; otherwise `l<n>`; temps `t<n>` |

Every function and global the program defines that is not an export is `static`, so two CΔ libraries
linked into one program share no symbol.

Hashes use a fixed algorithm over the UTF-8 bytes of the key: FNV-1a 64 bits, then the high 32
bits XOR the low 32 bits, printed as 8 lowercase hex digits. Names are therefore stable across runs
and machines, and adding an unrelated function never renames another.

## The prelude

Every helper the prelude can contain, with its exact name. A helper is emitted only when the
program uses it; each is `static` (`static inline` for arithmetic).

| Helper | Contract |
|---|---|
| `noreturn void cd_panic(const uint8_t* msg, int32_t msg_len, const char* file, int32_t line)` | calls the user's `[PanicHandler]` if there is one, else `cd_default_panic` |
| `noreturn void cd_default_panic(...)` | same parameters; the output below through `cd_libc_write_stderr`, then `cd_libc_abort()`; without libc `__builtin_trap()` |
| `cd_trace`, `cd_trace_len` | ring of 32 `{ const char* file; int32_t line; }` and its count, `_Thread_local` when libc is linked and plain `static` otherwise |
| `void cd_trace_push(const char* file, int32_t line)` | writes at `cd_trace_len % 32`, then increments |
| `cd_build_id` | the build identifier, a `static const` of the C type of `u128`, `0` where stack traces are off; `intrinsic stack.buildid` reads it |
| `int32_t cd_stack_here(uintptr_t* out, int32_t capacity)` | `intrinsic stack.capture`: the frames of the caller as offsets, at most `capacity`, where stack traces are on; the intrinsic is `0` otherwise |
| `void cd_trace_print(void)` | `intrinsic trace.print`: the trace block below, when `cd_trace_len > 0` |
| `bool cd_text_eql(cd_T_slice_const_uint8_t a, cd_T_slice_const_uint8_t b)` | `intrinsic text.eql`: equal lengths and `__builtin_memcmp` |
| `int32_t cd_utf8_next(cd_T_slice_const_uint8_t s, int32_t* offset)` | `intrinsic utf8.next`: decodes one scalar at `*offset` and advances past it; an invalid or truncated sequence gives `0xFFFD` and advances by one |
| `void cd_report_error(const uint8_t* name, int32_t len)` | `intrinsic error.report`: writes `error: `, the name and a newline through `cd_libc_write_stderr`, then calls `cd_trace_print` |
| `<to> cd_f2i_wrap_<from>_<to>(<from> v)` | saturating conversion, `NaN` to `0` |
| `<to> cd_f2i_trap_<from>_<to>(<from> v, const char* file, int32_t line)` | panics "float cast out of range" when not representable |
| `cd_alloca(n, a)` | a macro, since the memory must belong to the caller's frame: `n` bytes aligned to `a`, through `__builtin_alloca` (`_alloca` on MSVC) of `n + a - 1` bytes with the address rounded up |
| `uint16_t cd_err_from_<E>(<E> v)`, `<E> cd_err_to_<E>(uint16_t code)` | one pair per enum used by `enum.error` or `error.enum`: a `switch` from each member's value to its error number and back |

`<from>` and `<to>` are the IR type names (`f64`, `i32`). Integer overflow checks are written in
place with `__builtin_add_overflow`, `__builtin_sub_overflow` and `__builtin_mul_overflow` and a
call to `cd_panic`, not through helpers. Every `check` calls `cd_panic` with the message of its
kind from [../language/memory.md](../language/memory.md#build-modes-and-illegal-behavior), exactly
as written there.

### Output of a panic

On standard error, through `cd_libc_write_stderr`:

```
panic: <message>
  at <file>:<line>
error return trace:
  <file>:<line>
```

The `at` line is left out when the panic has no source position, as an access fault
([language/errors.md](../language/errors.md#access-faults)), whose frames give it. The trace block appears only when the trace is not empty and lists the recorded entries oldest
first, at most the last 32. `<file>` is the display path of the source ([ir.md](ir.md#grammar)).

When stack traces are on, a block of frames follows, one return address per line as an offset from
the start of the program's image, after the build identifier written as 32 lowercase hexadecimal
digits:

```
stack 0f3a9c2e7d4b1a6085e2c9f0b3d7a41e:
  #0 +0x1a2b3c
  #1 +0x1a2a10
```

The offset is lowercase hexadecimal without leading zeros; a freestanding program writes the
absolute address instead, without the `+`. `cdc` resolves such a block line by line to
` #<n> <file>:<line> in <Name>`, keeping the number of each frame, leaving out functions with
`[StackTraceHidden]` and keeping as it came a frame outside the program's functions that lies between two of them, and
leaving out the frames after the last of the program's, which are the start-up of the runtime.

### Output of an error from `Main`

```
error: <Name>
error return trace:
  <file>:<line>
```

then the exit code `1`, written by `cd_report_error`. The error name table is always emitted when
`Main` returns a `Result`.

## Types

| IR | C |
|---|---|
| `bool` | `bool` |
| `iN`, `uN` for 8 to 64 | `intN_t`, `uintN_t` |
| `i128`, `u128` | `cd_i128` and `cd_u128`, declared `__extension__ typedef __int128 cd_i128;` and its unsigned form where the compiler has them; otherwise a struct of two `uint64_t` with helper functions |
| `isize`, `usize` | `intptr_t`, `uintptr_t` |
| `f16` | `_Float16` where available, otherwise a struct of `uint16_t` converted through helpers |
| `f32`, `f64` | `float`, `double` |
| `c.*` | the C spelling (`long`, `unsigned char`) |
| `ptr<T>` | `T*`, `const T*` for `const`, `volatile T*` for `volatile` |
| `slice<T>` | `typedef struct { T* ptr; int32_t len; } cd_T_slice_<T>` |
| `slice<T> const` | `typedef struct { const T* ptr; int32_t len; } cd_T_slice_const_<T>` |
| `array<T, N>` | `typedef struct { T e[N]; } cd_T_array_<N>_<T>`, for locals, globals, parameters, returns and fields of structs the backend defines |
| `array<T, N>` field of an imported struct | the header's `T name[N]`; copying it as a value goes through `__builtin_memcpy` into the wrapper |
| `fn(sig)` | `R (*)(params)` through a `typedef` |
| `closure(sig)` | `struct { R (*fn)(void* ctx, params); void* ctx; }` |
| `dyn<I>` | `struct { void* self; const cd_T_vtable_<I>* vt; }`; the table of an implementation holds one slot per method of `I` (its own and those of the interfaces it extends), then one pointer to the same implementation's table for each interface `I` extends, transitively, which `dyn.up` loads |
| `optional<T>` | `typedef struct { T value; bool has; } cd_T_optional_<T>`; `payload(0)` is `value` |
| `result<T, E>` | `typedef struct { T value; uint16_t err; } cd_T_result_<T>`, shared by every error set; `uint16_t` alone when `T` is `void`; `haspayload` is `err == 0`, `err` reads the field |
| `errorset{...}`, `anyerror` | `uint16_t`; an `error` constant is its number from the `errorname` items; `error.error` casts are nothing |
| `struct` | `struct` with the fields in IR order and `_Alignas` where the IR alignment of the struct or of a field exceeds natural |
| explicit layout | `union` of one `struct` per field, each with a leading `char` padding array of the field's offset; a member struct whose field offset is not a multiple of the field's alignment is packed (`__attribute__((packed))`, `#pragma pack(1)` on MSVC), and the union has `_Alignas` of the IR alignment |
| `union` (tagged) | `struct { tag_t tag; union { ... } as; }` |
| `enum` | a `typedef` of the underlying integer; members are written as typed literals at each use |
| `opaque` | an incomplete `struct` |
| `void` local or field | omitted |
| `struct` with no fields | `struct` with the single member `uint8_t cd_empty`, since C has no empty struct |

In these names, `<T>` is the C spelling of the element type with `*` written `_p`, spaces written
`_` and any other character outside `[A-Za-z0-9_]` written `_xHH`: `cd_T_slice_const_uint8_t`,
`cd_T_array_4_cd_T_Hello_Vec2`, `cd_T_slice_int32_t_p`, `cd_T_optional_int32_t`.

### Layout assertions

For every struct the backend defines, and every imported struct the program uses:

```c
_Static_assert(sizeof(cd_T_Hello_Vec2) == 8, "layout of Hello.Vec2");
_Static_assert(_Alignof(cd_T_Hello_Vec2) == 4, "layout of Hello.Vec2");
_Static_assert(offsetof(cd_T_Hello_Vec2, Y) == 4, "layout of Hello.Vec2.Y");
```

These make the C compiler verify the core's layouts (and, for imported structs, the C frontend's
reading of clang), on every build.

## Bodies

- Every local is declared at the top of the function; `live` and `dead` become nothing in C
  except where Debug requires a fill.
- Every block is a label; terminators are `goto`, `if (...) goto ...; else goto ...;`, `switch`
  with `goto` in each case, `return`, and the unreachable and panic forms below.
- The IR already sequences every operation through temps, so each C statement has at most one
  side effect and C's unspecified evaluation order never matters.
- A constant `stackalloc` is already an array local in the IR. `alloca T, n, init` is
  `(T*)cd_alloca(n * sizeof(T), _Alignof(T))`, never a variable-length array, followed for `zero`
  by `__builtin_memset` with `0` and for `fill` with `0xAA`; `undef` writes nothing. The byte
  count is computed in `size_t` without a check: a count that overflows it is illegal behavior,
  like any stack overflow.
- `slice(place, a, b)` is `{ a == 0 ? base : base + a, b - a }`, where `base` is the slice's `ptr`
  or the array's `e`: the empty slice has a null `ptr`, and adding even `0` to a null pointer is
  undefined in C.

### Arithmetic

C's integer promotions differ from the IR's typed operations, so every operand is cast to the IR
operation's type and every result back to it:

| Mode | Emitted |
|---|---|
| `wrap` | the operation on the unsigned type of the same width, then converted to the result type |
| `trap` | `__builtin_add_overflow` and its siblings on GCC and Clang; explicit range tests on MSVC and tcc; failure calls the panic handler |
| `assume` | the plain C operation; signed overflow is undefined in C, which is exactly the meaning |

- Shift counts are masked to the operand width, as the language requires.
- Division and remainder are guarded against zero, and signed division against `MIN / -1`.
- Float to integer conversions go through prelude helpers in `trap` and `wrap` (saturating); in
  `assume` they are plain casts.
- Conversion of an out-of-range unsigned value to a signed type is implementation-defined in C; the
  prelude asserts at compile time that the compiler uses two's complement, which every supported
  toolchain does.

### Checks, panics and unreachable

```c
if (__builtin_expect(!(i < s.len), 0)) cd_panic_bounds(i, s.len, "Program.csz", 12);
```

- `check` becomes a test calling a `noreturn` panic helper with the message and source location.
- `panic` calls the panic handler: the user's `[PanicHandler]`, or the prelude default.
- `unreachable(trap)` calls the panic handler; `unreachable(assume)` is `__builtin_unreachable()`
  or `__assume(0)`.

### Calls

- Arguments are already temps. Structs are passed and returned by value; `ref`, `out` and `in`
  are pointers.
- `closure` calls pass the context first. `dyn` calls load the function from the table and pass
  `self` first.
- A call through a function pointer always reaches a function of exactly the pointer's type, since
  any other call is undefined in C: the function of a closure takes `void* ctx` and converts it in
  its body, a table of `dyn` holds the thunks that take `void* self`, and the backend never casts a
  function to another function type.
- A function whose address converts to a function pointer type of a different C signature, such
  as a slot of an imported struct whose parameters are `const char*`, explicitly or implicitly, in
  a statement or in a constant initializer, is reached through an
  adapter: a `static` function of exactly the target type that converts its arguments, calls the
  function and converts its result. The address taken is the adapter's, so a call from C through
  the header's type is defined. A conversion of a function pointer value, one already stored in a
  local, field or parameter, is written as the C cast, as the program states it, so a value meant for
  a header's slot is assigned from the function itself.
- Calls of a function with linkage `c.macro` are written as a call of the macro name, as the bare
  name for a function with no parameters and the `template` form, or as the template with its
  arguments and the C spellings of the instance's type arguments substituted. A `ref` argument is written as the lvalue it points to, `(*t)`,
  and a call returning `void` as a statement.
- A function or global with a section is declared with `__attribute__((section("name"), used))`
  on GCC, Clang and tcc; on MSVC a function with `__declspec(code_seg("name"))`, and a global with
  `#pragma section("name", read, write)`, `read` alone for an immutable one, and
  `__declspec(allocate("name"))`.
- A `weak` export is declared with `__attribute__((weak))` on GCC, Clang and tcc. On MSVC its body
  is written as `<name>_default`, and
  `#pragma comment(linker, "/alternatename:<name>=<name>_default")` makes it the definition when
  no other is linked.
- A `noalias` parameter is declared `T* restrict`. The function of an `[Interrupt]` handler gets
  the attribute of [../language/c-parity.md](../language/c-parity.md#alignment-aliasing-and-interrupts).
- A variadic call passes the variadic arguments as written; C's default argument promotions apply,
  which is the C meaning.

### Atomics and threads

`Interlocked` and `Volatile` map to `__atomic_*` builtins on GCC, Clang and tcc and to the
`Interlocked` intrinsics on MSVC, both of which work on ordinary objects, unlike `_Atomic` types.
tcc defines the `__ATOMIC_*` orders only in its `<stdatomic.h>`, so a program that uses atomics
includes it there, under `#if defined(__TINYC__)`.
`_Thread_local` implements `[ThreadStatic]`.

## Debug information

In Debug and ReleaseSafe, each statement is preceded by `#line <line> "<file>"`, so the C
compiler's debug information points at the CΔ source. Locals and fields keep their source names,
so a debugger shows them. ReleaseFast and ReleaseSmall omit `#line` unless `DebugSymbols` is set.

When `DebugSymbols` is set, which is the default in Debug and ReleaseSafe, the build also writes
debugger formatters generated from the IR (D159), next to the output, named after the package and
holding the C names the backend emits for the types of the program:

| File | Debugger | Loaded by |
|---|---|---|
| `<PackageName>.gdb.py` | GDB | `source <file>`; it appends a pretty-printer lookup to `gdb.pretty_printers` |
| `<PackageName>.lldb.py` | LLDB | `__lldb_init_module(debugger, globals())` after the file is executed as a module under a name without dots, which `command script import` refuses for `<PackageName>.lldb`; it registers the summaries and synthetic children in the category `cdelta` and enables it |
| `<PackageName>.natvis` | Visual Studio and the MSVC debugger | the debugger's natvis directory or the project's `.natvis` item |

They show `string` as its text, a slice as `len = n` with its elements as children, `result` as
`Ok(value)` or `Err(Name)` with the error's name, `optional` as `None` or its value, a `[Union]` as
its active member and its payload, and an enum by member name, or by `Name(value)` for a value that
names no member. Text longer than 4096 bytes and slices of more than 1000 elements are cut. A
`result<void, E>` is a bare `uint16_t` in C, so it is shown as a number, and a `.natvis` file has
no rule for an enum, whose C type is a `typedef` of an integer that the Visual Studio debugger
sees as the integer. The error names are those of the program's `errorname` items. A release
build has no `DebugSymbols` by default, so `cdc publish` ships none of these files unless the
project sets it.

### Frames

With `StackTraces`, the prelude has `cd_stack_capture`, which the panic calls before its handler:

- on Windows it calls `RtlCaptureStackBackTrace`, which needs no frame pointer, and stops at the
  first frame of address zero;
- elsewhere it starts at `__builtin_frame_address(0)` and follows the chain of frame records, each
  holding the caller's frame pointer and the return address (at `fp` and `fp + 1` on x86, x86_64 and
  AArch64, at `fp - 2` and `fp - 1` on RISC-V), and stops at 32 frames, at a null pointer, or at a
  frame pointer that is misaligned or does not grow toward the base of the stack;
- on WebAssembly it records nothing, and the module keeps its name section in every mode;
- offsets are taken from `__ehdr_start` on ELF, `__ImageBase` on Windows and `__dso_handle` on
  Mach-O; a freestanding program writes absolute addresses.

The build identifier is a constant of 128 bits, `cd_build_id`, the first half of the SHA-256 of the
generated C, without the constant itself, and the compiler flags. The build writes
`<PackageName>.symbols` next to its debug information, UTF-8 text with `\n` line ends: a first line
`cdelta-symbols 1 <build id>`, then one line per function with three fields separated by a tab, its
C name, `hidden` when it carries `[StackTraceHidden]` or `-`, and its IR `Name` last, so that the
spaces a name holds need no quoting. `cdc` resolves a block whose identifier matches with
`llvm-symbolizer` of the toolchain, inlined frames included, and turns C names into IR names through
that file. A block it cannot resolve is printed as it came, followed by one line
` note: not resolved: no symbols for build <build id>`,
` note: not resolved: llvm-symbolizer not found` or
` note: not resolved: no dSYM for <output>`.

A Mach-O executable keeps no DWARF: it stays in the object files. A build for macOS with debug
information that is not stripped therefore runs `dsymutil` of the toolchain on the output, which
writes `<output>.dSYM` next to it, and `cdc` resolves Mach-O offsets as addresses from the start of
the `__TEXT` segment. Without `dsymutil` the build goes on, and its blocks are printed with the last
note.

## C compiler flags

| Flag | Why |
|---|---|
| `-std=c11` | the generated C is C11, with compiler extensions guarded by feature tests; an extension type is named once, by a `typedef` marked `__extension__`, so `-pedantic` accepts it |
| `-fno-strict-aliasing` | CΔ allows reinterpreting memory through pointers, as C# does |
| `-ffp-contract=off` | no fused multiply-add contraction, as C# |
| `-fwrapv` is **not** used | `assume` relies on signed overflow being undefined |
| `-w` | the generated C is not the user's code; CI compiles it with `-Wall -Wextra -Werror -pedantic` instead |

| Mode | Flags |
|---|---|
| Debug | `-O0 -g` |
| ReleaseSafe | `-O2 -g` |
| ReleaseFast | `-O3` |
| ReleaseSmall | `-Os` |

MSVC receives the equivalent options (`/std:c11`, `/Od`, `/O2`, `/O1`, `/Zi`, `/fp:precise`).
`StackTraces` adds `-fno-omit-frame-pointer -mno-omit-leaf-frame-pointer`, and `/Oy-` with MSVC on
32-bit x86.

## Delivering C

`EmitC=true` or `cdc build --emit-c` keeps `<PackageName>.c`, `<PackageName>.libc.c` and
`<PackageName>.h`, with a `CMakeLists.txt` that declares
`project(<PackageName> VERSION <Version> LANGUAGES C)` (with `CXX` for `CppSource` items and `ASM`
for `AsmSource` items), one `add_library(<PackageName> ...)` of the generated, `CSource`,
`CppSource` and `AsmSource` files, each path quoted and each source with its own `Flags` as its
compile options, whose kind follows
`BUILD_SHARED_LIBS`, the alias `<PackageName>::<PackageName>` for `FetchContent`, the header's
directory as a `PUBLIC` include directory, the `CIncludeDir` and `CDefine` items as the include
directories and compile definitions of the source files they apply to, as
[modules-build.md](../language/modules-build.md) scopes them (those of a package and of the
packages it depends on for its `CSource` files, all of them for the generated files), named as
those are, `C_STANDARD 11` with `C_STANDARD_REQUIRED`,
`C_VISIBILITY_PRESET hidden`, the `NativeLibrary` items as link libraries, and no definition of
the build mode, which is already in the generated C. Together they build with any C11 compiler for
the same target with no file but the `CSource` files and their headers, which is how CΔ code is
handed to a C project that does not use `cdc`.
