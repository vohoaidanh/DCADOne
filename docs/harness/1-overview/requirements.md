# Harness - requirements

Layer 1 of the harness design ([README](../README.md)). What the harness part of dcad must let its users do, from
[vision-scope.md](vision-scope.md) and [workflow.md](workflow.md) and the decisions D-H04...D-H41; words as in the
[glossary](../2-design/glossary.md). Status: **approved at G1, 2026-12-25** (D-H51; with D-H52…D-H62: D-H63); draft 2026-12-23, rows HR-129…HR-141 added at G1 for the Harness Studio, HR-142…HR-161 by D-H52…D-H62.

Each requirement says what a user can do or what must hold, not how. **Priority**: **v1** = in version 1; **later** = after
v1, by decision; **add-on** = done by an add-on, the core only makes it possible. **Check**: how it is shown to hold - a
test (T), the owner's acceptance run (A), a measurement (M). **Area**: the layer-3 file that details it (D-H28).

## A. Harnesses

| Id | Requirement | Priority | Check | Area |
|---|---|---|---|---|
| HR-01 | Make, rename, delete a harness: tag, name, part number (its revision: HR-105, later); deleting one leaves its wires unassigned (D-H25) | v1 | T | assignment |
| HR-02 | A harness may have a topology or not, and gain or lose one later (D-H25) | v1 | T | assignment, topology |
| HR-03 | A harness may belong to a cabinet; the wires lying wholly in that cabinet go to it (D-H26, step 3b of D-H34) | v1 | T | assignment, cabinets |
| HR-04 | A location may be given a default harness, used only to propose (D-H08, D-H26) | v1 | T | assignment |
| HR-05 | Split a harness into two, and merge two into one, in one step, with the inline connectors this needs proposed | v1 | T | assignment |

## B. Assignment

| Id | Requirement | Priority | Check | Area |
|---|---|---|---|---|
| HR-10 | A table of every connector that takes a harness-side housing (device connectors, each side of inline and bulkhead connectors), with device, location, cabinet and harness; one cell or many rows assigned at once (D-H29) | v1 | T | assignment |
| HR-11 | Assign from the schematic: selected devices or connectors ▸ *Assign to harness* | v1 | T | assignment, schematic-side |
| HR-12 | A wire's harness follows D-H29 / D-H34: by hand; else its housings; housings of two harnesses = a wire between harnesses; both ends in one cabinet with a harness = that harness; no housing = the location's default, else unassigned | v1 | T | assignment |
| HR-13 | Put a wire or a cable in a harness by hand; that always wins | v1 | T | assignment |
| HR-14 | A cable is assigned as a whole; its cores follow; its ends in two harnesses with no connector between are an error whose fix inserts one (D-H32, D-H35) | v1 | T | cables |
| HR-15 | Unassigned wires and wires between harnesses are listed, each with its fix | v1 | T | assignment |
| HR-16 | *Colour by harness* on the schematic; unassigned wires in the warning colour | v1 | T | schematic-side |

## C. Inline and bulkhead connectors

| Id | Requirement | Priority | Check | Area |
|---|---|---|---|---|
| HR-20 | For a wire between two harnesses, insert an inline connector (an existing one or a new one, free pins proposed); several wires into one connector at once | v1 | T | assignment |
| HR-21 | Inserting splits the wire into two wires, one per harness, also when the connector is not drawn; removing joins them again (D-H27) | v1 | T | assignment |
| HR-22 | The pieces joined through inline or bulkhead connectors are one run with one number, unique among runs; a piece is shown as harness + number (`W1-1023`); renumbering, locking and search act on the run (D-H09, D-H37) | v1 | T | assignment |
| HR-25 | An inline or bulkhead connector splits a cable into a piece per harness; the shield goes through a cavity or ends on each side (D-H35) | v1 | T | cables |
| HR-26 | Removing an inline connector asks, for each value the two pieces differ in, which side to keep; nothing is lost silently (D-H39) | v1 | T | assignment |
| HR-23 | A bulkhead connector has a housing on each side, each with its own harness and chart (D-H19) | v1 | T | cabinets, connectors |
| HR-24 | An inline connector not drawn on the schematic is shown small or hidden there; it can be drawn later | v1 | T | schematic-side |

## D. Cabinets, boxes, slots

| Id | Requirement | Priority | Check | Area |
|---|---|---|---|---|
| HR-30 | Put devices in a cabinet (menu, or drag in the Devices navigator); they take its location; the navigator shows cabinet ▸ devices | v1 | T | cabinets |
| HR-31 | A holder has slots; a device is plugged into a slot - one at a time, a run at once, or asked when placed (D-H23) | v1 | T | cabinets |
| HR-32 | A plugged device's symbol shows its slot and the real pin; its wires end, on the harness, where the slot really is (a terminal of the slot, or a pin of the box's connector) | v1 | T | cabinets |
| HR-33 | Moving a device to another slot changes its wires' ends on the harness, not the schematic | v1 | T | cabinets |
| HR-34 | A holder has an overview of its slots: device, value, page, free | v1 | T | cabinets, outputs |
| HR-35 | A relay and its own socket are one device with two parts (D-H14) | v1 | T | cabinets, library |
| HR-36 | Where wires enter a cabinet: any number of entry nodes (glands, grommets) put on the harness, each with the wires and cables that go through it (D-H64), with a length inside the cabinet per wire or cable, which may be empty (D-H33) | v1 | T | cabinets, topology |

## E. Cables

| Id | Requirement | Priority | Check | Area |
|---|---|---|---|---|
| HR-40 | Make a cable from a cable part (cores with colours or numbers, outer diameter, shield); its cores are wires of the project (D-H24) | v1 | T | cables |
| HR-41 | Make wires cores of a cable: a cable mark across them on the schematic, or *Put in cable*; cores proposed by colour or number | v1 | T | cables, schematic-side |
| HR-42 | A shield is the cable's `SH` core: grounded at one end, at both, or free (a wire end); it has its terminal and length (D-H44); a bought twisted pair (shielded or not) is a cable of two cores | v1 | T | cables |
| HR-45 | A pair the shop twists is a twist group of ordinary wires, shown as a note in the tables; it passes inline connectors like any wires (D-H36) | v1 | T | cables, outputs |
| HR-43 | A cable runs alone (one length, a strip length at each end) or along a topology, counted in a bundle by its outer diameter | v1 | T | cables, routing |
| HR-44 | A cable gland's size is proposed from the cable's outer diameter | v1 | T | cables |

## F. Ends: connectors, studs, splices

| Id | Requirement | Priority | Check | Area |
|---|---|---|---|---|
| HR-50 | A chart per harness-side housing: one row per cavity - cavity, wire, colour, size, terminal, seal, far end; its view side printed (D-H19) | v1 | T | connectors |
| HR-51 | The housing is proposed from the device connector's mating parts; a choice is offered again for the next device of the same part | v1 | T | connectors |
| HR-52 | Cavities are numbered like the pins by default and can be renumbered (D-H15) | v1 | T | connectors |
| HR-53 | Terminals and seals are proposed from the housing and the wire size; *Auto-fill* sets every cavity with one valid choice; the rest is marked | v1 | T | connectors |
| HR-54 | Cavity plugs for the empty cavities of a sealed housing; spare cavities; a spare wire ends on a wire end (dead end) tagged by dcad and placed on the topology; nets, checks and tests treat it as insulated (D-H17, D-H38) | v1 | T | connectors |
| HR-55 | Two wires in one cavity, with a terminal that takes both; *Bridge* on chosen cavities makes the jumper wires (D-H13, D-H22) | v1 | T | connectors |
| HR-56 | A stud or ground point lists its ring terminals in stacking order with harness and wires; wires of one harness share a ring terminal or not, per stud; a limit per stud (D-H16, D-H30) | v1 | T | connectors |
| HR-57 | Ferrules on terminal blocks, shared by harnesses like studs | v1 | T | connectors |
| HR-58 | A splice belongs to the harness of its wires; wires of two harnesses in one splice are an error (D-H31) | v1 | T | connectors |
| HR-59 | A device connector at the end of its flying leads is a device connector; bare flying leads are joined by a splice (D-H29) | v1 | T | connectors, library |

## G. Topology, paths, lengths

| Id | Requirement | Priority | Check | Area |
|---|---|---|---|---|
| HR-60 | Draw a topology: segments, breakouts by splitting a segment, connector ends dragged from a *Not placed* list onto node ends; splices and glands on nodes; clips, grommets and labels on a bundle at so many mm, not cutting it (D-H65) | v1 | T, A | topology |
| HR-61 | A draft topology made by dcad: a trunk with one branch per connector of the harness | v1 | T | topology |
| HR-62 | A segment's length is a number; the drawing is not to scale (D-H05) | v1 | T | topology |
| HR-63 | Every wire gets a path: shortest by length, or forced through chosen segments; a wire with no path is listed | v1 | T | routing |
| HR-64 | Cut length = path + length inside a cabinet + end allowances (+ service loop), rounded up to the project's step | v1 | T | routing |
| HR-65 | In a harness with no topology each wire and cable has its own length, which may be empty ("measured on site", D-H11) | v1 | T | routing |
| HR-66 | Wire count and bundle diameter per segment, shown on it | v1 | T | routing |
| HR-67 | Production data of a wire: type, colour, size, strip length, end allowance, service loop (D-H10) | v1 | T | routing, connectors |

## H. Protection and fixing

| Id | Requirement | Priority | Check | Area |
|---|---|---|---|---|
| HR-70 | Protections on segments: tape, conduit, braided sleeve, heat-shrink; size proposed from the bundle; start and end offsets | v1 | T | protection |
| HR-71 | Clips, cable ties, grommets as parts on nodes | v1 | T | protection |

## I. Direct entry and the schematic side

| Id | Requirement | Priority | Check | Area |
|---|---|---|---|---|
| HR-80 | Add connectors and wires in the harness view, with no schematic page; they are devices and wires of the project (D-H04) | after v1 (D-H70) | T, A | direct-entry |
| HR-81 | Rows pasted into a harness's wire table become wires | after v1 (D-H70) | T | direct-entry |
| HR-82 | "Drawn on no page" is a notice the project can turn off, never an error (an inline connector or a splice made on the harness) | v1 | T | checks |
| HR-83 | A second wire to a pin asks *Splice / Two wires in this cavity / Cancel*; the answer can be the default (D-H21) | v1 | T | schematic-side |
| HR-84 | Pins of one connector drawn alone or in groups on any page, with cross-references to the others (D-H12) | v1 | T | schematic-side |
| HR-85 | A selection shows on the schematic and on the harness, both ways; schematic and harness can be open side by side | v1 | T | schematic-side |
| HR-86 | A wire's colour, size and type are one value, edited from either side (D-H18) | v1 | T | schematic-side |

## J. Checks

| Id | Requirement | Priority | Check | Area |
|---|---|---|---|---|
| HR-90 | *Add-on after v1 (D-H66).* Harness checks run with the project's DRC; a click on an issue shows it on the schematic or the topology | later | - | checks |
| HR-91 | Shown while working, with the way out beside it, never as a list of warnings (D-H66): parts wired and not placed, lengths to type, wires with no path, wires between harnesses or in none, housings / terminals / seals / rings to choose, a part that does not fit its wire or its cavity, two wires in a sealed cavity | v1 | T | checks |
| HR-92 | *Add-on after v1 (D-H66).* Design rules and the shop's weekly mistakes: too many rings on a stud, protection or gland too small, ring terminal hole not matching the stud; splice over its total cross-section or wire count; cut length shorter than strip lengths + allowances; housing not mating with the device's connector; terminal not fitting the cavity; one cavity used twice (a fuse rating above what its wire carries is ELEC005, which exists) | later | - | checks |

## K. Documents and outputs

| Id | Requirement | Priority | Check | Area |
|---|---|---|---|---|
| HR-100 | A harness drawing on the project's plot frame: topology with lengths as dimensions, connector callouts, protections, splices, BOM, notes, title block; tables follow the data | v1 | T, A | harness-drawing |
| HR-101 | Connector charts, cut list (with a CSV for cutting machines), splice list, continuity test table, cable and core tables, stud tables, bill of materials | v1 | T | outputs |
| HR-102 | Wire markers and harness labels; a marker prints the number, or number + harness if the project says so (D-H41) | v1 | T | outputs |
| HR-109 | A continuity test table per harness, ending at its inline connectors; a system test table following each run across harnesses (D-H41) | v1 | T | outputs |
| HR-128 | Every shop table row shows its option expression; outputs can be made for one configuration (D-H67: not a concern of v1) | later | - | outputs |
| HR-103 | An overview from the cabinets outwards: what leaves each cabinet (wall connectors, glands), the harness behind it, the places and parts it goes to, the next harness behind an inline connector; drawn from the data, printed on A3 (D-H54) | v1 | T, A | outputs |
| HR-104 | A harness with no topology prints its wire table and cut list | v1 | T | outputs |
| HR-105 | Release a harness with the project's revision mechanism: its revision on its drawing and labels; a released harness that changes is flagged (D-H52) | later | - | outputs |
| HR-106 | Printed and exported with the project's outputs (PDF, CSV, Excel) and `dcad-cli` | v1 | T | outputs |
| HR-107 | What changed in one harness since its release, listed and marked on the harness; wires taken out shown as *pulled out* or *cut and left* (D-H52) | later | - | outputs |
| HR-108 | Tiled printing of a full-size board on A3 sheets | later | - | harness-drawing |

## N. The Harness Studio (added at G1, D-H47…D-H51)

| Id | Requirement | Priority | Check | Area |
|---|---|---|---|---|
| HR-129 | One page builds a harness while it is seen: harnesses, parts and wires on the left (HR-148), the drawing, the selection with a schematic preview and the harness's checklist on the right (D-H48) | v1 | A | assignment, topology |
| HR-130 | Quick start proposes whole harnesses from the schematic, one per connected part beyond a cabinet's wall, cut at inline connectors (D-H64), ground points shared; *Generate* one or all in one step (D-H49) | v1 | T | assignment |
| HR-131 | Placing a part on a harness's drawing puts it in that harness; a wire with no housing goes to the harness whose drawing holds both its ends; a gland placed decides a wall wire (D-H47) | v1 | T | assignment |
| HR-132 | Parts wired to the harness are offered first, one by one or *Add all*; a part with no wire to it may be added with a warning (D-H50) | v1 | T | assignment |
| HR-133 | Open choices of the same kind (same parts fit, same wire size) are answered once for all of them (CN-04a) | v1 | T | connectors |
| HR-134 | *Protect all*: the project's default protection on every bundle that has none, sized from each bundle (PR-01a) | v1 | T | protection |
| HR-135 | The length table: every bundle in order, a pasted column fills it in one step | v1 | T | topology |
| HR-136 | Distances measured on the machine between two parts are kept and solved together; the bundles they fix are set, the rest estimated and marked | v1 | T | topology |
| HR-137 | An inline connector dropped on a bundle splits the harness there or makes a service break, the wires cut into runs, one step | v1 | T | assignment |
| HR-138 | Changes made on the schematic since the engineer looked are listed with their effect per harness and marked on the list of harnesses | v1 | T | schematic-side |
| HR-139 | A harness sheet that is not ready (lengths not typed, parts not chosen, errors) carries NOT FOR PRODUCTION and why | v1 | T | harness-drawing |
| HR-140 | *Tidy*: a straight trunk and branches at right angles, the topology and lengths unchanged, one step (D-H51) | v1 | T | topology |
| HR-141 | Operations, page switches and time to a finished harness are measured on the demo machine and do not exceed the mockup's (vision-scope §5.7) | v1 | M | all |
| HR-142 | Mark any wires (from the wire list, the Properties of a part, the schematic): each is a thin line, green or a chosen colour, from its row in the table at one end to its row at the other, with its number; a part with no connector table shows a small one for its marked wires. No line runs through a table; the rest of the drawing does not change. Marks are not stored (D-H52, D-H55) | v1 | T, A | harness-drawing |
| HR-143 | Print the marked wires of a harness: the drawing and a table with from, to, colour, size, cut length and the other harnesses the wire runs through; readable in black and white (D-H52) | v1 | T, A | harness-drawing |
| HR-144 | Choose where a shared signal branches: at a pin, a stud, a splice, or a new splice before a pin, in one step; the net does not change and the schematic follows (D-H53) | v1 | T | connectors, schematic-side |
| HR-145 | Before choosing a branch point, each choice says what it does: wire more or less, cavities freed or taken, wires that carry more, a cabinet wall passed, a wire left between harnesses or in none (D-H53) | v1 | T | connectors |
| HR-146 | Two wires in a sealed cavity is an error; its fix puts a splice before the cavity (D-H53) | v1 | T | connectors, checks |
| HR-147 | Find a part, a connector or a wire on the overview: its way from the cabinet lights up and its wires are listed end to end with the cavity at each connector (D-H54) | v1 | T | outputs |
| HR-148 | The harnesses are managed in one list: what each still needs, its connectors, rings, splices, glands and cables; make, rename, colour, merge, delete in one step each; a part dragged onto another harness goes there; what is in no harness is shown (D-H56) | v1 | T, A | assignment |
| HR-149 | The wires of the open harness in one list: ends, colour, size, found by typing; a click shows the way along the bundles (D-H56) | v1 | T | harness-drawing |
| HR-150 | Dragging a part, a breakout or a bundle makes its branch longer or shorter in any direction, what hangs beyond keeps its shape, typed lengths and cut lengths do not change; one undo step (D-H57) | v1 | T | topology |
| HR-151 | A terminal, a seal, a ring, a protection, a connector or a bundle opens by a double click on it, or *Properties*, in a window that draws it and holds all its settings; parts that do not fit are shown with why; a choice is made for one or for all like it (D-H58) | v1 | T, A | connectors, protection |
| HR-152 | Tools (cut, inline connector, protections, clip, grommet, bend, measure) are dragged onto the harness or picked and clicked; the drawing shows what will happen before it does (D-H58) | v1 | A | assignment, protection, topology |
| HR-153 | A cut is placed to the mm, says which parts stay and which leave, and lets the engineer swap the sides; the side at the cabinet keeps the harness's tag by default (D-H58) | v1 | T | assignment |
| HR-154 | A wire's size and colour are changed at its end on the harness; the schematic and every harness of the run follow, parts that no longer fit are said (D-H58) | v1 | T | connectors, schematic-side |
| HR-155 | Nothing of the page prints: no boxes, buttons, hints or dots in a table or on the drawing; the lines of marked wires only on their own sheet (D-H60) | v1 | T | harness-drawing |
| HR-156 | The datum of lengths is one rule printed on every harness sheet (D-H61) | v1 | T | harness-drawing |
| HR-157 | A splice is placed in the bundle by itself, off breakouts and other splices, and slid along the harness by a drag; the total length does not change (D-H61) | v1 | T | topology, connectors |
| HR-158 | A protection stops short of connectors and rings by itself; its ends are dragged; the bill of materials counts what is covered (D-H61, PR-02) | v1 | T | protection |
| HR-159 | Labels on bundles: dropped with a tool, words from the place unless typed, slid by a drag, counted in the bill of materials (D-H61) | v1 | T | protection, outputs |
| HR-160 | The page names the one next step of a harness with the button that does it (D-H61) | v1 | A | assignment |

## L. Library

| Id | Requirement | Priority | Check | Area |
|---|---|---|---|---|
| HR-110 | Parts for harnesses: housings (cavities, compatible terminals and seals, plug for empty cavities), terminals (sizes they take, kind: cavity, ring, ferrule), seals, cavity plugs, cables, protections, clips, glands, grommets, splices | v1 | T | library |
| HR-111 | A device part's connectors name their mating parts; a holder part names its slots and their pins | v1 | T | library |
| HR-113 | Accessories of a housing (secondary lock / TPA, cover, back shell) in the BOM (D-H45) | later | - | library, outputs |
| HR-112 | Company part codes: one internal code for several interchangeable maker parts (Q-H03) | later | - | library |
| HR-161 | Housings (cavities, their places, the outline), terminals and seals made and edited in the Library with their picture (D-H62; the room for it: LB-07) | later | - | library |
| HR-162 | What is put on the bundles - each kind of protection, clips, grommets, labels - is selected, changed and taken off one by one, several together or all of a kind, in one undo step; taking a protection off never takes the bundle (D-H69) | v1 | T | protection |
| HR-163 | Everything the drawing can show or hide is in one *Show* list, with an eye beside each kind in the harness list; hiding is the page's own, not a change of the project, and the harness sheet prints everything but tables hidden or marks switched off (D-H69) | v1 | T | harness-drawing |
| HR-164 | Several bundles are selected with Shift + click, a window or all at once, and take one protection together (D-H69) | v1 | T | protection |
| HR-165 | The size of the sheet of a harness is chosen (A4 to A0); the sheet with the project's plot frame and title block stands on the page while the harness is built, and prints as it stands; the title block is the schematic's, its fields are filled once for the project (D-H71) | v1 | T, A | harness-drawing |
| HR-166 | Cut list, continuity test and wire markers of a harness, a cabinet's wiring included, print on the project's title block and go to CSV; nothing is typed for them (D-H72) | v1 | T, A | outputs |
| HR-167 | Everything the shop needs of one harness prints in one go, each page at its own paper size (D-H72) | v1 | T | outputs |
| HR-168 | Which tables stand on a harness's sheet is chosen table by table (bill of materials, wire list, continuity test, notes, connector tables); they are inserted, moved and set in columns by hand, or dcad places them; one that is off or finds no room prints on its own page (D-H73) | v1 | T, A | harness-drawing |
| HR-169 | Wire sizes show in mm² or AWG by the project's setting, everywhere on the harness as on the schematic; where two sizes share a gauge and a mistake would cost a wire, both are shown (D-H76) | v1 | T | outputs, connectors |

## M. Whole product

| Id | Requirement | Priority | Check | Area |
|---|---|---|---|---|
| HR-120 | Every change is one undo step, from the schematic or the harness | v1 | T | all |
| HR-121 | Nothing is synchronised: every table and drawing follows a change at once (D-H04) | v1 | T | all |
| HR-122 | English and Vietnamese, as the rest of dcad | v1 | T | all |
| HR-123 | A vehicle-sized project (about 3 000 wires, 10 harnesses) stays smooth: a change shows in under 100 ms, a whole harness drawing in under 1 s | v1 | M | architecture |
| HR-124 | An add-on reads the whole harness through the Sdk - harnesses, topology with drawn positions, housings and cavities, paths, protections - proved by a test add-on (D-H06) | v1 | T | architecture |
| HR-125 | The full-size formboard | add-on | - | - |
| HR-126 | Data of an add-on that is not installed is kept (project rule, ADR 0013) | v1 | T | architecture |
| HR-127 | Editing variants in the harness view; importing a wire list from a file; cost and production time | later | - | - |

## Acceptance

The success criteria of [vision-scope.md §5](vision-scope.md) are run as the owner's acceptance (A); the scenarios are
written in `acceptance.md` at G4.
