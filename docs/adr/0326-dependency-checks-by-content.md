# 326. Dependency checks by content

Date: 2026-12-18

## Status

Accepted

Amends [323. Cost of the pre-push check](0323-cost-of-the-pre-push-check.md)

## Context

D323 expected the object cache to compile the C of the std once, but the std is not a unit of its
own: the backend writes one unit of the program and the functions of the std it reaches, numbered
over the whole module, so the cache shares only the runtime unit and programs that do not change.
The C was never the cost anyway, at a tenth of a case or less. The cost is that every build makes
the compilation of the std again and runs every diagnostic and analyzer over all of it, to learn
that the std has no error.

## Decision

A dependency is checked once for its content, not once per build. Within one process the compilation
of a source package is shared by its content: its name, its texts, its references, the corelib and
the preprocessor symbols, so the cases of a test run, the tests of `cdc test` and the editor make it
once. Across processes the verdict of a package, the errors it reports, is kept in the user's cache
by the SHA-256 of that content and of the compiler, and a package whose verdict is known is not
analyzed again. Splitting the std into a unit of its own waits for a measure that shows the C worth
it.

## Consequences

Not recorded.
