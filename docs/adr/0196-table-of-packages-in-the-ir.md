# 196. Table of packages in the IR

Date: 2026-12-04

## Status

Accepted

## Context

Each package is its own Roslyn compilation, so two packages may declare one full name, as C#
assemblies may, and only the export header of the root package is generated; both need the package
in the IR, not in a flag or in keys made unique only where they collide, which would rename
declarations when an unrelated package is added.

## Decision

The IR has a table of packages, and every source declaration belongs to one. The corelib is a
package of the table; tuple structs, whose identity is their structure, and C and synthetic
declarations belong to none. A key is unique within its package, references to other packages are
written `<PackageName>::<Key>`, since keys already contain `/`, and C names and caches hash the
qualified key of every package, the root included, so they do not change with the package being
built.

## Consequences

Not recorded.
