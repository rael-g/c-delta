# 1. Validity of CΔ programs as C#

Date: 2026-11-24

## Status

Accepted

## Context

Not recorded.

## Decision

A CΔ program is a valid C# program. Roslyn reports no error on it.

## Consequences

This gives every C# editor, formatter, refactoring and analyzer to CΔ for free, and it is what "no
new symbols" means in practice.
