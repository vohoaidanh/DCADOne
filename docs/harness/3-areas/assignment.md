# Area: assignment

Layer 3 of the harness design ([README](../README.md)). Status: **draft 2026-12-23 written ahead of G2 at the owner's
request; waits for G3.** Model: [domain-model.md](../2-design/domain-model.md) §3, §5; rules: [derived-data.md](../2-design/derived-data.md) §2…§5.

## Purpose

Make harnesses and say what belongs to each: harness-side housings by hand or by proposal, wires and cables by their ends,
wires between two harnesses fixed with inline connectors, harnesses split and merged.

## Requirements met

HR-01…HR-05, HR-10…HR-15, HR-20…HR-22, HR-26 (cables through connectors: [cables.md](cables.md); the schematic's part:
[schematic-side.md](schematic-side.md)).

## How EPLAN and Capital do it, and what dcad chooses

| | Capital | EPLAN | dcad |
|---|---|---|---|
| What is assigned | Logic objects get a harness; each harness is transferred to a harness design of its own | Connections and devices carry a harness / structure identifier | The harness-side **housing** (D-H29); wires and cables follow their ends |
| Wire between harnesses | Must pass an inline connector before transfer | Handled per connection | Listed with its fix; *Insert inline connector* splits it (HADR-0001) |
| Proposals | Rules by location | Structure identifiers | Only from what the engineer set: a cabinet's harness, a location's default (D-H26) |
| Keeping in step | Synchronise logic ⇄ harness | One project | Nothing to synchronise: one model (D-H04) |

## Behaviour

*In the Harness Studio (D-H47…D-H50, ui/studio-proposal.md):* a harness is built on its drawing - Quick start proposes
whole harnesses cut at cabinet walls, glands and inline connectors (*Generate*, *Generate all*: one step), or parts are dropped
one by one and placing is assigning; parts wired to the harness are offered first, *Add all*; a wire between harnesses is fixed
from the checklist (*Put … in …*, *Inline connector between them*); an inline connector dropped on a bundle splits the harness
there or makes a service break (S3); parts are picked on the schematic over the page and added in one step (S8). AS-01's dialog
and the Assignment table stay as the second way and a view to check.

**AS-00 The list of harnesses** (D-H56). The left panel has three lists. *Harnesses*: the overview first, then a row per harness -
colour, tag, name, parts, wires, what is left to do or *ready*, the badge of changes - opened to its connectors, studs and ground
points, splices, glands and cables. A click opens it, a double click or F2 renames it in place (tag and name), its menu (or a right
click) has *Rename*, colour, *Mark all its wires*, *Show on the schematic*, *Harness sheet*, *Merge into ▸*, *Delete*; PgUp / PgDn
go to the next one. A part's menu has *Show on the drawing*, *Mark its wires*, *Show on the schematic*, *Move to ▸*, *Take off*. A
part dragged onto another harness goes there; a harness dragged onto another is merged into it (AS-11). Below: what the schematic
proposes, and *In no harness* with its parts and wires. *Parts*: what can be put on the open harness (wired to it first, then
protections, fixings, inline connector, other parts). *Wires*: its wires with ends, colour, size and the marks (HD-07). Typing in
the find box narrows the list shown. *E1 is on the wrong harness: drag it from W3 to W2, one step.*

**AS-01 New harness.** *New harness* asks tag (next free `W`), name, part number, *with topology* (on by default) and,
optionally, the cabinet it belongs to. *W2 "Cabin harness", PN M24-W2, topology on.* One step; the harness's colour is the
next of the palette.

**AS-02 Edit and delete.** Tag, name, part number, cabinet, colour are edited in Properties. *Delete harness* says how many
ends, wires and harness drawing pages it holds, then deletes the harness and its topology, and its drawing pages if the
engineer agrees (else they stay with no harness and say so); its ends lose their harness put by hand; its wires show as
unassigned or take the next proposal; revision rows that released it stay as history. Nothing else is deleted (workflow §13).

**AS-03 Default harness of a location.** The Locations dialog (CR-23) gets a *Default harness* column. *`cabin → W2`.* An end
whose device is in `cabin` and has no harness by hand shows *W2 (from location cabin)*.

**AS-04 The Assignment table.** One row per `Connector` end of the project (a device connector, each half of an inline or
bulkhead connector): End (`A1.X1`), Device, Description, Location, Cabinet, **Harness**, Source (*by hand*, *from cabinet
A30*, *from location cabin*, *unassigned*), Wires, Placed (its node, if any). Choosing a harness in a cell, or for many
selected rows at once (*Set harness ▸ W2*), sets it by hand; *Use proposal* clears it. Filter chips: *Unassigned*, *By
hand*, per harness; group by harness. Source may also be *from its wires* (D-H43). Splices, wire ends and flying-lead ends are listed below, read-only, with their computed
harness. *Select the 9 rows of `cabin`, Set harness ▸ W2: one step, 9 ends by hand.*

**AS-05 A wire's or cable's harness by hand.** Properties of a wire or cable has *Harness*: the computed one in grey with
its reason (*W2, from A1.X2*), or the one put by hand; *(computed)* clears it. A core shows its cable's and cannot be set
(D-H32).

**AS-06 Issues and their fixes.** The Assignment document has an issues pane: *Unassigned* (wires, ends), *Between
harnesses* (wires and cables, grouped by the pair of harnesses), *Through the wall of A30* (wall wires grouped by cabinet
and outside harness, D-H46, with *Through a bulkhead…* and *Through a gland*), *Splice across harnesses*. Each row offers its fixes:
*Insert inline connector…*, *Put in W2*, *Put in W3*, *Assign end…*. The same issues come from the checks (HARN001…003).

**AS-07 Insert inline connector.** From a row, the issues pane, or the schematic (selected wires ▸ *Insert inline
connector*). The dialog:
1. wires: all wires between the same two harnesses, checked; others can be added;
2. connector: *New* (tag next free `X` from 20, a housing pair from the library - the smallest that holds the wires is
   proposed, its cavity count is the housing's, *n used · m spare* shown) or *Existing* (its free cavities listed). When one
   of the two harnesses belongs to a cabinet that has a bulkhead connector with room, *Existing* and that bulkhead are
   proposed;
3. cavities: in the order of the wire numbers, editable, each row with its signal name; which half (`M`) faces which
   harness;
4. cables among them: split, with the shield *through cavity n* or *ended* on each side (D-H35);
5. preview: wire → cavity, the pieces `W2-1023` / `W3-1023`.

*Six wires between W2 and W3, new X20 (8 cavities: 6 + 2 spare) → 12 pieces, X20.M in W2, X20.F in W3, one step.*

**AS-08 Remove inline connector.** On the connector (*Remove inline connector*, or *Delete*, HADR-0001 §8): if the two
pieces of any wire differ (colour, size, type, marker, route, length), a table lists each value side by side with a choice
per row, the piece at end A chosen by default (D-H39); otherwise it joins at once. *1023 is 2.5 mm² RD in W2 and 1.5 mm² RD/WH
in W3: the table asks for size and colour.*

**AS-09 Numbers of a run.** Typing a number on a piece renumbers the run; the Wires table has a *Harness* column and *Group by
run*; search finds every piece (HADR-0002).

**AS-10 Split harness.** Select ends (rows, or a region of the topology) ▸ *Split harness*: a new harness (tag, name) takes
them by hand; the wires now between the two harnesses are listed with *Insert inline connector* proposed, and their segments
move to the new harness's topology if they serve only its ends. One step.

**AS-11 Merge harnesses.** *Merge W3 into W2*: W3's ends and hand assignments go to W2; inline connectors that only joined W2
and W3 are proposed for removal (each with AS-08's question); W3's topology is copied into W2's (unconnected until joined) or
dropped, as asked. One step.

## Screens

Assignment document (`harness.assignment`): table + issues pane, the table look of CR-31 (`tableBar`, chips). Dialogs: New
harness, Insert inline connector (five sections above), Join pieces, Split harness, Merge harnesses. Properties sections:
harness, harness end, wire's *Harness* field.

## Data and commands

| Command (typed, alias) | Core command | Model change |
|---|---|---|
| `NEWHARNESS` (HN) | `AddHarness` (+ `AddTopology`) | MC-20 |
| `ASSIGNHARNESS <harness>` | `AssignEnds` | MC-22 |
| `WIREHARNESS <harness>` | `SetWireHarness`, `SetCableHarness` | MC-22 |
| `INLINE` | `InsertInlineConnector` | MC-21 |
| `REMOVEINLINE` | `RemoveInlineConnector` | MC-21 |
| `SPLITHARNESS`, `MERGEHARNESS` | `SplitHarness`, `MergeHarnesses` | MC-23 |
| (number edit) | `SetRunNumber` | MC-24 |

Every command offers its values (CR-30: the harnesses of the project) and has a help text (CR-29).

## Tests

| Item | Given | When | Then |
|---|---|---|---|
| AS-02 | W2 with 9 ends by hand and a topology | delete W2 | the 9 ends have no harness, their wires are unassigned or proposed, W2's topology is gone; undo restores all |
| AS-03 | A1 in `cabin`, no harness by hand | set `cabin → W2` | A1.X1 and A1.X2 show W2 *from location* |
| AS-04 | 9 rows selected | *Set harness ▸ W2* | one undo step; Source *by hand* on all 9 |
| AS-07 | 6 wires W2 ⇄ W3 | insert new X20 with 2 spares | 12 pieces, numbers kept, halves in W2 / W3, no wire *between harnesses* left |
| AS-08 | pieces differing in size | remove X20, keep end A | one wire 2.5 mm², number kept, X20 gone |
| AS-08 | pieces identical | remove X20 | no question |
| AS-10 | W3 with 12 ends | split off 4 ends as W4 | 4 ends in W4 by hand; wires between W3 and W4 listed with the fix |

## Open questions

None. (Whether *Assign to harness* on a device with two connectors assigns both: yes, both; the table is for one connector.)
