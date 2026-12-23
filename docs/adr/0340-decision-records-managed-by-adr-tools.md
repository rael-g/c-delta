# 340. Decision records managed by adr-tools

Date: 2026-12-23

## Status

Accepted

## Context

The decisions lived in one file, `docs/decisions.md`, as numbered paragraphs. A decision had no
status and no mark of what replaced it, so D023 and D116 still read as valid after D245 replaced
them. Its reason and its consequences were not told apart from the rule. The file grouped decisions
by area, so the numbers ran out of order.

## Decision

Each decision is one record in its own file in `docs/adr`, in the format adr-tools writes and
managed with it: a number, a title, a date, and the sections Status, Context, Decision and
Consequences. The numbers of the old file are kept. Statuses and the links between records use the
wording of adr-tools: `Supersedes` and `Superseded by`, `Amends` and `Amended by`. A record may
change freely until it reaches origin; after that only its Status section changes, and a new
record supersedes or amends it. `eng/docs.sh` checks this through `eng/adr.sh`.

## Consequences

adr-tools works on the log: `adr new`, `adr link` and `adr generate toc`. Each record has its own
history in git. The old records keep their wording, split into the three sections, with
`Not recorded.` where the old text gave nothing for a section. The check refuses an edit of a
pushed record outside its Status section, a record out of the format, and an index that differs
from what `adr generate toc` prints.
