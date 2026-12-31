# 189. Tests and assertions

Date: 2026-11-27

## Status

Accepted

Amended by [276. Substitutes](0276-substitutes.md)

Amended by [279. Reflection for substitutes](0279-reflection-for-substitutes.md)

Amended by [283. Testing.TempDir in the first version](0283-testing-tempdir-in-the-first-version.md)

Amended by [199. Stack traces and assertions](0199-stack-traces-and-assertions.md)

## Context

Not recorded.

## Decision

Tests are methods beside the code or in a test project, and assertions panic. A `[Test]` lives in
the package it tests and sees its private members, or in a package with `IsTestProject` that sees
its public surface, as C# programmers expect. `Assert` keeps the names of xUnit and panics with the
values and the line of the call, in place of `Expect` functions returning `Result`, since each test
already runs in its own process. `[Theory]` takes its cases from `[InlineData]` and `[MemberData]`,
`[Test(Panics = ...)]` expects a panic, `Testing.Executable` and `Testing.TempDir` serve integration
tests, and `cdc test --target` runs on the target's runner. A reference with `Test="true"` is bound
in every build but brings its C only to test builds, so a helper package of tests never reaches the
program. Substitutes of interfaces come from a package outside the std,
`CDelta.Testing.Substitutes`. The compiler's own unit tests move into the files they test as each
component becomes CΔ in M10.

## Consequences

Not recorded.
