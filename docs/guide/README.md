# Guide

How to write clean CΔ. Most CΔ code holds no pointer and frees nothing by hand: memory follows three
patterns, the allocator is a parameter, the tests find every misuse, and C libraries arrive as
spans, strings, results and interfaces. Each page takes one theme, with a short before and after in
C or C# and in CΔ.

Every example is a sample under `samples/` that the CI builds and runs, shown here from its file
(D290).

| Page | Theme |
|---|---|
| everyday.md | code without pointers: spans, strings, results, collections, `foreach`, `using` |
| memory.md | the three patterns: the stack, an arena per phase, an owner with `using` |
| allocators.md | the allocator as a parameter, and swapping it without touching the code |
| safety-net.md | the debug allocator in every test: leaks, double frees and writes past a block |
| errors.md | errors as values: `Result`, `Try` and the error return trace |
| abstraction.md | constrained generics first, `Interface<I>.Of` to mix implementations, `[Union]` for closed sets |
| c-libraries.md | a C library used as CΔ, through a projection of part of libc |
| annotations.md | the cheatsheet of annotations: the C, the fact it leaves out, and what CΔ, C# and Zig get |
| pointers.md | when a pointer is the right tool: small, confined `unsafe` behind a safe API |
| antipatterns.md | a hidden global allocator, raw pointers in public APIs, a service locator, `Free` where an arena fits |
