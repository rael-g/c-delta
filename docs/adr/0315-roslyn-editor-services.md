# 315. Roslyn editor services

Date: 2026-12-17

## Status

Accepted

Amends [311. The cdl extension and the language server](0311-the-cdl-extension-and-the-language-server.md)

## Context

D311 has `cdc lsp` serve what Roslyn's editor services compute; writing them again for CΔ would give
fewer and weaker ones.

## Decision

The editor services of CΔ are Roslyn's own, published self-contained. They run in `cdelta-editor`, a
.NET program that `cdc lsp` starts, published self-contained with the compiler, so editing needs no
.NET installed. It is not NativeAOT, since those services compose their providers by reflection; the
compiler's path, `cdelta-roslyn`, stays NativeAOT. On top of them `cdelta-editor` adds the actions
of CΔ, such as the fix of each `CD` diagnostic.

## Consequences

Writing it in CΔ later starts from a parity table of those services.
