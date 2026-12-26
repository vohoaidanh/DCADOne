# Harness - requirements

Layer 1 of the harness design ([README](../README.md)). What the harness part of dcad must let its users do, from
[vision-scope.md](vision-scope.md), [workflow.md](workflow.md) and the [decisions](../decisions.md); words as in the
[glossary](../2-design/glossary.md). Status: **approved at G1, 2026-12-25** (D-H51, D-H63); put in the order of the work, the later ones apart, each with
its step, and HR-170…HR-174 added from D-H79…D-H85 on 2026-12-26 (D-H86). Changed after the review and the trial on a real machine: HR-175…HR-189, and what left v1 (D-H87…D-H101).

Each requirement says what a user can do or what must hold, not how. An id never changes and is never used again. **Check**: how it is shown to
hold - a test (T), the owner's run (A), a measurement (M). **Area**: the file of `3-areas/` that details it. **Step**: the step that finishes it; how it
is shown there is on that step's sheet (`steps/<step>.md`), and the test in the code carries the id: `[Trait("Harness", "HR-60")]`.

## A. The Harness Studio: one page

| Id | Requirement | Check | Area | Step |
|---|---|---|---|---|
| HR-129 | One page builds a harness while it is seen: harnesses, parts and wires on the left (HR-148), the drawing, the selection with a schematic preview and the harness's checklist on the right (D-H48) | A | assignment, topology | [H2b](../steps/H2b.md) |
| HR-148 | The harnesses are managed in one list: what each still needs, its connectors, rings, splices, glands and cables; make, rename, colour, merge, delete in one step each; a part dragged onto another harness goes there; what is in no harness is shown (D-H56) | T, A | assignment | [H2d](../steps/H2d.md) |
| HR-149 | The wires of the open harness in one list: ends, colour, size, found by typing; a click shows the way along the bundles (D-H56) | T | harness-drawing | [H2b](../steps/H2b.md) |
| HR-130 | Quick start proposes whole harnesses from the schematic, one per connected part beyond a cabinet's wall, cut at inline connectors (D-H64), ground points shared, then every group of parts that is left; *Generate* one or all in one step (D-H49); after *Generate all* every wire is in a harness, or it is said why not (D-H91) | T | assignment | [H2a](../steps/H2a.md) |
| HR-160 | The page names the one next step of a harness with the button that does it (D-H61) | A | assignment | [H2f](../steps/H2f.md) |
| HR-151 | A terminal, a seal, a ring, a protection, a connector or a bundle opens by a double click on it, or *Properties*, in a window that draws it and holds all its settings; parts that do not fit are shown with why; a choice is made for one or for all like it (D-H58) | T, A | connectors, protection | [H5](../steps/H5.md) |
| HR-152 | Tools (cut, inline connector, protections, clip, grommet, bend, measure) are dragged onto the harness or picked and clicked; the drawing shows what will happen before it does (D-H58) | A | assignment, protection, topology | [H5](../steps/H5.md) |
| HR-163 | Everything the drawing can show or hide is in one *Show* list, with an eye beside each kind in the harness list; what is shown belongs to the harness, is stored with it, and is printed as shown; one *Settings* window holds all of it, and can give it to every harness (D-H69, D-H82) | T | harness-drawing | [H2c](../steps/H2c.md) |
| HR-171 | Every function has one home in the menus, named as the tabs of the Schematic; tray, bar, small bar, right button and keys are short cuts to it; a command that cannot run is grey and says why; one is found by its words (D-H81) | T | architecture | [H2a](../steps/H2a.md) |
| HR-172 | Where a function stands, its words, picture and key are data: moving it changes no code (D-H84) | T | architecture | [H2a](../steps/H2a.md) |
| HR-187 | The app changes between the Schematic and the Harness workspace: tabs, left panel, keys and menus are those of the one that is open; both stay open side by side (D-H94) | T, A | architecture | [P7](../steps/P7.md) |

## B. Harnesses and what belongs to them

| Id | Requirement | Check | Area | Step |
|---|---|---|---|---|
| HR-01 | Make, rename, delete a harness: tag, name, part number (its revision: HR-105, later); deleting one leaves its wires unassigned (D-H25) | T | assignment | [H2a](../steps/H2a.md) |
| HR-02 | A harness may have a topology or not, and gain or lose one later (D-H25) | T | assignment, topology | [H2a](../steps/H2a.md) |
| HR-05 | Split a harness into two, and merge two into one, in one step, with the inline connectors this needs proposed | T | assignment | [H2g](../steps/H2g.md) |
| HR-137 | An inline connector dropped on a bundle splits the harness there or makes a service break, the wires cut into runs, one step | T | assignment | [H2g](../steps/H2g.md) |
| HR-153 | A cut is placed to the mm, says which parts stay and which leave, and lets the engineer swap the sides; the side at the cabinet keeps the harness's tag by default (D-H58) | T | assignment | [H2g](../steps/H2g.md) |
| HR-11 | Assign from the schematic: selected devices or connectors ▸ *Assign to harness* | T | assignment, schematic-side | [H2d](../steps/H2d.md) |
| HR-12 | A wire's harness follows D-H29 / D-H34: by hand; else its housings; housings of two harnesses = a wire between harnesses; both ends in one cabinet with a harness = that harness; no housing = the location's default, else unassigned | T | assignment | [H2a](../steps/H2a.md) |
| HR-13 | Put a wire or a cable in a harness by hand; that always wins | T | assignment | [H2d](../steps/H2d.md) |
| HR-131 | Placing a part on a harness's drawing puts it in that harness; a wire with no housing goes to the harness whose drawing holds both its ends; a gland placed decides a wall wire (D-H47) | T | assignment | [H2d](../steps/H2d.md) |
| HR-132 | Parts wired to the harness are offered first, one by one or *Add all*; a part with no wire to it may be added with a warning (D-H50) | T | assignment | [H2d](../steps/H2d.md) |
| HR-15 | Unassigned wires and wires between harnesses are listed, each with its fix | T | assignment | [H2d](../steps/H2d.md) |
| HR-16 | *Colour by harness* on the schematic; unassigned wires in the warning colour | T | schematic-side | [H2d](../steps/H2d.md) |

## C. Inline connectors and numbers

| Id | Requirement | Check | Area | Step |
|---|---|---|---|---|
| HR-22 | The pieces joined through inline or bulkhead connectors are one run with one number, unique among runs; a piece is shown as harness + number (`W1-1023`); renumbering, locking and search act on the run (D-H09, D-H37) | T | assignment | [H1a](../steps/H1a.md) |
| HR-20 | For a wire between two harnesses, insert an inline connector (an existing one or a new one, free pins proposed); several wires into one connector at once | T | assignment | [H1b](../steps/H1b.md) |
| HR-21 | Inserting splits the wire into two wires, one per harness, also when the connector is not drawn; removing joins them again (D-H27) | T | assignment | [H1b](../steps/H1b.md) |
| HR-26 | Removing an inline connector asks, for each value the two pieces differ in, which side to keep; nothing is lost silently (D-H39) | T | assignment | [H1b](../steps/H1b.md) |
| HR-24 | An inline connector not drawn on the schematic is shown small or hidden there; it can be drawn later | T | schematic-side | [H1b](../steps/H1b.md) |
| HR-82 | "Drawn on no page" is a notice the project can turn off, never an error (an inline connector or a splice made on the harness) | T | checks | [H1b](../steps/H1b.md) |

## D. Cabinets, boxes, slots

| Id | Requirement | Check | Area | Step |
|---|---|---|---|---|
| HR-30 | Put devices in a cabinet (menu, or drag in the Devices navigator); they take its location; the navigator shows cabinet ▸ devices | T | cabinets | [P2](../steps/P2.md) |
| HR-03 | A harness may belong to a cabinet; the wires lying wholly in that cabinet go to it (D-H26, step 3b of D-H34) | T | assignment, cabinets | [H2e](../steps/H2e.md) |
| HR-23 | A bulkhead connector has a housing on each side, each with its own harness and chart (D-H19) | T | cabinets, connectors | [H2e](../steps/H2e.md) |
| HR-36 | Where wires enter a cabinet: any number of entry nodes (glands, grommets) put on the harness, each with the wires and cables that go through it (D-H64), with a length inside the cabinet per wire or cable, which may be empty (D-H33) | T | cabinets, topology | [H2e](../steps/H2e.md) |
| HR-31 | A holder has slots; a device is plugged into a slot - one at a time, a run at once, or asked when placed (D-H23) | T | cabinets | [H3c](../steps/H3c.md) |
| HR-32 | A plugged device's symbol shows its slot and the real pin; its wires end, on the harness, where the slot really is (a terminal of the slot, or a pin of the box's connector) | T | cabinets | [H3c](../steps/H3c.md) |
| HR-33 | Moving a device to another slot changes its wires' ends on the harness, not the schematic | T | cabinets | [H3c](../steps/H3c.md) |
| HR-34 | A holder has an overview of its slots: device, value, page, free | T | cabinets, outputs | [H3c](../steps/H3c.md) |
| HR-35 | A relay and its own socket are one device with two parts (D-H14); the socket is the housing of the relay's port (D-H96) | T | cabinets, library | [H3c](../steps/H3c.md) |

## E. The drawing, paths, lengths

| Id | Requirement | Check | Area | Step |
|---|---|---|---|---|
| HR-61 | A draft topology made by dcad: a trunk with a branch for each device, the ends of one device at one point | T | topology | [H2a](../steps/H2a.md) |
| HR-60 | Draw a topology: segments, breakouts by splitting a segment, connector ends dragged from a *Not placed* list onto node ends; splices and glands on nodes; clips, grommets and labels on a bundle at so many mm, not cutting it (D-H65) | T, A | topology | [H2c](../steps/H2c.md) |
| HR-62 | A segment's length is a number; the drawing is not to scale (D-H05) | T | topology | [H2b](../steps/H2b.md) |
| HR-150 | Dragging a part, a breakout or a bundle makes its branch longer or shorter in any direction, what hangs beyond keeps its shape, typed lengths and cut lengths do not change; one undo step (D-H57) | T | topology | [H2c](../steps/H2c.md) |
| HR-140 | *Tidy*: a straight trunk and branches at right angles, the topology and lengths unchanged, one step (D-H51) | T | topology | [H2c](../steps/H2c.md) |
| HR-173 | Deleting takes the thing itself and nothing else; a point between two bundles joins them, a part leaves its bundle and finds it again; where it cannot be, it says why (D-H85) | T | topology | [H2c](../steps/H2c.md) |
| HR-157 | A splice is placed in the bundle by itself, off breakouts and other splices, and slid along the harness by a drag; the total length does not change (D-H61) | T | topology, connectors | [H2c](../steps/H2c.md) |
| HR-135 | The length table: every bundle in order, a pasted column fills it in one step | T | topology | [H2f](../steps/H2f.md) |
| HR-136 | Distances measured on the machine between two parts are kept and solved together; the bundles they fix are set, the rest estimated and marked | T | topology | [H2f](../steps/H2f.md) |
| HR-63 | Every wire gets a path: the shortest by length; a wire with no path is listed | T | routing | [H2a](../steps/H2a.md) |
| HR-64 | Cut length = path + length inside a cabinet + end allowances (+ service loop), rounded up to the project's step; what is not known yet is written with it, never left out (D-H90) | T | routing | [H2f](../steps/H2f.md) |
| HR-65 | In a harness with no topology each wire and cable has its own length, which may be empty ("measured on site", D-H11) | T | routing | [H2e](../steps/H2e.md) |
| HR-66 | Wire count and bundle diameter per segment, shown on it | T | routing | [H2b](../steps/H2b.md) |
| HR-67 | Production data of a wire: type, colour, size, strip length, end allowance, service loop (D-H10) | T | routing, connectors | [H2f](../steps/H2f.md) |
| HR-177 | A length that is not known is said where it is used and stops *ready*; one number at a cabinet's wall for all its wires; one length for many bundles in one step (D-H90) | T | routing | [H2f](../steps/H2f.md) |

## F. Ends: connectors, studs, splices

| Id | Requirement | Check | Area | Step |
|---|---|---|---|---|
| HR-50 | A chart per harness-side housing: one row per cavity - cavity, wire, colour, size, terminal, seal, far end; its view side printed (D-H19) | T | connectors | [H3a](../steps/H3a.md) |
| HR-51 | The housing is proposed from the device connector's mating parts; a choice is offered again for the next device of the same part | T | connectors | [H3a](../steps/H3a.md) |
| HR-52 | Cavities are numbered like the pins by default and can be renumbered (D-H15) | T | connectors | [H3a](../steps/H3a.md) |
| HR-53 | Terminals and seals are proposed from the housing and the wire size; *Auto-fill* sets every cavity with one valid choice; the rest is marked | T | connectors | [H3a](../steps/H3a.md) |
| HR-133 | Open choices of the same kind (same parts fit, same wire size) are answered once for all of them (CN-04a) | T | connectors | [H3a](../steps/H3a.md) |
| HR-154 | A wire's size and colour are changed at its end on the harness; the schematic and every harness of the run follow, parts that no longer fit are said (D-H58) | T | connectors, schematic-side | [H3d](../steps/H3d.md) |
| HR-178 | Wires are selected where they are seen, found by what they are, and their size, colour, type and terminals changed, one or many in one step (D-H89) | T, A | connectors | [H3d](../steps/H3d.md) |
| HR-55 | Two wires in one cavity, with a terminal that takes both; *Bridge* on chosen cavities makes the jumper wires (D-H13, D-H22) | T | connectors | [H3a](../steps/H3a.md) |
| HR-84 | Pins of one connector drawn alone or in groups on any page, with cross-references to the others (D-H12) | T | schematic-side | [H3a](../steps/H3a.md) |
| HR-86 | A wire's colour, size and type are one value, edited from either side (D-H18) | T | schematic-side | [H3d](../steps/H3d.md) |
| HR-56 | A stud or ground point lists its ring terminals in stacking order with harness and wires; wires of one harness share a ring terminal or not, per stud; a limit per stud (D-H16, D-H30) | T | connectors | [H3e](../steps/H3e.md) |
| HR-57 | Ferrules on terminal blocks, shared by harnesses like studs | T | connectors | [H3e](../steps/H3e.md) |
| HR-175 | A terminal without a housing - ring, push-on, fork, one-way connector, ferrule - is asked for at each wire end that has none, drawn on its wire, counted; an unknown stud size is said, not assumed (D-H88) | T, A | connectors | [H3e](../steps/H3e.md) |
| HR-58 | A splice belongs to the harness of its wires; wires of two harnesses in one splice are an error (D-H31) | T | connectors | [H3b](../steps/H3b.md) |
| HR-59 | A device connector at the end of its flying leads is a device connector; bare flying leads are joined by a splice (D-H29) | T | connectors, library | [H3b](../steps/H3b.md) |
| HR-179 | A component built into the harness (diode, resistor, inline fuse holder) lies in a bundle and is in the harness's bill of materials (D-H92) | T | connectors | [H3b](../steps/H3b.md) |
| HR-83 | A second wire to a pin asks *Splice / Two wires in this cavity / Cancel*; the answer can be the default (D-H21) | T | schematic-side | [H3b](../steps/H3b.md) |
| HR-144 | Choose where a shared signal branches: at a pin, a stud, a splice, or a new splice before a pin, in one step; the net does not change and the schematic follows (D-H53) | T | connectors, schematic-side | [H3b](../steps/H3b.md) |
| HR-145 | Before choosing a branch point, each choice says what it does: wire more or less, cavities freed or taken, wires that carry more, a cabinet wall passed, a wire left between harnesses or in none (D-H53) | T | connectors | [H3b](../steps/H3b.md) |
| HR-146 | Two wires in a sealed cavity is an error; its fix puts a splice before the cavity (D-H53) | T | connectors, checks | [H3b](../steps/H3b.md) |
| HR-54 | Cavity plugs for the empty cavities of a sealed housing; spare cavities; a spare wire ends on a wire end (dead end) tagged by dcad and placed on the topology; nets, checks and tests treat it as insulated (D-H17, D-H38) | T | connectors | [H3c](../steps/H3c.md) |

## G. Cables

| Id | Requirement | Check | Area | Step |
|---|---|---|---|---|
| HR-40 | Make a cable from a cable part (cores with colours or numbers, outer diameter, shield); its cores are wires of the project (D-H24) | T | cables | [H4](../steps/H4.md) |
| HR-41 | Make wires cores of a cable: a cable mark across them on the schematic, or *Put in cable*; cores proposed by colour or number | T | cables, schematic-side | [H4](../steps/H4.md) |
| HR-14 | A cable is assigned as a whole; its cores follow; its ends in two harnesses with no connector between are an error whose fix inserts one (D-H32, D-H35) | T | cables | [H4](../steps/H4.md) |
| HR-25 | An inline or bulkhead connector splits a cable into a piece per harness; the shield goes through a cavity or ends on each side (D-H35) | T | cables | [H4](../steps/H4.md) |
| HR-42 | A shield is the cable's `SH` core: grounded at one end, at both, or free (a wire end); it has its terminal and length (D-H44); a bought twisted pair (shielded or not) is a cable of two cores | T | cables | [H4](../steps/H4.md) |
| HR-43 | A cable runs alone (one length, a strip length at each end) or along a topology, counted in a bundle by its outer diameter | T | cables, routing | [H4](../steps/H4.md) |
| HR-44 | A cable gland's size is proposed from the cable's outer diameter | T | cables | [H4](../steps/H4.md) |
| HR-45 | A pair the shop twists is a twist group of ordinary wires, shown as a note in the tables; it passes inline connectors like any wires (D-H36) | T | cables, outputs | [H4](../steps/H4.md) |

## H. Protection and what is on the bundles

| Id | Requirement | Check | Area | Step |
|---|---|---|---|---|
| HR-70 | Protections on segments: tape, conduit, braided sleeve, heat-shrink; size proposed from the bundle; start and end offsets | T | protection | [H5](../steps/H5.md) |
| HR-71 | Clips, cable ties, grommets as parts on a bundle, at so many mm (D-H65) | T | protection | [H5](../steps/H5.md) |
| HR-134 | *Protect all*: the project's default protection on every bundle that has none, sized from each bundle (PR-01a) | T | protection | [H5](../steps/H5.md) |
| HR-158 | A protection stops short of connectors and rings by itself; its ends are dragged; the bill of materials counts what is covered (D-H61, PR-02) | T | protection | [H5](../steps/H5.md) |
| HR-159 | Labels on bundles: dropped with a tool, words from the place unless typed, slid by a drag, counted in the bill of materials (D-H61) | T | protection, outputs | [H5](../steps/H5.md) |
| HR-180 | What the drawing does not show to scale is written in mm: where a clip, a grommet, a label is, where a protection starts or stops when that is not the rule (D-H91) | T | protection, harness-drawing | [H5](../steps/H5.md) |
| HR-162 | What is put on the bundles - each kind of protection, clips, grommets, labels - is selected, changed and taken off one by one, several together or all of a kind, in one undo step; taking anything off never takes the bundle; a point taken out joins its two bundles (D-H69, D-H85) | T | protection | [H5](../steps/H5.md) |
| HR-164 | Several bundles are selected with Shift + click, a window or all at once, and take one protection together (D-H69) | T | protection | [H5](../steps/H5.md) |

## I. While working

| Id | Requirement | Check | Area | Step |
|---|---|---|---|---|
| HR-91 | Shown while working, with the way out beside it, never as a list of warnings (D-H66): parts wired and not placed, lengths to type, wires with no path, wires between harnesses or in none, housings / terminals / seals / rings to choose, a part that does not fit its wire or its cavity, two wires in a sealed cavity | T | checks | [H5](../steps/H5.md) |
| HR-85 | A selection shows on the schematic and on the harness, both ways; schematic and harness can be open side by side | T | schematic-side | [H2b](../steps/H2b.md) |

## J. The sheet and its tables

| Id | Requirement | Check | Area | Step |
|---|---|---|---|---|
| HR-165 | The size of the sheet of a harness is chosen (A4 to A0); the sheet with the project's plot frame and title block stands on the page while the harness is built, and prints as it stands; the title block is the schematic's, its fields are filled once for the project (D-H71) | T, A | harness-drawing | [H2b](../steps/H2b.md) |
| HR-156 | The datum of lengths is one rule printed on every harness sheet (D-H61) | T | harness-drawing | [H2b](../steps/H2b.md) |
| HR-169 | Wire sizes show in mm² or AWG by the project's setting, everywhere on the harness as on the schematic; where two sizes share a gauge and a mistake would cost a wire, both are shown (D-H76) | T | outputs, connectors | [H2b](../steps/H2b.md) |
| HR-174 | Connectors, studs and ground points have their table on the drawing, a splice or a gland when asked; shown or hidden all at once or one by one (D-H80) | T | topology, harness-drawing | [H2b](../steps/H2b.md) |
| HR-176 | *Generate*, *Add all* and *Tidy* lay a harness out in one way: straight trunk, parts of one place together, nothing on anything else, the trunk folded for the largest letters; tables of more than 24 rows in columns (D-H91) | T, A | topology | [H2b](../steps/H2b.md) |
| HR-100 | A harness drawing on the project's plot frame: topology with lengths as dimensions, connector callouts, protections, splices, BOM, notes, title block; tables follow the data | T, A | harness-drawing | [H8b](../steps/H8b.md) |
| HR-168 | Which tables stand on a harness's sheet is chosen table by table (bill of materials, wire list, continuity test, notes, connector tables); they are inserted, moved and set in columns by hand, or dcad places them; one that is off or finds no room prints on its own page (D-H73) | T, A | harness-drawing | [H8b](../steps/H8b.md) |
| HR-139 | A harness sheet that is not ready (lengths not typed, parts not chosen, errors) carries NOT FOR PRODUCTION and why | T | harness-drawing | [H8a](../steps/H8a.md) |
| HR-182 | A harness too large for its paper goes over several sheets, cut between two rows of its trunk, each with the title block and a mark where the bundle goes on; letters under 1.8 mm are said with the ways out (D-H91) | T, A | harness-drawing | [H8a](../steps/H8a.md) |
| HR-155 | Nothing of the page prints: no boxes, buttons, hints or dots in a table or on the drawing; the lines of marked wires only on their own sheet (D-H60) | T | harness-drawing | [H8b](../steps/H8b.md) |
| HR-142 | Mark any wires (from the wire list, the Properties of a part, the schematic): each is a thin line, green or a chosen colour, from its row in the table at one end to its row at the other, with its number; a part whose table is off shows the rows of its marked wires only. No line runs through a table; the rest of the drawing does not change. Marks are not stored (D-H52, D-H55) | T, A | harness-drawing | [H8c](../steps/H8c.md) |
| HR-143 | Print the marked wires of a harness: the drawing and a table with from, to, colour, size, cut length and the other harnesses the wire runs through; readable in black and white (D-H52) | T, A | harness-drawing | [H8c](../steps/H8c.md) |

## K. The shop's tables and prints

| Id | Requirement | Check | Area | Step |
|---|---|---|---|---|
| HR-101 | Connector charts, cut list (with a CSV for cutting machines), splice list, continuity test table, cable and core tables, stud tables, bill of materials | T | outputs | [H8d](../steps/H8d.md) |
| HR-170 | Wires are bought and cut by reel: the bill of materials and the cut list have one group per type, size and colour, with the number of wires and metres; a core counts with its cable only (D-H79) | T | outputs | [H8a](../steps/H8a.md) |
| HR-181 | The first papers of a harness: its drawing, bill of materials and cut list, on the project's title block, and as CSV | T, A | outputs | [H8a](../steps/H8a.md) |
| HR-183 | One page *Tables*: any table of the harnesses, with filters; what is typed somewhere is typed there too, for many rows at once (D-H100) | T | outputs | [H8d](../steps/H8d.md) |
| HR-104 | A harness with no topology prints its wire table and cut list | T | outputs | [H8d](../steps/H8d.md) |
| HR-109 | A continuity test table per harness, ending at its inline connectors; a system test table following each run across harnesses (D-H41) | T | outputs | [H8d](../steps/H8d.md) |
| HR-102 | Wire markers and harness labels; a marker prints the number, or number + harness if the project says so (D-H41) | T | outputs | [H8d](../steps/H8d.md) |
| HR-106 | Printed and exported with the project's outputs (PDF, CSV, Excel) and `dcad-cli` | T | outputs | [H8a](../steps/H8a.md) |
| HR-166 | Cut list, continuity test and wire markers of a harness, a cabinet's wiring included, print on the project's title block and go to CSV; nothing is typed for them (D-H72) | T, A | outputs | [H8b](../steps/H8b.md) |
| HR-167 | Everything the shop needs of one harness prints in one go, each page at its own paper size (D-H72) | T | outputs | [H8b](../steps/H8b.md) |
| HR-103 | An overview from the cabinets outwards: what leaves each cabinet (wall connectors, glands), the harness behind it, the places and parts it goes to, the next harness behind an inline connector; drawn from the data, printed on A3 (D-H54) | T, A | outputs | [H8c](../steps/H8c.md) |
| HR-147 | Find a part, a connector or a wire on the overview: its way from the cabinet lights up and its wires are listed end to end with the cavity at each connector (D-H54) | T | outputs | [H8c](../steps/H8c.md) |

## L. Library

| Id | Requirement | Check | Area | Step |
|---|---|---|---|---|
| HR-110 | Parts for harnesses: housings (cavities, compatible terminals and seals, plug for empty cavities), terminals (sizes they take, kind: cavity, ring, ferrule), seals, cavity plugs, cables, protections, clips, glands, grommets, splices | T | library | [H5](../steps/H5.md) |
| HR-111 | A device part's connectors name their mating parts; a holder part names its slots and their pins | T | library | [H3c](../steps/H3c.md) |
| HR-188 | Housings, terminals, seals, plugs and cables are made in the app by a form or from CSV; a housing is chosen by ways, maker and seal where none is known to mate, and remembered for that part (D-H95) | T, A | library | [P8](../steps/P8.md) |
| HR-185 | A company's values - units, locations, harness values, what a drawing shows - come from its library, for every project made on any machine (D-H99) | T | library | [H9c](../steps/H9c.md) |
| HR-186 | The columns of a table, their order, names and grouping are data of the library (D-H99) | T | outputs, library | [H9c](../steps/H9c.md) |

## M. The whole product

| Id | Requirement | Check | Area | Step |
|---|---|---|---|---|
| HR-121 | Nothing is synchronised: every table and drawing follows a change at once (D-H04) | T | all | [H9b](../steps/H9b.md) |
| HR-120 | Every change is one undo step, from the schematic or the harness | T | all | [H9b](../steps/H9b.md) |
| HR-189 | Joining, splitting or changing a device on the schematic takes the harness data of its pins along; refused only when two would land in one cavity (D-H96) | T | schematic-side | [H0c](../steps/H0c.md) |
| HR-122 | English and Vietnamese, as the rest of dcad | T | all | [H9b](../steps/H9b.md) |
| HR-123 | A vehicle-sized project (about 3 000 wires, 10 harnesses) stays smooth: a change shows in under 100 ms, a whole harness drawing in under 1 s | M | architecture | [H9b](../steps/H9b.md) |
| HR-141 | Operations, page switches and time to a finished harness are measured on the demo machine and do not exceed the mockup's (vision-scope §5.7) | M | all | [H9b](../steps/H9b.md) |
| HR-124 | An add-on reads the whole harness through the Sdk - harnesses, topology with drawn positions, housings and cavities, paths, protections - proved by a test add-on (D-H06) | T | architecture | [H9a](../steps/H9a.md) |
| HR-184 | An add-on is installed by putting it in a folder; one that fails is named and left out (D-H98) | T | architecture | [H9a](../steps/H9a.md) |
| HR-126 | Data of an add-on that is not installed is kept (project rule, ADR 0013) | T | architecture | [H0a](../steps/H0a.md) |

## Not in version 1

Kept so that nothing is lost and the design leaves room for them. No step has them.

| Id | Requirement | When | Area |
|---|---|---|---|
| HR-80 | Add connectors and wires in the harness view, with no schematic page; they are devices and wires of the project (D-H04) | after v1 (D-H70) | direct-entry |
| HR-81 | Rows pasted into a harness's wire table become wires | after v1 (D-H70) | direct-entry |
| HR-04 | A location may be given a default harness, used only to propose | after v1 (D-H100): *Generate*, a drag and *Assign* do it | assignment |
| HR-10 | A table of every connector that takes a harness-side housing, assigned one or many at once | after v1 (D-H100): the list of harnesses does it | assignment |
| HR-90 | Harness checks run with the project's DRC; a click on an issue shows it on the schematic or the topology | add-on after v1 (D-H66) | checks |
| HR-92 | Design rules and the shop's weekly mistakes: too many rings on a stud, protection or gland too small, ring terminal hole not matching the stud; splice over its total cross-section or wire count; cut length shorter than strip lengths + allowances; housing not mating with the device's connector; terminal not fitting the cavity; one cavity used twice (a fuse rating above what its wire carries is ELEC005, which exists) | add-on after v1 (D-H66) | checks |
| HR-105 | Release a harness with the project's revision mechanism: its revision on its drawing and labels; a released harness that changes is flagged (D-H52) | later | outputs |
| HR-138 | Changes made on the schematic since the engineer looked, listed with their effect per harness | with versions (D-H100); what is left to do shows in v1 | schematic-side |
| HR-107 | What changed in one harness since its release, listed and marked on the harness; wires taken out shown as *pulled out* or *cut and left* (D-H52) | later | outputs |
| HR-108 | Tiled printing of a full-size board on A3 sheets | later | harness-drawing |
| HR-112 | Company part codes: one internal code for several interchangeable maker parts (Q-H03) | later | library |
| HR-113 | Accessories of a housing (secondary lock / TPA, cover, back shell) in the BOM (D-H45) | later | library, outputs |
| HR-125 | The full-size formboard | add-on | - |
| HR-127 | Editing variants in the harness view; importing a wire list from a file; cost and production time | later | - |
| HR-128 | Every shop table row shows its option expression; outputs can be made for one configuration (D-H67: not a concern of v1) | later | outputs |
| HR-161 | Housings, terminals and seals **drawn** in the Library: places of the cavities, outline (D-H62; the room for it: LB-07) | later | library |

## Acceptance

Step by step on the sheets of `steps/`; the whole, by the success criteria of [vision-scope.md §5](vision-scope.md), in
[acceptance.md](../acceptance.md).
