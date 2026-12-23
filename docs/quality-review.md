# Quality review

How CΔ evaluates what it has built and refactors it: the review of
[M11](roadmap.md#m11-consolidation) over everything, and the same review scoped to what each arc of
M12 changed. A review changes the design only through the documents and new decisions, and the
implementation only through refactorings the tests guard or through those decisions.

## Findings while working

The review does not wait for M11. From the first CΔ code written for real use, the std of M7, and
above all while M10 ports the compiler, every defect or friction of the language, the std or the
design that the work meets is recorded as a finding when it is met, in the form
[below](#findings), with:

- where it was met: the milestone, the file and the symbol;
- the smallest CΔ code that shows it;
- the criterion it breaks and its class;
- what was written instead, named by its file and symbol, so M11 finds every place to revisit; never
  a comment in the source.

A finding is recorded, not acted on: the work continues with what the documents say, so the port
does not chase a design that moves under it and the output of the two compilers of M10 stays
comparable. A finding that blocks the work is not a finding but a question to the owner, as for any
silence or contradiction of the documents. Friction counts as much as defects: code that is longer,
less safe or harder to read in CΔ than in C# for the same thing is a finding even when the documents
decide it. These findings are the first input of M11.

## Layers

The review goes through five layers in this order, since each constrains the next and refactoring
code toward a design about to change is wasted work:

1. **Principles**, in [vision.md](vision.md): each still decides real questions. A principle that
   never decided one, or that the design keeps contradicting, is a finding.
2. **Decisions**, every one of the [decision records](adr/README.md) in order: its reason is still
   true, its premises (a measurement, a platform, a tool, what M10 taught) still hold, and no later
   decision made it partly obsolete without saying so.
3. **Design**: every normative document listed in [README.md](README.md) and everything they fix
   that someone can observe: the subset and its rules, the IR and its text format, the diagnostic
   codes and messages, the corelib and the std, the commands, options and properties, the generated
   names and files, and the structure of the documents themselves.
4. **Choices**: the tools and libraries the project depends on (Roslyn, libclang, the C
   toolchains, the test framework, every package of
   [compiler/engineering.md](compiler/engineering.md#packages)):
   each is still the best fit for its use, pinned, and replaceable behind its boundary.
5. **Implementation**: every project of [compiler/architecture.md](compiler/architecture.md), the
   corelib, the std, the tests and the scripts of `eng/`.

## Criteria

### Design and decisions

- **Reason and test.** Every rule has a reason, in a decision or in its own text, and a test or a
  conformance case that fails without it.
- **One place.** A fact is stated in one document and linked from the others. Two documents that
  state one fact differently are a finding, whichever is right.
- **No orphan.** Every feature serves a principle or a real program: the samples, the compiler of
  M10, KernelEngine. One that serves none is removed or moved to the later list of the roadmap.
- **One way.** Two forms for one thing need a reason that names what each is for.
- **Least surprise.** Code that compiles as C# and means something else in CΔ is a finding.
- **Edges.** Every rule says what happens when its input is empty, at its maximum, invalid, or on a
  target where it does not apply. A case left to the implementer is a finding.
- **Cost.** Every feature says what it costs in compile time, code size or run time where that
  cost matters, and a cost nobody measured is a finding.
- **Verdict.** Each decision ends the review as holding, or replaced by a new decision that cites
  it. A decision already published is never edited.

### Implementation

- **Matches the design.** Code that does what the documents do not say, or the opposite, is a
  finding against the code or the document, decided by the design.
- **Boundaries.** Dependencies between projects are those of
  [compiler/architecture.md](compiler/architecture.md), and a portable project uses only what
  [compiler/engineering.md](compiler/engineering.md#portable-projects) allows.
- **Measures.** Duplicated blocks, the length and the branching of methods, the length of files,
  unreachable code, and public members used by nobody outside their project. Every diagnostic of
  [compiler/diagnostics.md](compiler/diagnostics.md) has a test that raises it, and every
  instruction of [compiler/ir.md](compiler/ir.md) a golden file that shows it.
- **Performance.** Compile time and memory of the self-build and the samples, and the size and
  speed of the generated code, measured before and after every refactoring that could move them.

M11 starts by measuring these on the whole tree; a decision then fixes the thresholds from what was
measured, and from then on CI fails above them.

## Findings

A finding names where it is, what is wrong, the criterion it breaks and its class:

| Class | Meaning |
|---|---|
| wrong | a contradiction, an unsound rule or a bug |
| gap | a case no rule decides |
| debt | it works, and costs more to change, test or understand than it should |
| taste | a matter of style; changed only together with another change |

It ends in one of four ways:

- **Refactoring**: the structure changes and the meaning is kept, as the rules [below](#refactoring)
  say for the design and for the implementation.
- **Design change**: a new decision, the documents and the tests that follow it. Until 1.0 a rule
  of edition `1` may change; from 1.0 on the change takes a new edition.
- **Accepted**: keeping it costs less than changing it, recorded as a decision with that reason,
  so a later review reopens it only with a new fact.
- **Removed**: the feature, the rule or the code goes, with its tests.

## Refactoring

Refactoring applies to the design as much as to the code: a design that grew by answers to questions
is restructured as code is, so that it reads as if it had been written at once.

### The design

- Documents are restructured freely: sections merge, split, move and are renamed, a fact stated in
  two places keeps one and the other links to it, and every link is updated in the same commit.
- Decisions are never edited or renumbered once published. Several decisions that together state one
  rule are refactored by a new decision that states the rule as it now is and names the ones it
  replaces, which are marked superseded by it, so reading the log in order ends at the current rule.
- A diagnostic code is never reused. Codes that merge, split or change meaning get new codes, and
  the old ones stay in the registry marked retired; a message that changes keeps its code only when
  the condition it reports is the same.
- Names a user sees, of the corelib, the std, commands, options, properties, the IR text format and
  generated files, change freely until 1.0, each with its tests in the same commit; from 1.0 on a
  change that breaks a program takes an edition.
- A design refactoring keeps what every program means: the conformance suite passes with only its
  names and codes updated. A refactoring that changes a meaning is a design change and takes a
  decision of its own.
- The design is refactored before the code that implements it, layer by layer.

### The implementation

- A refactoring keeps behavior and is its own commit; a change of behavior is never in the same
  commit.
- Code whose behavior no test pins gets that test first, in its own commit.
- Each step is small and leaves CI green.
- Within the implementation, boundaries come first, then data, then functions, since moving a
  boundary rewrites what is inside it.
- A refactoring that changes the generated C keeps it equivalent, and the golden files are
  regenerated in a commit that only regenerates them.
- Taste alone never starts a refactoring.
