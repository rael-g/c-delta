# 311. The cdl extension and the language server

Date: 2026-12-16

## Status

Accepted

Amended by [322. The csz extension](0322-the-csz-extension.md)

Amended by [315. Roslyn editor services](0315-roslyn-editor-services.md)

## Context

A CΔ source named `.cs` was opened by the C# tooling as C# of .NET: it bound a file with no project
against the .NET libraries, called a needed `using Std;` unnecessary, and offered fixes that leave
the subset or change its meaning, such as `readonly` on a method that mutates a field.

## Decision

A CΔ source is a `.cdl` file, and `cdc lsp` is its whole language server. CΔ sources take the
extension `.cdl`; the syntax stays that of C#, and Roslyn parses and binds them as before. `cdc lsp`
serves completion, hover, signature help, go to definition, references, rename, formatting and code
actions, computed by Roslyn's editor services over the references of the CΔ build, so only what the
corelib, the std and the packages declare is offered. A code action is applied in memory and the
rules of CΔ run on the result; it is offered only when it adds no error. The server comes first, the
extension follows, so no step leaves the editor without completion.

## Consequences

Not recorded.
