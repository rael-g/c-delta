# 357. A static library is position independent

Date: 2026-12-25

## Status

Accepted

## Context

A static library of CΔ is meant to be linked by C and C++ builds of any kind, an executable or a
shared library. Its objects were compiled as each compiler compiles by default, which some
compilers make position dependent on targets that tell the two apart, so the library could not be
linked into a shared library there, and no document said whether it could.

## Decision

- Every object of a static library output is position independent code: the generated C, the C of
  the std and the C of `Static` packages, on every target whose code is not position independent
  already, through the toolchain's own flag. Visibility is unchanged by it.

## Consequences

A static library of CΔ links into an executable and into a shared library with every toolchain.
On the few targets where position independent code costs a register or an indirection, a static
library linked into an executable pays it too.
