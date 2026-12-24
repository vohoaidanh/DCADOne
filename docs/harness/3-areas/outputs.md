# Area: outputs

Layer 3 of the harness design ([README](../README.md)). Status: **draft 2026-12-23 written ahead of G2 at the owner's
request; waits for G3.** Rows: Engine `Reports` (MC-44), rendered by the existing renderers (CSV, Excel plugin, PDF; D-102).

## Purpose

Every table and file the shop, purchasing and test need, for one harness or all; the overview of harnesses; release.

## Requirements met

HR-34, HR-101…HR-106, HR-109, HR-128; HR-107 (changes since release) is later (D-H20).

## Reports

Each is a report id of `ReportBuilder.Build`, for one harness or the project, in the export's language (`ReportText`), with
an *Option* column (D-H40) and a configuration filter.

| Report (id) | One row per | Columns |
|---|---|---|
| Connector chart (`harness-chart`) | cavity of an end | end, cavity, pin, wire, colour, size, terminal, seal, far end, note |
| Cut list (`cut-list`) | wire (and cable) | harness, wire, colour, size, type, cut length (*measure on site* if empty), strip A / B, terminal A / B, seal A / B, marker, note (*twisted with 1024*) |
| Splice list (`splice-list`) | splice | harness, splice, sleeve, wires, distance from the nearest connector |
| Test table (`harness-test`) | pair of points to test in one harness | from (end:cavity), to, expected (*continuity* / *insulated*), wire(s); ends at inline connectors (D-H41) |
| System test table (`system-test`) | run | from, to across harnesses, the pieces and connectors passed |
| Cable list, core table, cable cut list (`cables`, `cable-cores`, `cable-cut`) | cable / core | CA-12 |
| Stud table (`studs`) | ring | stud, ring, harness, wires, terminal |
| Slot overview (`slots`) | slot | holder, slot, device, value, page, real pins (CB-10) |
| Harness BOM (`harness-bom`) | part | part, description, quantity or length (housings, terminals, seals, plugs, rings, ferrules, sleeves; wire metres per type / size / colour; cable metres; protection metres; clips, grommets, glands) |
| Wire markers, harness labels (`markers`, `harness-labels`) | wire end / harness | marker text (number, or number + harness, D-H41), both ends; harness tag, part number, revision |
| Harness wire table (`harness-wires`) | wire | RT-03 columns; the main table of a harness with no topology |

## Behaviour

*In the Harness Studio (S6, S7):* the overview of harnesses (which harness meets which through a wall connector, an inline
connector, a gland or a shared ground point) is generated from the data; a harness is released as revision A, B… from its
card, and the changes since its release are listed and marked on its tab (D-H20).

**OU-01 Export.** *Export tables* (exists) lists the harness reports; for each, *one harness* or *all*; CSV, Excel (plugin) or
PDF. The cut list CSV is UTF-8, `;` separated, `.` decimals, one header row; its columns are the cut list's.

**OU-02 Overview page.** A page dcad draws by itself, like Contents and the Device list (F6, `SheetKind`, Canvas
`GeneratedPages`): cabinets and harnesses as boxes, joined by the inline and bulkhead connectors, glands and studs they meet
at, each with its tag. *A30 ⇄ W2 through X10; W2 ⇄ W3 through X20; W1, W2 on GP1.* `NEWOVERVIEW` adds it.

**OU-03 Release.** `RELEASE` (CR-48) gets a *Harnesses* list: the harnesses released with this revision
(`Revision.ReleasedHarnessIds`, exists) and, per harness, a fingerprint of its data (`Revision.HarnessFingerprints`, new) made
by IO `ProjectFingerprint.OfHarness`. A harness's revision is the newest row that released it (domain-model §3). A released
harness whose fingerprint differs now shows *changed since rev B* on its tab and in the status bar (HR-105). Releasing a
harness locks the numbers of every run that has a piece in it.

**OU-04 CLI.** `dcad-cli export tables --report cut-list --harness W3` (and every report above), with plugins as today.

## Data and commands

| Command | What | Change |
|---|---|---|
| `EXPORTTABLES <report>` (exists) | the harness reports added | MC-44 |
| `NEWOVERVIEW` | the overview page | MC-44, MC-51 |
| `RELEASE` (exists) | harness list and fingerprints | MC-13 |

## Tests

| Item | Given | When | Then |
|---|---|---|---|
| Cut list | W3 with 20 wires, one with an empty length in A30-W | export CSV | 20 rows, header, `;`, the empty one *measure on site* |
| Test table | 1023 from K3 in A30 through X10 and X20 to E1 | per-harness tables of A30-W, W2, W3; system table | A30-W ends at X10:IN.3; W2 runs X10:OUT.3 → X20:M.3; W3 starts at X20:F.3; the system row runs K3:87 → E1:1 through X10 and X20 |
| Spare wire | `DE1` on Y1.X1:12 | test table | expected *insulated* |
| OU-03 | W3 released in rev B | change a wire of W3 | *changed since rev B* on W3; W1 not flagged |
| OU-02 | A-01's harnesses | new overview page | boxes A30, W1, W2, W3 and their joins |

## Open questions

None.
