# ADR 0005 — Immutable document snapshots + commands

- Status: Accepted (2026-10-18)

## Decision
`ProjectDocument` is an immutable record graph with immutable collections. All edits are
`IDocumentCommand`s producing a new snapshot; `DocumentStore` keeps undo/redo as snapshot stacks
and publishes `DocumentChanged` with a `ChangeSet`. Transactions group commands into one undo step.

## Consequences
+ Trivial, reliable undo/redo; safe sharing of snapshots with background computations (DRC, routing)
  and the renderer; easy testing.
+ Natural basis for macro recording / scripting later.
− Some allocation overhead; must measure with large projects (target: 300 wires edits feel instant;
  50k pins net build < 20 ms).
