# 368. The record of hook runs and the comparison of the caches

Date: 2026-12-26

## Status

Accepted

## Context

The CΔ instantiation is compared with C# by replaying the record of the main pipeline run (D367).
Hook runs ask the same body provider but were not recorded, the comptime and hook caches are keyed by
SHA-256 identities that must match byte for byte, and the keys and entries followed the code rather
than the documents: the hook key held the build mode and options the table omitted, a hook whose
view embeds a file was silently not cached, identities wrote uppercase hex, and an entry was the
layout of the .NET `BinaryWriter`.

## Decision

- With every stage dumped, each hook run is recorded with the messages of D367 as
  `ir/hooks-generate.cdrec` and `ir/hooks-check.cdrec` of the package's intermediate directory, one
  of a dependency under its `packages/<name>/ir/`, written only when a hook of that kind is
  declared. The facts entry of a record gains an optional part with the hook kind, the
  `CDeltaInput` files (path and bytes) and the hash of the sources.
- `cdelta-stages hooks <record>` prints `hooks-<kind>.output`: for each hook its key, directory
  name, sources (name and bytes) and the diagnostics it reported; and `hooks-<kind>.diagnostics`
  the compiler's own. Both must equal the C# ones byte for byte.
- The core receives the identity of the compiler from its host; the C# pipeline passes the one it
  uses today, and the comparison hands the same text to `cdelta-stages`.
- The replay of each record in the conformance suite fills a fresh cache directory kept beside the
  record, with the identity texts. The CΔ replay must write the same file names and bytes, and a
  second CΔ run over the C# directory gives the same output and adds no entry. The records stay
  written with the cache off.
- A cache entry is written with the encoding of the binary IR format (D366), in both versions.
- The hook key holds the build mode, `LinkLibC`, test and build options, and the content of the
  files the hook's view embeds, as a comptime result's does; no hook is left uncached for embedding.
  Identities write lowercase hex.

## Consequences

Every cache entry made before this is a miss once. The hooks, the identities and the caches are
compared on real builds, and the std's file lock, times and eviction wait for the port of the
driver, before which only `cdelta-stages` uses the native cache.
