# Harness - acceptance

The owner's acceptance scenarios of the harness ([README](README.md)), from the success criteria of
[vision-scope.md §5](1-overview/vision-scope.md). They are about the **whole**, run
in [H9b](steps/H9b.md); a single step is tried by the list on its own sheet. The agent runs each one through `WholeAppRun` (en, vi) before asking; the
owner runs them in the app. Status: **approved at G4, 2026-12-25** (D-H78).

A-11 ends milestone 1, A-01, A-02, A-05, A-08…A-10 milestone 2, the rest milestone 3 ([plan.md](plan.md)); each is run again in H9b.

The trial drawing `samples/machine-24v.dcad` has 23 devices, 46 wires, 9 locations and no harness yet. The scenarios
first give its devices locations and a cabinet: G1, S1, F1, F4, M1, G2 in `engine_bay`; A1, S2…S4, K1…K3, F2, F3, H1 in
`cabin`, the relays and fuses put in a new cabinet A30, with F2 and F3 plugged into slots 1 and 3 of a fuse box A20 (a
holder part with slots, MC-56) inside A30; E1…E3, Y1, Y2, B1 in `rear` and `roof`.

## Scenarios

| Id | Scenario | Steps (Given / When / Then) | Criterion |
|---|---|---|---|
| A-01 | The trial drawing up to the shop prints | **Given** `machine-24v` with locations and A30. **When** the engineer runs *Generate all* (A30-W and one harness beyond the wall of A30), cuts it into W1 *Engine bay*, W2 *Cabin* and W3 *Rear and roof* with inline connectors X20 (W2 ⇄ W3) and X21 (W1 ⇄ W2), chooses housings and terminals with *Auto-fill*, lays out W1…W3 and types their lengths. **Then** no wire is unassigned or without a path, the checks show no error, and each harness prints its drawing, charts and cut list | §5.1 |
| A-02 | Assignment and inline connectors | **Given** A-01 before X20. **When** *Insert inline connector* on the six wires W2 ⇄ W3. **Then** each wire is two pieces with one number (`W2-1023`, `W3-1023`), the halves of X20 are in W2 and W3, the schematic shows a small mark where each wire is split; *Remove inline connector* asks only for values that differ and joins them back; undo restores everything | D-H09, HADR-0001 |
| A-03 | (taken out by D-H70: a harness made directly) | - | - |
| A-04 | The shop builds from the prints | **Given** W3 of A-01. **When** its drawing (on the paper chosen, with the title block of the schematic), cut list (and its CSV), continuity test and markers are printed with *Print all*. **Then** a person who did not draw it can build and test W3 from them alone (the owner judges) | §5.4 |
| A-05 | A change shows everywhere at once | **Given** A-01. **When** wire 1023's colour changes on the schematic, then F3 moves from slot 3 to slot 5 of its box, then segment 4 of W3 changes from 800 to 950 mm. **Then** with no other step the charts, cut list, drawing dimensions and test tables show the new values; nothing asks to synchronise | §5.3 |
| A-06 | A vehicle-sized project | **Given** the generated project of `VehicleSizedProjectTests` with 3 000 wires in 10 harnesses. **When** a wire is edited, a harness topology is opened, a harness drawing is made. **Then** the budgets of architecture §6 hold (measured alone) | §5.5 |
| A-07 | An add-on reads a harness | **Given** the test add-on. **When** it asks for W3's `HarnessView`. **Then** it gets every node with its position, segment with length, end with housing and cavities, wire with path and length, protection | §5.6 |
| A-08 | Cabinet, bulkhead, cables | **Given** A-01. **When** bulkhead X10 is added to A30 (inside half in A30-W, outside half in W3), 7-core cable W10 runs from XT2 in A30 to Y1/Y2 through a PG16 gland, and a CAN cable passes X20 with its shield going through cavity 12. **Then** wires inside A30 go to A30-W by themselves; W10's gland size is proposed from its diameter; the CAN cable is two cable pieces `W11.1` / `W11.2`; A30-W prints its wire table and cut list with some lengths empty | D-H19, D-H33…D-H35 |
| A-09 | Studs, rings, spare wires | **Given** A-01. **When** four wires of W1 and two of W2 end on GP1, two of W1 share a ring, and a spare wire is added to Y1's connector. **Then** GP1's table shows four rings in stacking order with their harnesses; a fifth ring over GP1's limit is an error; the spare wire has a wire end `DE1`, a path, a cut length, and *insulated* in the test table | D-H16, D-H30, D-H38 |
| A-10 | The Studio by hand | **Given** the demo machine with no harness. **When** the engineer runs *Generate all*, puts a gland in the wall of A30 for W1, conduit on all of W2 and takes it off again, cuts W2 at 320 mm, puts the wire list on W2's sheet, chooses A2 and AWG, and presses *Print all*. **Then** each is one step and one undo, no wire leaves its harness, and the PDF has every page at its own size with the project's title block | D-H64, D-H69, D-H71…D-H76 |
| A-11 | **The first harness on paper** (milestone 1) | **Given** the schematic of the reference machine ([reference-machine.md](reference-machine.md)). **When** the engineer runs *Generate all*, fills in the parts of W1, says what the studs of K, W and Y are, types its lengths, and prints it. **Then** there are three harnesses, no wire left over; W1 has the maker's 77 wires; its bill of materials has 3 multi-way connectors, 26 one-way connectors and 7 rings of 1/4 inch, as the maker's; every one of the 35 wires the manual gives a length for can be given that cut length within 5 mm; the letters are 1.8 mm or more on A1, or on four sheets of A3; the owner can follow each wire on paper from end to end | §5.2, D-H87 |

## Gates

The design. The steps are accepted on their sheets and gathered in [STATUS.md](STATUS.md).

| Gate | Date | The agent's run | The owner's words |
|---|---|---|---|
| G1 (layer 1) | 2026-12-25 | mockup S1…S16 | "Ok, duyệt G1" (D-H63) |
| G2 (layer 2) | 2026-12-25 | cross-checks of the documents | approved with D-H64…D-H67 (D-H68) |
| G3 (areas) | 2026-12-25 | mockup S1…S20, ids and links cross-checked | "Theo ý bạn" (D-H78) |
| G4 (plan, acceptance) | 2026-12-25 | - | "Theo ý bạn" (D-H78) |
| Documents cut for the work (D-H86) | | `check-docs.mjs` clean 2026-12-26 | |
| G5: the design after the review and the real machine (D-H87…D-H101) | | both machines in the mockup, both checks clean 2026-12-26 | |
