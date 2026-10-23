# Proposals

Proposals are **not binding** ([doc-conventions.md](../doc-conventions.md) §6). Agents never implement from a
proposal; accepted content is first written into the specification that owns the topic.
Proposals may be written in Vietnamese for the owner's review ([doc-conventions.md](../doc-conventions.md) §5).

| Proposal | Status | Outcome |
|---|---|---|
| `ui-workspaces/` (removed 2026-10-23) | Superseded | Rewritten in English as [docs/ui/](../ui/README.md) |
| [documentation-framework-proposal.md](documentation-framework-proposal.md) | Partly adopted (2026-10-23) | See the review below |
| [automotive-cad-enhancement-proposals.md](automotive-cad-enhancement-proposals.md) | Draft, not reviewed | Roadmap ideas beyond v1; review after M7 |

## Review: documentation-framework-proposal.md (2026-10-23)

The proposal's aim is right: one source of truth, no behaviour invented while coding, specs precise enough
to test. Part of its diagnosis was written while `docs/ui/` still held placeholder files and is out of date.
Moving every document into six volume folders was **not** adopted. The same benefit comes from classifying
the files and mapping each topic to one file, without breaking links.

### Adopted

| Proposal point | Where it now lives |
|---|---|
| Single source of truth, link instead of copy (§4 step 4) | [doc-conventions.md](../doc-conventions.md) §2 (topic → one file) |
| Developers must not invent engineering logic (§1.2.2) | [doc-conventions.md](../doc-conventions.md) §3 "No invented values" |
| State transition tables for drawing tools (§1.2.3) | [doc-conventions.md](../doc-conventions.md) §4.1; required for `Ready` in [ui/README.md](../ui/README.md) §3 |
| Pre/postconditions per command (§1.2.4) | [doc-conventions.md](../doc-conventions.md) §4.2 |
| DRC entries with bilingual message and click-to-zoom (§2, vol. 2) | [doc-conventions.md](../doc-conventions.md) §4.4 |
| Given / When / Then acceptance (vol. 6) | [doc-conventions.md](../doc-conventions.md) §4.1 |
| Documents grouped by purpose and audience (§2) | [README.md](../README.md): reading paths + class column |

### Not adopted, and why

| Proposal point | Reason |
|---|---|
| Move all files into `01-product-definition/` … `06-verification-acceptance/` | Source and tests cite about 120 doc paths (e.g. `docs/07-ui-ux.md section 4`), plus CLAUDE.md, ADRs and cross-links; a mass move breaks them and splits git history for no new content |
| Delete the 0-byte files in `docs/ui/` | Out of date: `docs/ui/` is now the complete UI spec; `docs/m5b-schematic-ui/` has already been folded into it |
| Shell layout "menu bar, 36 px command bar, right Properties sidebar, bottom drawer" | Contradicts frozen UI decisions: ribbon, Properties in the left column (D-09), docked Output ([ui/decisions.md](../ui/decisions.md)) |
| Golden sample "Cabinet & Pump" | Industrial panels are out of v1 scope (ADR 0014); v1 samples are automotive |
| DRC ranges `DATA001–015`, `ELEC001–020`, `HARN001–015` | Invented ranges; the real catalogue (22 rules) is [06-harness-engine.md](../06-harness-engine.md) §8; rules are added one by one with tests |
| Project folder `.dcadproj` | The format uses `*.dcad` ([05-file-format.md](../05-file-format.md)) |
| Wire numbering "by sheet coordinates" | Real schemes are `Sequential`, `PerSheet`, `BySignal` ([06](../06-harness-engine.md) §2) |
| Bundle formula and wire-end allowance as new content | Already specified in [06](../06-harness-engine.md) §5–§6 |
| Duct fill ratio | Panel domain (later plugin, ADR 0014) |
| Standards list as requirements | Standards are background until a spec quotes the exact rule ([doc-conventions.md](../doc-conventions.md) §3) |

### Real gaps found (fill in the owning step, not now)

| # | Gap | Owner document | When |
|---|---|---|---|
| G1 | State tables for the existing tools (Select, Wire, Move, Place symbol, continue off-sheet wire) | `ui/schematic/items/selection-editing.md`, `wires.md`, `symbols-devices.md` | Before U3.2–U3.4 become `Ready` |
| G2 | Catalogue of existing `Dcad.Core` commands with pre/postconditions | [04-domain-model.md](../04-domain-model.md) (new section) | U1.7, together with the new commands of [ui/core-changes.md](../ui/core-changes.md) |
| G3 | Effect of protections (tape, conduit) on bundle diameter | [06](../06-harness-engine.md) §6 | Before U4.4 / U4.6 |
| G4 | Number entry per UI language (`,` vs `.`) in Properties and dialogs; parsing stays invariant in Core | `ui/shell/shell.md` SH-09 | Before U2 |
| G5 | Proposed project-level performance budgets (open 50 pages, pan / zoom frame time with 5 000 items, no per-frame allocation on the render path) | [10-implementation-plan.md](../10-implementation-plan.md) task rows | Owner decides (open-questions D8) |

G1–G4 are also listed in [ui/PLAN.md](../ui/PLAN.md) §2, where agents look before setting items `Ready`.
