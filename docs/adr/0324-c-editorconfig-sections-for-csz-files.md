# 324. C# editorconfig sections for csz files

Date: 2026-12-18

## Status

Accepted

Amended by [327. No lowering of CΔ errors by options](0327-no-lowering-of-c-errors-by-options.md)

## Context

A `.csz` file took only the sections whose pattern matched `.csz`, so the `.editorconfig` that
`dotnet new editorconfig` writes, with its `[*.cs]` and `[*.{cs,vb}]` sections, formatted and
analyzed nothing of CΔ, and every project had to repeat its rules under `[*.csz]`.

## Decision

The `.editorconfig` sections of C# apply to `.csz` files. The syntax of a `.csz` file is that of C#,
and so are its style options: the formatter and the analyzers read the options of a `.csz` file as
those of the same path named `.cs`, then apply the sections that match `.csz` over them.

## Consequences

The template of .NET serves CΔ as it is, and `[*.csz]` holds only what differs.
