# Harness Studio - proposal and mockup S1

Status: **approved by the owner 2026-12-24** ("Ok duyệt các ý theo bạn đề xuất": D-H47…D-H50). Mockup: open
`studio.html` in a browser (same folder). It replaces, as the main way of building a harness, the table-first flow of
mockups M1 / M3 (`m1-assignment.html`), which stays only as a record of the earlier design.

## 1. Why

The owner's run of M1 / M3 (2026-12-24): making a harness took a dialog of locations, a jump to the drawing, warnings
about connectors outside the harness, and back to the Start page for the next one; what went into a harness was decided by
locations, not seen. The owner asked for one page where the harness is seen while it is built, with quick proposals on the
left and parts dragged in one by one (*X10.OUT out of the box, then the others*). Measure: operations, page switches,
time, steps to a finished harness; flexibility to extend.

## 2. The page

```
┌ dcad ─ Schematic | Harness ──────────────────────── demo machine ─ Harness Studio ──────────── Start again ▾ ┐
│ [■ A30-W Main box wiring] [■ W1 Engine bay · 8 parts] [■ W2 Chassis and cabin] [■ W3 Roof] [+ New harness]    │
├─ Build ───────────────┬─ drawing ───────────────────────────────────────────┬─ selection ─────────────────────┤
│ find a part            │ select bundle fit Lengths del   Parts · Wired · Lengths · Routed │ harness / part / bundle │
│ QUICK START [Gen. all] │                                                     │ tag, name, part number          │
│ ┌ Engine bay harness ┐ │        X1 o--+          +--# S2.X1                  │ TO FINISH W2 (checklist, a fix  │
│ │ PG16 X1 S1 M1 G1 … │ │   PG16 |=====+==========+                           │ button on each line)            │
│ │ [Generate] [Show]  │ │              +--o GP1   +--# S3.X1                  │ ITS WIRES (pin, wire, colour,   │
│ └────────────────────┘ │                                                     │ goes to, harness, + add)        │
│ WIRED TO W2  [Add all] │   lengths in orange "500 ?" until typed (L)         │ WIRE 17 END TO END              │
│  # X20.M  …        [+] │                                                     │ ON THE SCHEMATIC (preview;      │
│ > Through a ground pt  │                                                     │ click = the schematic over      │
│ > Other parts          │ prompt: what to do next                             │ the page)                       │
├────────────────────────┴─────────────────────────────────────────────────────┴─────────────────────────────────┤
│ Harnesses 4 · Wires in a harness 32/32 · Lengths to type 0            Operations 26 · Tab switches 0 · Time    │
└────────────────────────────────────────────────────────────────────────────────────────────────────────────────┘
```

- **Harness tabs** across the top (since 2026-12-25 the list of harnesses on the left, §13): one per harness; *+ New harness* makes an empty one at once (no dialog; its name
  follows the places of its parts until the engineer types one). A cabinet's wiring is a tab with its wire list.
- **Left, Build:**
  - **Quick start**: whole harnesses read from the schematic (§3). *Generate* makes one with its drawing drafted; *Generate
    all* makes every one in one step; *Show* opens them on the schematic.
  - **Wired to W2**: the parts with a wire to what W2 holds and not on its drawing - the next thing to add. Drag one, *+*
    (placed next to the part it is wired to), or *Add all*.
  - **Only through a shared ground point** (folded): parts reached only through a ground point W2 also lands on; they
    usually belong to another harness.
  - **Other parts in no harness** (folded once the harness has parts), by place; **On other harnesses** (folded).
  - A search box over all of them.
- **Centre, the drawing**: the harness as it is built. Dropping a part: on a free open end - there; on a bundle - a branch
  from that point; near the drawing - a branch from the nearest node (at least 140 units long); on an empty page - the
  first part, and a harness is made for it (one undo step). Drag a node to reshape, click a length to type it, **L** types
  the draft lengths one after the other, **B** draws a bundle by hand, **F** fits, **Del** takes the selection off. A step
  bar above the drawing (Parts · Wired, not placed · Lengths to type · Routed) and a prompt line below say what is left.
- **Right, the selection**: a part - its wires (pin, wire, colour, where it goes, its harness, *+ add* the far end), the
  chosen wire end to end through every harness and connector, a **preview of the schematic** with its wires lit (a click
  opens the schematic over the page, no page change). Nothing selected - the harness: tag, name, part number and a
  **checklist** to finish it, each line with its fix (*Add all*, *Type them (L)*, separate pieces, wires between harnesses).
- **Status bar**: harnesses, wires in a harness, lengths still to type, and counters of what the engineer did.

## 3. How a harness is found (Quick start)

A harness is cut where it meets something else. dcad starts from each such place that is in no harness yet - a gland in a
cabinet wall, the outside half of a wall connector (X10.OUT), each half of an inline connector (X20.M, X20.F) - and follows
the wires outward:

| Reached | Goes on? | Why |
|---|---|---|
| Connector, stud, splice | yes, through all its wires | part of the same bundle |
| The other stud of a device (a battery's − beside its +) | yes | it sits at the same place |
| Ground point | no (taken, not followed) | shared by harnesses: each has its own ring terminals there |
| Gland, the mating half of a connector | no | where this harness ends |
| A connector already in a harness | no | it is that harness's |
| An end inside a cabinet | no | the cabinet's own wiring |

Places already covered by an earlier proposal are not proposed again. A cabinet whose inside has wires and no wiring
harness is proposed as *Main box A30 wiring*. Names come from the places of the parts (ground points left out); tags are the
next free `W`. On the demo machine this gives exactly the four harnesses an engineer would make: Main box wiring; Engine
bay (from gland PG16: X1, S1, M1, G1+, G1−, GP1, gland PG11); Chassis and cabin (from X10.OUT: S2, S3, X20.M, GP1); Roof
(from X20.F: E1, E2, SP1).

The proposals are a provider behind one interface (§6): another rule (by location, by a company template, from a previous
machine) is another provider, not a change of the page.

## 4. Rules the page relies on

| Rule | Status |
|---|---|
| Placing a connector on a harness's drawing puts it in that harness by hand | existing (topology) |
| **A wire with no housing to decide it (stud to stud, a gland to a stud) is in the harness whose drawing holds both its ends** - derived-data §3, after the housing step, before the cabinet and location steps | **new, D-H47 (proposed)** |
| A wire through a cabinet wall whose gland is on a harness's drawing is decided (no HARN012 warning): placing the gland is the engineer's *through a gland* | **new, part of D-H47** |
| A ground point or stud may be on several harnesses' drawings, each with its own ring terminals (D-H30) | existing |
| Locations and default harnesses still propose (D-H08, D-H26) for engineers who assign in the table; the Studio does not need them | existing, now optional |

Model change for D-H47: none in the file format - a part on a drawing is already stored (topology nodes, connector-end
placement, ring terminals on a stud); the rule is derived data.

## 5. Measured on the demo machine (the agent's runs in the mockups, 2026-12-24)

Task: all four harnesses of the demo machine made, every wire in a harness and routed, every length typed (22 bundle
lengths; typing a length is one operation).

| | M1 / M3 (Start page, New harness dialog, drawings) | Studio, Quick start | Studio, by hand |
|---|---|---|---|
| Operations other than typing lengths | 11 (4 dialogs: open, tick, Create; 2 *Through a gland*) | **1** (*Generate all*) | 4 per harness (W2: drag X10.OUT, S2, S3, *Add all*) |
| Dialogs | 4 | **0** | **0** |
| Page / tab switches | about 9 (Start ↔ each drawing, Assignment to check) | **0** to build; 1 per harness to type its lengths | **0** |
| Wires left in no harness / issues after | 0 / 2 wall wires to decide | **0 / 0** | **0 / 0** |
| Lengths typed | 22 | 22 | 22 |

Whole machine in the Studio, mixed (W2 by hand, the rest generated): **26 operations** (21 of them lengths), **0 dialogs,
0 issues**. Typing the lengths is now most of the work; ways to cut it later (not in S1): lengths from a 3D route or a
previous harness, a pasted length table, a default per place.

## 6. Extension points (flexibility)

The page is a frame over providers, each a list the Harness module (or a plugin, through the Sdk) adds to:

| Extension point | What it adds | First ones |
|---|---|---|
| `IHarnessProposal` | ways of finding harnesses (Quick start cards) | cut at cabinet walls and inline connectors (§3); later by location, from a template, from a previous project |
| `IPartSource` | what can be dragged onto a drawing | device connectors, studs, ground points, splices, glands; later clips, grommets, protections, labels from the library |
| `IPlaceBehaviour` (per part kind) | what dropping a part does | connector: a branch end; inline half: in the bundle; protection: along a bundle; clip: on a node |
| `IHarnessCheck` | checklist lines with their fix | parts wired not placed, lengths, routing, pieces, wires between harnesses; later terminals, seals, protections |
| `IHarnessLayout` | how a generated harness is drawn | trunk with two branches per breakout; later by place, from a template |

Each is chosen by a key and listed in one table (as the ribbon and settings are today), so adding one is one class, never a
change of the page. The model, its commands and its rules stay in Core / Engine (HADR-0007); the Studio is a view.

## 7. Not in S1

Protections, clips and grommets as parts; connector charts (terminals, seals); inserting an inline connector from the
Studio (it is in M1); splitting and merging harnesses; turning branches and bends (built in M3, to carry over); the drawing
sheet (M4); cables.

## 8. Decided by the owner (2026-12-24)

All four as proposed: D-H48 (1), D-H47 (2), D-H49 (3), D-H50 (4, warn).


1. Is the Studio the way to build harnesses (the Assignment table becomes a check view only)?
2. D-H47: a wire with no housing goes to the harness whose drawing holds both its ends; placing a gland decides a wall wire.
3. Quick start cuts at cabinet walls, glands and inline connectors, and leaves ground points shared (§3). Right for your machines?
4. A part with no wire to the harness may still be added, with a warning (current), or is refused?

## 9. The agent's run on the mockup (2026-12-24)

| # | Found | Done |
|---|---|---|
| 1 | Quick start: four proposals, the same harnesses as an engineer's; *Generate all*: 1 operation, 32/32 wires, 0 issues, every drawing one piece, every wire routed | as designed |
| 2 | W2 offered G1.NEG and M1 as wired to it: they reach it only through the shared ground point GP1, and their wires are in W1 | a part is *wired to* a harness only through a wire in no harness or in it, and not only through a ground point; those are listed apart, folded |
| 3 | By hand, the view zoomed in after each drop; parts dropped near the bundle got very short branches and overlapping labels | the view stays (it scrolls only when the new part is off screen); a branch is at least 140 units |
| 4 | A harness made by dropping its first part was called *New harness* and took two undo steps | its name follows the places of its parts until one is typed; one undo step |
| 5 | *Add all* only showed for two or more parts | shown from one |
| 6 | Labels cut at the edges after *fit* | wider margins |

## 10. Slices 1 and 2 (owner 2026-12-25: "hãy làm như ý bạn, chú ý kiểm tra so sánh học hỏi chức năng của các phần mềm khác như Capital, SKYCAD")

### What the other tools do, and what the Studio takes

| Tool (from its own pages) | What it does | In the Studio |
|---|---|---|
| Siemens Capital Harness Designer | a parts selector picks terminals, seals and wires per connector, with add-ons; the modular edition also cavity plugs, tapes, tubes, heat-shrink; bundle diameters, taping quantities, harness weight; connector, wire and splice tables filled by themselves | *Auto-fill* (housing, terminal, seal, ring terminal where exactly one fits; plugs and wedge locks follow); one click per group of the same choice (CN-04a); bundle Ø, tape quantity, copper weight in the BOM; tables filled from the data |
| EPLAN Harness proD | per cavity: terminal / seal / cavity plug required; *AutoAttach parts*; clips with a 2D shape for the nailboard; surface protection on bundles; 1:1 nailboard | the chart's seal and plug follow the housing (sealed by the housing, a seal per wire); clips and grommets on nodes; protections on bundles; the 1:1 sheet is M4 |
| Zuken E3.formboard | **branch rotation**; configurable connector tables placed by hand or automatically (pin, wire, cable, signal, gauge, colour, target); protection, labels and tape added from the segment diameter; bundle diameter by a packing algorithm | turn a branch by dragging its end (15° steps, Alt free), R / Shift+R, Shift+drag moves it; tables placed clear of each other and of the labels, columns chosen in the tool bar; *Protect all* sized by Ø |
| SKYCAD Electrical (Pro tier) | harness diagrams, wire and cable lengths calculated, harness BOMs; reuse of systems and configurations | cut lengths and the BOM live; reuse of a harness is a later Quick start provider (§6) |

dcad's own on top: placing is assigning (D-H47); one decision per kind of choice instead of per cavity; a part that cannot
fit is an error with its place and the way out (*X20.M cavity 3: wire 21 is 2.5 mm², no terminal of the DT 4-way
receptacle takes it - a larger cavity, or a smaller wire*), found on the demo machine by the agent's run.

### Built

- **Slice 1, the shape** (`studio.js`): bent bundles (double-click adds or removes a bend, drag it; drawing only, lengths
  kept); a branch turns about where it hangs when its end is dragged (15° steps, Alt free), Shift+drag moves the whole
  branch, R / Shift+R turn the selection; tables and labels turn with their branch. **Connector tables** (`studio-tables.js`):
  one per connector, placed clear of the other tables and of the labels, dragged by the title, columns chosen (Cav, Wire,
  Colour, mm², Terminal, Seal, Signal, To), T shows or hides them.
- **Slice 2, the parts** (`studio-parts.js`): the connector chart in the part's Properties (housing from the mating parts,
  terminal and seal per cavity, plug in empty cavities, the wedge lock); ring terminals by stud size and wire size;
  *Auto-fill* (A); choice groups; *no fitting part* errors; protections dropped on a bundle or put on all (*Protect all*),
  sized from the bundle; clips and grommets on bundles and nodes; a **bill of materials** per harness. The parts are made up
  for the mockup (generic names, no maker part numbers) and are not library data.
- The page gained the extension lists of §6 (`EXT`: layers, sections, checks, steps, tool bar, palette, drags, drops, keys);
  both slices are files that add to them, the page itself knows nothing of terminals or tables.

### The agent's run (2026-12-25)

| # | Found | Done |
|---|---|---|
| 1 | W2 after *Generate all*: *Auto-fill* set 11 parts (4 housings, 4 terminals, 3 ring terminals); 10 cavities with 1.0 mm² wires had two fitting sockets; one click chose all 10; *Protect all* sized conduit NW 7 / NW 10 by Ø; a clip; two turns of S2's branch - **6 operations**; the BOM: 4 housings, 4 wedge locks, 14 terminals, 5 cavity plugs, 3 ring terminals, 3 m of conduit, 1 clip, 12.4 m of wire, about 0.15 kg of copper | as designed |
| 2 | *Auto-fill* reported "-4 parts set": terminals are counted only once their housing is chosen | it counts what it sets |
| 3 | Wire 21 (2.5 mm²) through X20, a DT size-16 cavity: no terminal fits; it stayed an open choice, the step said done | a *no fitting part* error with the cavity, the wire and the way out; the step shows it in red |
| 4 | The step bar wrapped onto two lines | shorter labels |
| 5 | Protection labels sat on the length labels; a table covered the label of SP1 | protection labels further along the bundle; tables keep clear of part labels |
| 6 | Turning by drag: E2's branch to 15°, drawn length kept; Shift+drag moved E1 with its table; a bend; a table moved by its title - each one undo step; 5/5 wires still routed, cut lengths unchanged | as designed |

## 11. S3…S8 (owner 2026-12-25, overnight: "làm mockup S3-S8 … review thật kỹ … đề xuất tính năng mới, lặp lại cho tới khi hài lòng")

| Slice | File | What |
|---|---|---|
| S3 Inline connectors on the drawing | `studio-inline.js` | *Inline connector* dropped on a bundle: a menu - *split the harness here* (the part beyond becomes a new harness, named from its places) or *service break* (both halves stay); the wires through that bundle are cut into runs, one undo step; a wire between harnesses fixed from the checklist: *Put … in …* (either end) or *Inline connector between them* (halves placed on both drawings) |
| S4 Lengths | `studio-lengths.js` | the **length table** (Shift+L): every bundle in order from where the harness starts, numbered on the drawing, a pasted column fills it from that row down (one step); **distances measured on the machine** between two parts, kept and solved together by least squares - bundles the measures fix are solved, the rest estimated by the drawn proportions (≈), measures that disagree are shown against what the harness says; the distance along the harness between two parts, read off |
| S5 Cables | `studio-cables.js`, demo data | a shielded cable W10 (3 × 0.5 + shield, Ø 5.8) from the wall connector X10 to a boom sensor B1, on a third schematic page; counted once by its outer diameter in bundles; *Cable* column; cable length; one cable, one harness |
| S6 Prints | `studio-sheet.js` | the harness sheet on A3 from the data with NOT FOR PRODUCTION and why; the overview of harnesses with their meeting points; Print / PDF |
| S7 Changes | `studio-changes.js` | changes on the schematic since the engineer looked, compared by run (number and real ends - an inline connector put in on the harness side is not a change), each with its effect in the harness; a badge on the tabs; *Release rev A, B…*; changes since the release on the card and the tab (`A*`); the mockup's *Schematic edit* menu stands in for the schematic editor |
| S8 From the schematic | `studio-schassign.js` | the schematic over the page: click devices to pick them, *Add n to W2* / *New harness with n* (one step, each part next to what it is wired to; of an inline connector only the half wired to the picked devices); a wire clicked shows its pieces; a double click shows the part on the drawing |

New checks found while building: a wire on a pin the housing has no cavity for; parts chosen before a wire size changed that no
longer fit (*Choose them again*); a cable with cores in two harnesses.

### The agent's runs (2026-12-25)

| # | Found | Done |
|---|---|---|
| 1 | Split of W2 on the bundle to X20.M: W4 made with X21.F and X20.M, run 17 = A30-W-17 → W2-17 → W4-17 → W3-17; no wire left out, no wire between harnesses; undo exact | as designed |
| 2 | Service break: 8 wires cut, the harness still one piece (mated halves count as joined), 17/17 routed | pieces of a drawing join through an inline connector whose halves are both on it |
| 3 | E1 put in W2 by hand: the checklist offered *Put E1.X1 in W3*, *Put X20.F in W2*, *Inline connector between them*; each fixed it in one step | as designed |
| 4 | The length table began at G1.POS, not where the harness starts | it begins at the node of the harness's first part (the Quick start seed, or the first part dropped) |
| 5 | A second measured distance overwrote the first's estimate (X20.F→E1 1 500 became 1 390) | the measures are kept and solved together; 3 measures fix 3 bundles exactly; disagreeing measures give a least-squares compromise and are shown |
| 6 | A first solver made every bundle an estimate (its damping too strong) | least squares on the measures with a small pull towards the drawing |
| 7 | Inline connectors made on the harness side counted as schematic changes | harness-made devices are not schematic facts |
| 8 | Parts that no longer fit were only shown when nothing else was open | a line of their own with *Choose them again* |
| 9 | Picking X20 on the schematic put both its halves in one harness | only the half wired to the picked devices |
| 10 | The tool bar overflowed and hid the steps | the steps have a bar of their own under the tool bar |
| 11 | The demo's 2.5 mm² ground wire fits no DT size-16 cavity: W2 and W3 could not be released | the error opens its wire on the schematic; the mockup's edit *Wire 21 to 1.5 mm²* fixes it; then every harness is released |

**Whole demo machine to production-ready, in the Studio:** *Generate all*, then per harness *Auto-fill*, one choice group,
*Protect all*, the length table pasted, *Release* - **15 operations, 2 tab switches, 0 dialogs**, 4 harnesses released
(after the one schematic fix). The first measure (S1, §5) was 26 operations for less (no parts, no protection, lengths typed
one by one).

### New features proposed (for the owner, after v1 unless he says otherwise)

| # | Feature | Why | Learnt from |
|---|---|---|---|
| N1 | **Reuse**: a harness or a branch saved to the library with its parts, lengths and protections, dropped into another machine; Quick start matches it | most machines repeat the same branches (lamp, sensor) | SKYCAD *design by systems*, Capital |
| N2 | **Tidy layout**: one click straightens the trunk and spreads the branches evenly, keeping the topology - **built to try** (`studio-tidy.js`, *Tidy* in the tool bar; cut lengths and the topology unchanged, one undo step) | after many drops by hand the drawing gets uneven | Zuken formboard |
| N3 | **Clip rule**: *Add clips every 300 mm* on the selected bundles, and a check for clip spacing | shops have fixing rules per machine | Capital design rules |
| N4 | **Bend radius check**: a bundle's minimum bend radius from its diameter against the bends drawn and the 3D route later | conduit and thick bundles crack when bent too tight | EPLAN Harness proD 3D |
| N5 | **Strip and crimp data** per terminal in the connector tables and the cut list (strip length, crimp height) | the shop needs them at the cutting machine | Capital, Komax data |
| N6 | **Cutting-machine export** (cut list CSV with strip lengths, terminals, markers) from the sheet | removes typing at the cutting machine | Capital, Zuken |
| N7 | **Compare with a revision** on the drawing: what changed since rev A drawn in colour | review before a new release | Capital change view |
| N8 | **Variants** (Q-H10): wires and parts with an option expression shown and filtered by configuration | one drawing for several machine options | Capital, EPLAN |
| N9 | **Weight and cost** per harness from the library (parts' weight and price, copper) | quoting and the vehicle's weight budget | Capital |
| N10 | **Command box** ("/") with every Studio action, as on the schematic | keyboard users, the action table is already one list | dcad schematic (CR-30) |

## 12. S9…S11 (owner 2026-12-25: marked wires, where a signal branches, the overview; "Ok, duyệt")

| Slice | File | What |
|---|---|---|
| S9 Marked wires | `studio-mark.js` | the chosen wires on the drawing (first as thick lines with the rest pale; since §13 thin lines from pin to pin); from the list, a table row, a part, the schematic, the overview; an A3 sheet with their table; not stored (D-H52) |
| S10 Where a signal branches | `studio-branch.js` | *Branch at…* on a part and on a wire of the schematic: another point of the signal or a splice before a cavity, each with its effect first; the schematic is drawn again (D-H53) |
| S11 Overview | `studio-overview.js` | the first row of the list (O): cabinet → what leaves it → harness → places and parts → next harness; find with the way and the cavities; prints on A3; takes the place of the round overview of S6 (D-H54) |

Releases (S7) are switched off (`RELEASES` in `studio-changes.js`): versions come after v1. The figure of 15 operations in §11
counted them and is to be measured again.

### The agent's runs (2026-12-25)

Every choice of every branch point of the demo machine, and every choice again after each of them (2 360 changes): the net of
every pin unchanged, no run broken, no cavity with two pieces, each undone exactly. Found on the way:

| # | Found | Done |
|---|---|---|
| 1 | *Now also carries the current* was said of a wire that carried less | worked out from where the signal is fed |
| 2 | A run through one connector twice was read as broken | the piece's pin is compared, not only its side |
| 3 | A wire moved out of the cabinet lost its harness without a word | it takes the gland the signal goes through, and the choice says so |
| 4 | Two wires on E1's pin: its housing has single wire seals | an error, and *Splice before it*; the menu says so before |
| 5 | *work light* found only F1; GP1 showed one of its two harnesses | a list to choose from; a way per harness |

## 13. After the owner's look (2026-12-25): dragging, lines from pin to pin, the harness manager

| The owner said | What was wrong | Now |
|---|---|---|
| dragging a branch longer or shorter was gone | slice 1 had left it to Alt when it added turning; and a breakout could not be taken by the pointer at all, its dot lay over it | a drag of a part, a breakout or a bundle makes the branch longer or shorter in any direction; Shift turns, Alt moves one breakout (D-H57) |
| the highlight should be thin lines, green, from exactly which pin to which pin, into the tables | S9 drew the way along the bundles and made the rest pale | `studio-mark.js` again: right-angled lines row to row, round the tables, colours to choose, small tables for parts with none (D-H55) |
| the left panel was too simple, and the harnesses crowded the top | tabs were the only place of a harness | S12 `studio-nav.js`: Harnesses / Parts / Wires; the tabs are gone (D-H56) |

### The agent's runs (2026-12-25)

| # | Run | Result |
|---|---|---|
| 1 | Drag: an end longer (148 → 369 on the drawing), shorter, another way; a breakout with what hangs on it; a breakout alone; a bundle; a turn | each one undo step; typed lengths and cut lengths unchanged |
| 2 | 120 random shapes of W1, W2, W3 with every wire marked (1 000 lines) | every line ends in its two rows, none runs through a table, no table lies on another; 2 pieces of line on top of another in crowded shapes |
| 3 | W3 merged into W2, W1 into W2 (both on GP1), W3 deleted, E1 dropped on W2, a rename, a tag in use | every wire kept its path after merging, the 5 wires of W3 free after deleting and W3 proposed again, each undone exactly; the tag in use refused |

Not in the mockup: merging does not offer to take out the inline connector between the two (AS-11); it stays as a service break.
A drawing with every wire marked takes about 0.07 s to draw: enough here, to be measured in the product (Q-H07).

## 14. Work on the harness itself (owner 2026-12-25; built to try, D-H58, D-H59)

| Slice | File | What | An add-on adds |
|---|---|---|---|
| S13 Right panel | `studio-props.js` | tabs: a part *Parts / Wires / More*, the harness *To do / Info / Materials*; what is missing on top | a section with `inTab(tab, f)` |
| S14 Tools | `studio-tools.js` | a tray on the drawing: cut, inline connector, bend, measure, four protections, clip, grommet; drag or pick and click, with a preview (mm from both ends, wires, the part that leaves in its new colour) | an entry of `TOOLS` |
| S15 Windows | `studio-cards.js` | connector face, stud with its rings, cut through a bundle, cable, splice / gland, clip, cut, measure; placed where it hides least of the harness; a bar beside what is selected | an entry of `CARDS` |

One place for each thing: the lists of protections and the inline connector left the *Parts* list, select / draw / turn / delete left the
tool bar. A double click on a bundle opens it now; a corner is the *Bend* tool.

The agent's runs: cut at 320 mm (320 + 180, 9 wires, both harnesses routed, ends of every wire unchanged), service break, conduit, clip, bend,
measure, a miss, rings for all of one size, wire 17 to 2.5 mm² (two terminals said not to fit), every window of every part of W1, W2, W3;
undo exact; the runs of §13 again. Found: a tool's click also opened a window; the window covered the place of the cut; a breakout at the
cabinet could have lost its tag to the new harness.

Not in the mockup: the numbering of cavities is drawn in plain rows, the library has to give the real face of each housing (Q for G2);
tools on a touch screen.

## 15. After the owner's second look (2026-12-25; D-H60, D-H61)

Tables carry nothing to work the page with; everything of a table is in the Properties window of its connector (*Cavities*, *Wires*,
*Table on the drawing*; an add-on adds a tab to `CARD_TABS`). A click selects, a double click or *Properties* opens - everywhere.

S16 `studio-inplace.js`: splices in the bundle, the ends of protections, labels - one drag for all three, along the harness, with the mm
from both ends. The step bar became one *Next* button; hints are one short line.

Looked at as someone who builds harnesses, and left out on purpose until the owner asks: the order of assembly (what is threaded before a
connector goes on), the turn of a connector on its branch, copying or mirroring a branch. Already designed and not in the mockup: strip
lengths and service loops, the continuity table, the order of rings on a stud.

The agent's runs: SP1 slid past the breakout, E1's conduit end dragged to 150 mm, a label slid, cut and merged with its harness, the 61
branch choices of the demo machine, the runs of §13 and §14 again; undo exact. Found: the drawing wrote an empty entry into the project
(mended); the handle of a protection's end stood beside its place (a style of the left panel had its name; mended).

## 16. What is put on the harness (2026-12-25; D-H69, HR-162…HR-164)

The owner put conduit on every bundle in one step and had to take it off bundle by bundle, and could not hide it. Looked at again,
the same was true of clips, grommets and labels: they were a property of a bundle, not things.

S17 `studio-select.js`: many selected at once, *Show*, the rows *On the bundles* of the harness list, the settings of a protection
and of a clip. Clips now lie on a bundle at a number of mm, as D-H65 says (`S.things`); before, a clip cut its bundle in two.

| Was | Is |
|---|---|
| 13 tools without a name | 7 with a name; *Cut*, *Protect*, *Attach* open their choices beside the tray |
| two bars, 10 buttons, two of them the same as *Next* | one bar: *Next*, Show, Lengths, Tidy, Fit, Print |
| the name of the conduit over the length in short bundles | one line on the other side of the bundle: *NW 17 Ø12.9 · 2* |
| *n / n bundles protected* in *To do* | gone: no fault |

An add-on adds an entry to `SHOW`, a family to `FAMS`.

The agent's runs with pointer events on W1: whole harness on and off (1 step each), on and off by click, a drag over the trunk, row and
Del (0 conduits, 11 bundles), eye (project unchanged, the sheet has all 11), the 110 pairs of Shift + click, window, size 29 and start
100 mm, three clips (no bundle cut), one slid to another bundle, two changed to grommets, a label's words and place, a cut through
a covered bundle, a bundle removed (nothing left of it), undo to the start; the runs of §13 to §15 again.

## 17. Cabinets: glands on the harness (2026-12-25; D-H64, CB-05, CB-06)

S18 `studio-glands.js`. The schematic of the demo machine draws no gland and its wires name none. Quick start meets *A30 wall*, one
harness for each group of parts that hang together outside. *Attach ▸ Gland* puts one in the wall, or one more way in anywhere; its
settings (size, ticks, mm inside) are the same in the right panel and in its window, which draws the nut with what goes through.

The agent's runs: a gland at the wall (1 step, topology unchanged), a second one on M1's branch (wire 9 moves to it), ticks both ways,
ticked wires stay when lengths change, 450 mm inside adds 450 mm to the cut length, size PG9 in the BOM, each taken off and all at
once (40 of 40 wires still in a harness), merge and delete of the harness, no gland on the schematic; undo exact; the runs of §13 to §16
again. The 12 branch choices of wires 4, 9, 17, 21 work.

Not in the mockup: a harness that passes through a cabinet (in by one gland, out by another), glands of the maker's catalogue, more than
one cabinet (the demo machine has one).

## 18. The sheet and the shop's tables (2026-12-25; D-H71, D-H72, HR-165…HR-167)

S19 `studio-sheet.js`: paper per harness, plot frame, title block (`title-blocks.js` is made from `library/titleblocks/dcad`, so the
mockup shows the real ones), on the page and in print. The schematic's pages take the same project fields. S20 `studio-shop.js`: cut
list, continuity test, markers, one window for the prints; an add-on adds an entry to `PRINTS`. The overview and the marked wires print
on the same frame.

The agent's runs: rows against the wires of all four harnesses (40 wires; the nets counted a second way), CSV columns, every paper size
with the harness inside its area and no text over a border, prints change nothing in the project, the sheet stands still for a small
move; a real PDF of the machine: 16 pages, A3 and A2 for the drawings, A4 for the tables. The runs of §13 to §17 again. Found and mended:
every page came out as Letter; the two poles of the battery had one name; the lines of the marked wires were hidden by the new frame.

Not in the mockup: strip lengths are made up (they come from the terminal's data), the system test across harnesses, printing on paper,
choosing another plot frame than dcad's.

**Tables on the sheet, wire sizes** (D-H73, D-H75, D-H76, HR-168, HR-169): `SHEET_TABLES` and the *Table* tools in `studio-sheet.js`; *Show* ▸ *Wire
sizes in*. The agent's runs: 264 sheets (every choice of the four tables on A4 to A1, and tables put at random places): nothing on another,
nothing outside, no table lost; insert, drag, columns, Del, another paper, undo exact, with pointer events; AWG in every list, window
and print of W2. Mended on the way: a table with no room was put on another one; `WH 16` in a list did not say which unit.

**Wires by reel** (D-H79, 2026-12-26): `wireGroups` in `studio-parts.js` serves the bill of materials and the cut list. The agent's runs: in W1, W2, W3
the rows add up to the cut lengths, the headings of both are the same, a type changed and undone; the runs of §13 to §18 again.

**Tables at the rings** (D-H80, 2026-12-26): `colsOf`, `tableOn`, `setTable` in `studio-tables.js`. The agent's runs: W1 has six tables of rings, each switch
with pointer events, undo exact, no table on another and no dashed line through one, 15 sheets (A4 to A0) with no table on the harness; the runs of §13 to §18.

## 19. The menus (2026-12-26; D-H81)

S21 `studio-menu.js`: `COMMANDS` is the one table; `TOOLS`, `SHOW` and `PRINTS` come into their menu by themselves, an add-on's too. The agent's runs: 73
commands, each opened from its menu in nine situations (nothing, a connector, a stud, a bundle selected; a cabinet; the overview; work in
hand; parts missing; one harness): 466 runs, no error, each possible in at least one; keys, search, sliding from menu to menu; the runs of §13 to §18.
Found and mended: printing a harness's drawing from the overview page failed.

**Each harness's own look** (D-H82): S22 `studio-look.js`; read through `hid` / `colOn`, changed through `setShown` / `setCol`, pages of the window in
`SETTINGS`. The agent's runs: W2 without lengths and conduit leaves W1 as it was, prints alike, columns, one table off, paper, the same for all and
a new harness, each undone exactly; every command and the runs of §13 to §18 again.

**Commands and layout apart** (D-H84): `studio-layout.js` is lists only; `studio-menu.js` has the commands and draws every surface. The agent's runs: with
the layout alone changed, *Tidy* went from Home to View, the bar, the tray, the small bar, a context menu, the order of the menus and a key changed,
and an add-on's command came into Output; every command again, and the runs of §13 to §18.

**One thing at a time** (D-H85): S23 `studio-delete.js`, the table `DELETE`. The agent's runs: each kind of thing deleted with what else changed measured
(bundles, lengths, routed wires, cut lengths, protection, clips, parts, tables), one step, undone exactly; a part off and on again gives the same
harness; a service break in and out gives the same wires. Mended on the way: a click on a corner lost the selection.

## 20. A machine as it is built (2026-12-26; D-H87…D-H91)

*Start again ▾* has a second machine, the telehandler of [reference-machine.md](../reference-machine.md) (`m2-telehandler.js`; `studio.html?machine=telehandler`). It has no drawn schematic pages: a line for each wire. What it asked for:

- **S24 `studio-direct.js`** - terminals without a housing: tails (TP-06c), one window, what an end lands on. `ringEnds` gives one entry for each of them.
- **S25 `studio-arrange.js`** - the layout (TP-11) for *Generate*, *Add all*, *Tidy*; several sheets (HD-11); what is asked many times while the page is drawn is worked out once (`withMemo`): the three harnesses of the telehandler are made in 1.5 s, they took 12 s.
- **S26 `studio-wires.js`** - wires as things (CN-15), finding, one length for many bundles, lengths that say what is not known (RT-03), millimetres where the drawing is not to scale (HD-12), letters too small.

The agent's runs: both machines, each harness on one to four sheets, 21 cases: nothing on anything else, nothing outside its sheet; 41 lines of marked wires, none through a table or a tail; the older runs of S1 to S23 again. A branch
dragged by hand onto another end lies on it until it is moved or tidied. Not drawn yet: the rows *Still to be drawn* of features.md.
