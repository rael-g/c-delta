# 272. Hot reload by patching

Date: 2026-12-06

## Status

Accepted

## Context

Reloading a shared library asks the program to split into a host and a library and to keep no state
in the library.

## Decision

Hot reload patches functions inside the running process, in place of reloading a shared library.
Patching asks nothing: the compiler knows from the IR which functions changed, compiles only those
into a small shared library whose every other reference is an external of the running process, and
the system loader loads it, so no linker of CΔ's own is needed and the new code has debug
information. A jump written at each old entry sends calls to the new body, so globals, function
pointers and interface values stay valid. The patcher is linked only into hot reload builds, so a
normal build carries no runtime.

## Consequences

Code signing that forbids writing code, as on iOS and consoles, rules those platforms out.
