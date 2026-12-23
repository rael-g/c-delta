# 163. Toolchains per target

Date: 2026-11-26

## Status

Accepted

## Context

Not recorded.

## Decision

Toolchains are installed per target on request, from a pinned list. Mature cross toolchains exist
per target (wasi-sdk, the Arm GNU toolchain, llvm-mingw); `cdc toolchain install` fetches the right
one by hash, so no single toolchain is a dependency of CΔ.

## Consequences

Not recorded.
