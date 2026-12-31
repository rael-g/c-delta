# 355. An import reads the builtin headers of its own libclang

Date: 2026-12-25

## Status

Accepted

Amends [344. Std modules, registry and libclang of the native compiler](0344-std-modules-registry-and-libclang-of-the-native-compiler.md)

## Context

The builtin headers of a C compiler, as `stddef.h`, `stdatomic.h` and the intrinsic headers
`immintrin.h` and `arm_neon.h`, belong to that compiler and its version: their inline bodies call
builtins only that compiler knows. An import gave libclang the compiler's whole search list, these
headers included, so libclang read the builtin headers of another clang, or of GCC, and any header
that includes the intrinsics failed with `CD6001`, as a platform library does on MinGW.

## Decision

- `cdc` carries the builtin headers of the libclang it loads, those of the LLVM release of that
  exact version, beside libclang in its archive and its package. The build fetches them from that
  release, pinned by URL and SHA-256; they are never in the repository.
- An import parses with libclang's builtin search turned off, the carried headers first among the
  system directories, the toolchain's C library and SDK directories after them, and the toolchain's
  own builtin directory last, after every other directory, so a header only the compiler ships, as
  `omp.h` or `quadmath.h`, is still found.
- The toolchain's builtin directory is asked of its compiler, not guessed from its place in the
  search list: the library directory of `zig env` for zig, the resource directory for clang, the
  `include` and `include-fixed` files of gcc, the install directory for tcc.

## Consequences

Every header the toolchain compiles is importable, whichever compiler and version the toolchain
is. What an import reads of the builtin headers is libclang's: a macro that only the compiler
defines as a constant may have no value, and a header that only libclang ships imports while the C
compiler then fails on it. The archive grows by the size of the headers.
