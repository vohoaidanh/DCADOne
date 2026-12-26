# Area: outputs

Layer 3 of the harness design ([README](../README.md)). Status: **approved at G3, 2026-12-25** (D-H78); changed 2026-12-26 (D-H91, D-H99, D-H100). Rows: Engine `Reports` (MC-44), rendered by the existing renderers (CSV, Excel plugin, PDF; D-102).

## Purpose

Every table and file the shop, purchasing and test need, for one harness or all; the overview of harnesses; release.

## Requirements met

HR-34, HR-101…HR-106, HR-109, HR-147, HR-181, HR-183, HR-186; HR-105 and HR-107 (release, changes since) are after v1 (D-H52).

## Reports

Each is a report id of `ReportBuilder.Build`, for one harness or the project, in the export's language (`ReportText`).

| Report (id) | One row per | Columns |
|---|---|---|
| Connector chart (`harness-chart`) | cavity of an end | end, cavity, pin, wire, colour, size, terminal, seal, far end, note |
| Cut list (`cut-list`) | wire (and cable) | harness, wire, colour, size, type, cut length (*measure on site* if empty), strip A / B, terminal A / B, seal A / B, marker, note (*twisted with 1024*) |
| Splice list (`splice-list`) | splice | harness, splice, sleeve, wires, distance from the nearest connector |
| Test table (`harness-test`) | pair of points to test in one harness | from (end:cavity), to, expected (*continuity* / *insulated*), wire(s); ends at inline connectors (D-H41) |
| System test table (`system-test`) | run | from, to across harnesses, the pieces and connectors passed |
| Cable list, core table, cable cut list (`cables`, `cable-cores`, `cable-cut`) | cable / core | CA-12 |
| Ends without a housing (`direct-terminals`) | terminal | device, pin, what it lands on, terminal, harness, wires; on a stud its place in the stack |
| Slot overview (`slots`) | slot | holder, slot, device, value, page, real pins (CB-10) |
| Harness BOM (`harness-bom`) | part | part, description, quantity or length (housings, terminals, seals, plugs, rings, push-ons, forks, ferrules, sleeves, components built in; wire metres per type / size / colour; cable metres; protection metres; clips, grommets, glands) |
| Wire markers, harness labels (`markers`, `harness-labels`) | wire end / harness | marker text (number, or number + harness, D-H41), both ends; harness tag, part number, revision |
| Harness wire table (`harness-wires`) | wire | RT-03 columns; the main table of a harness with no topology |

## Behaviour

*In the Harness Studio (S6, S7):* the overview (`studio-overview.js`) is the first row of the list of harnesses and prints on A3 (OU-02). Releasing
a harness was tried in S7 and is switched off until versions are designed (D-H52).

**OU-00 The prints of a harness** (D-H72, S20). One window: *Drawing*, *Cut list*, *Continuity*, *Markers*, *All harnesses*; *Print*
prints the page shown, *Print all* the harness, each page at its own paper size; *CSV* saves the table shown (of the drawing: its bill
of materials). Tables are on A4 with the project's title block and as many pages as they need.
*Cut list:* wires of one type, size and colour (one reel) under one heading with their number and metres, the longest first, a box to tick; both ends
with terminal, strip length and seal; what is not chosen says *to choose*, a length from the draft has `?`; a cable is one heading with
its cut length and its cores below. *Continuity:* one row per pair, the first point of a net against each other, across splices and
studs; then *no connection between two groups*. *Markers:* two for each wire, the number alone or with the harness, with where that
end and the other go; the cores of a cable take none. The wiring of a cabinet prints the same tables, its lengths *on site*.

*Bill of materials, wires* (D-H79): one row per type, size and colour with the number of wires and metres, the same groups as the cut list's
headings; no row that adds different wires up (the page shows the sum beside the group's name). A core of a cable is bought with its
cable: it is in no wire row.

**OU-05 The first papers** (HR-181). Before the prints window is there: the drawing prints from the project's pages (HD-06), the cut list and the bill of materials as pages of the same print and as CSV and Excel. A
length that is not known has `?`, a terminal not chosen *to choose*, and the drawing says NOT FOR PRODUCTION (HR-139).

**OU-06 One page *Tables*** (D-H100, HR-183). Every report of this list as a grid, for one harness or the machine: chosen at the top, filtered by column and chips as the tables of the Schematic, exported from there. A value that
is typed somewhere is typed here too, for many rows at once: size, colour, terminal, length of a harness with no drawing. A row picked is picked on the drawing and on the schematic. An add-on's report is in the
list by itself (`IReportContribution`, D-H98).

**OU-07 Columns are data** (D-H99, HR-186). Which columns a table has, their order, names, grouping and after how many rows it breaks is `tables/<id>.json` of a library; dcad's own are such files. *A shop wants
its article number first and no strip lengths: its own `cut-list.json`, no code.*

**OU-01 Export.** *Export tables* (exists) lists the harness reports; for each, *one harness* or *all*; CSV, Excel (plugin) or
PDF. The cut list CSV is UTF-8, `;` separated, `.` decimals, one header row; its columns are the cut list's.

**OU-02 Overview page.** A page dcad draws by itself, like Contents and the Device list (F6, `SheetKind`, Canvas
`GeneratedPages`), and a page of the Harness workspace: from the left each cabinet, what leaves it (wall connectors, glands), the
harness, its places with their parts, and behind an inline connector the next harness (D-H54). A part on two harnesses says so.
*A30 – X10 – W2 – Cabin: S2, S3 … X20 – W3 – Roof: E1, E2.* **Find** takes a part, a connector, a wire number, a harness or words
of a description: the way lights up, the wires are listed end to end with the cavity at each connector; from there *Open its
harness*, *Mark its wires*. `NEWOVERVIEW` adds the printed page.

**OU-03 Release - after v1 (D-H52), kept for then.** `RELEASE` (CR-48) gets a *Harnesses* list: the harnesses released with this revision
(`Revision.ReleasedHarnessIds`, exists) and, per harness, a fingerprint of its data (`Revision.HarnessFingerprints`, new) made
by IO `ProjectFingerprint.OfHarness`. A harness's revision is the newest row that released it (domain-model §3). A released
harness whose fingerprint differs now shows *changed since rev B* in the list of harnesses and in the status bar (HR-105). Releasing a
harness locks the numbers of every run that has a piece in it.

**OU-04 CLI.** `dcad-cli export tables --report cut-list --harness W3` (and every report above), with plugins as today.

## Data and commands

| Command | What | Change |
|---|---|---|
| `EXPORTTABLES <report>` (exists) | the harness reports added | MC-44 |
| `NEWOVERVIEW` | the overview page | MC-44, MC-51 |
| `RELEASE` (exists) | harness list and fingerprints, after v1 | MC-13 |

## Tests

| Item | Given | When | Then |
|---|---|---|---|
| Cut list | W3 with 20 wires, one with an empty length in A30-W | export CSV | 20 rows, header, `;`, the empty one *measure on site* |
| Harness BOM, wires | W2: 9 loose wires of 6 type / size / colour groups, 4 cores of cable W10 | build `harness-bom` | 6 wire rows whose metres add up to the 9 cut lengths, W10 once by its length; the cut list has the same 6 headings |
| Harness BOM | the frame harness of the reference machine | build `harness-bom` | 3 housings, 51 contacts, 26 one-way connectors, 7 rings of 1/4 inch; what is not chosen is counted *to choose* |
| OU-07 | `cut-list.json` with three columns | print, export | three columns in both |
| Test table | 1023 from K3 in A30 through X10 and X20 to E1 | per-harness tables of A30-W, W2, W3; system table | A30-W ends at X10:IN.3; W2 runs X10:OUT.3 → X20:M.3; W3 starts at X20:F.3; the system row runs K3:87 → E1:1 through X10 and X20 |
| Spare wire | `DE1` on Y1.X1:12 | test table | expected *insulated* |
| OU-03 (after v1) | W3 released in rev B | change a wire of W3 | *changed since rev B* on W3; W1 not flagged |
| OU-02 | the demo machine | find `E1` | way A30 › X10 › W2 › X20 › W3 › E1; wire 17 with X10 cavity 6, X20 cavity 1 |
| OU-02 | A-01's harnesses | new overview page | boxes A30, W1, W2, W3 and their joins |

## Open questions

None.
