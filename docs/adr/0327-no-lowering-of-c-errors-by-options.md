# 327. No lowering of CΔ errors by options

Date: 2026-12-18

## Status

Accepted

Amends [324. C# editorconfig sections for csz files](0324-c-editorconfig-sections-for-csz-files.md)

## Context

D324 has builds read the options of `.editorconfig`, and with them
`dotnet_diagnostic.<id>.severity`, which can make any analyzer diagnostic a warning or nothing. The
rules of CΔ are analyzers to Roslyn, but an error among them says the source is not CΔ: a `try` that
no error stops reaches a compiler that has no lowering for it.

## Decision

No option lowers an error of CΔ. A severity option applies to a diagnostic of CΔ only when its own
severity is below error, as Roslyn already holds for its own errors; an option that names an error
of CΔ is reported as a warning and changes nothing. Warnings of CΔ and diagnostics of Roslyn keep
the options .NET gives them.

## Consequences

Not recorded.
