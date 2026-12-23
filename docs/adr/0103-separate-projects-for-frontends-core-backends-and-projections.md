# 103. Separate projects for frontends, core, backends and projections

Date: 2026-11-24

## Status

Accepted

## Context

Not recorded.

## Decision

Frontends, core, backends and projections are separate projects, with dependencies enforced by
references. Backends and projections see only IR. A backend receives the final IR, bodies included,
and compiles the whole program to a target; a projection reads only the declaration layer (D168) and
writes declarations in another language so that code there reaches a surface: the import stubs, the
CΔ and C# projections, Zig and plugins. Their inputs, guarantees and users differ, so they are named
apart: `CDelta.Projection.CSharp` and `CDelta.Projection.Zig`, over the shared `CDelta.Projection`.

## Consequences

Not recorded.
