# 346. What a plugin library over C needs

Date: 2026-12-24

## Status

Accepted

## Context

A shared library written in CΔ that implements C contracts, loaded by name by a host and built as a
step of another build system, met gaps: an export could not take the types of the header it
implements, and nothing checked its signature against that header; the soname always carried the
major version; the build system had no way to know which files a `cdc build` read, so it never
reran it; and a substitute declared outside tests failed at its uses, not at its declaration.

## Decision

An exported signature may use the raw types of an import, by value or by pointer, and the
generated header includes that import's header. An export whose C name is a function an import
declares implements it, and a different signature is `CD6023`. The property `Soname` sets the
soname of a Linux shared library, written under that name alone. `--dep-file <path>` writes a
make dependency file of every file the build read. A shared library hides the symbols of the
static libraries it links, as it hides everything but its exports. The hook of
`CDelta.Testing.Substitutes` reports a `Substitute<T>` outside a test build at the attribute.

## Consequences

A plugin is written against its contract's header and checked against it, loaded by the name the
host asks for, and rebuilt when its inputs change by any build system that reads make dependency
files, which make, Ninja and Zig's build system all do.
