# HADR-0002 - One wire number per run

**Status:** Accepted at G2, 2026-12-25 (D-H68); proposed 2026-12-23 by the agent from D-H09 ("Theo bạn đề xuất") and review finding 9.
**Changes** the project invariant "wire numbers are unique" (`docs/04-domain-model.md` §5 item 1, `DocumentValidator`
`WIRE_NUMBER_DUPLICATE`).

## Context

D-H09 keeps a wire's number on both sides of an inline connector, so the shop finds wire 1023 in W1 and in W2. After
HADR-0001 these are two wires with one number, and today's validator rejects any project in which two wires share a number:
*Insert inline connector* could never run.

## Decision

1. A **run** is the set of wires joined through the two points of `dcad/inline-connector` functions where each side of
   the cavity holds exactly one wire; at a branch the run stops (D-H42, [derived-data.md §5](../2-design/derived-data.md)).
   Computed in Core (`WireRuns.Of(document, catalog)`).
2. `WIRE_NUMBER_DUPLICATE` becomes: two wires share a number only when they are in one run. Two runs never share one.
   Inside a run every piece has the run's number (`WIRE_RUN_NUMBER_MIXED` otherwise).
3. Commands act on the run: typing a number on one piece renumbers every piece (one step); *Lock number* locks the run;
   `RENUMBER` (`WireNumberer`) gives each run one number, ordered by its first piece; a new piece made by HADR-0001 takes
   the run's number. A piece that leaves its run (its end moved off the inline connector, `ReconnectWireEnd`) takes the
   next free number, and the command says so; copy and paste give each pasted run one new number.
4. Telling the pieces apart is derived, never stored: `W1-1023` (harness tag + number) in tables, markers that ask for it
   (D-H41), DRC messages and search results. A piece in no harness is shown `?-1023`.
5. The Wires table keeps one row per piece, with a Harness column; *Group by run* folds them. `FIND 1023` finds every piece.
6. Cross-references and the schematic show the number alone; the inline mark between two pieces says where they meet.

## Consequences

- Core's validator needs the device functions of inline and bulkhead connectors (it already resolves parts through the
  catalog). `WireRuns` is a small union-find over those functions, cached per snapshot like `DeviceFunctions.All`.
- Every place that finds a wire by number (search, reports, CLI, the wire picker) must expect several wires: they get a
  helper `WireRuns.Pieces(number)`; an architecture test lists the readers of `Wire.Number` that may assume uniqueness.
- Removing an inline connector (HADR-0001 §6) leaves one wire with the number: nothing to renumber.

## Alternatives considered

| Alternative | Why not |
|---|---|
| Unique within each harness | A wire's harness is derived; a change of location would make a project invalid; unassigned wires would clash |
| A circuit number shared by the run plus a stored piece suffix (`1023.1`, `1023.2`) | Two numbers to keep in step; the shop reads the suffix as part of the number; the owner chose one number |
| Keep numbers unique and print the same "label text" on both pieces (`MarkerText`) | The tables, the test table and the schematic would still show two different numbers for one circuit |

## References

D-H09, D-H37, D-H41; HADR-0001; `docs/04-domain-model.md` §5; `src/Dcad.Core/Validation/DocumentValidator.cs`.
