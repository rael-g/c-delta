# 251. NativeAOT publication of cdelta-roslyn

Date: 2026-12-05

## Status

Accepted

Amends [245. Native cdc and compilation hooks](0245-native-cdc-and-compilation-hooks.md)

## Context

The spike published the frontend and the subset checker for `linux-x64` as a library of 36 MB that
depends only on libc and libm, bound a project with the std in about 0.15 s, and gave diagnostics
and IR byte identical to the managed frontend over every conformance source.

## Decision

`cdelta-roslyn` is published with NativeAOT, and the hosted fallback of D245 is dropped. Trimming
warns inside Roslyn without any case hitting it, so a CI comparison over the conformance sources,
not a suppression, is what keeps that true.

## Consequences

Not recorded.
