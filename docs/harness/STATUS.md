# Harness - where we are

Made from the step sheets by `node docs/harness/check-docs.mjs --write`; change the sheet, not this file.

**0 accepted, 2 built and waiting for the owner, 0 being built, 32 to come.** Next: [P7](steps/P7.md) The app changes between Schematic and Harness.

## Milestone 1 - the first harness on paper

| Step | You can then | Status | Tasks | Requirements tested | Accepted |
|---|---|---|---|---|---|
| [P1](steps/P1.md) A device with no part says what wires land on | Properties of a device with no part has *Wires land on*: connector, stud, blade, solder | Built | 1 / 1 | - | - |
| [P3](steps/P3.md) The owner signs the Schematic (S9) | Nothing new: the finished schematic is looked at once, as a whole | Built | 1 / 1 | - | - |
| [P7](steps/P7.md) The app changes between Schematic and Harness | The button in the title bar changes the workspace: its tabs, its left panel, its keys. Harness is there and empty | Not started | 0 / 3 | 0 / 1 | - |
| [P4](steps/P4.md) One kit for both workspaces | Nothing new to see: the schematic works as before | Not started | 0 / 4 | - | - |
| [P5](steps/P5.md) The Properties window can stay open | Properties may stay beside the drawing and follow the selection; each edit is at once | Not started | 0 / 2 | - | - |
| [P8](steps/P8.md) Housings, terminals, seals and cables made in the app | A housing you have in your hand is in your library in a minute, by a form or from a list | Not started | 0 / 3 | 0 / 1 | - |
| [P6](steps/P6.md) The connector families of the shop | Housings, terminals, seals and plugs of the families the shop uses can be found and chosen | Not started | 0 / 2 | - | - |
| [H0a](steps/H0a.md) A harness and its topology in the file | Old projects open and save unchanged. Nothing new on the screen | Not started | 0 / 4 | 0 / 1 | - |
| [H0b](steps/H0b.md) Ends, wires, cables and the sheet in the file | As H0a | Not started | 0 / 4 | - | - |
| [H0c](steps/H0c.md) The rules that always hold | Deleting a cabinet or a harness says what it touches | Not started | 0 / 4 | 0 / 1 | - |
| [H1a](steps/H1a.md) One number for a wire through connectors | A wire keeps its number on both sides of an inline connector drawn on the schematic | Not started | 0 / 3 | 0 / 1 | - |
| [H2a](steps/H2a.md) The harnesses are found | The Harness workspace lists the harnesses of the machine: *Generate all*, their parts and wires, each wire with its cut length | Not started | 0 / 3 | 0 / 8 | - |
| [H2b](steps/H2b.md) See the drawing | Each harness stands on its sheet with title block, tables at the ends, lengths, diameters | Not started | 0 / 4 | 0 / 9 | - |
| [H2c](steps/H2c.md) Shape the drawing | Branches are moved, turned, bent, tidied; what a harness shows is set; each thing is deleted on its own | Not started | 0 / 3 | 0 / 6 | - |
| [H2f](steps/H2f.md) Lengths | Every bundle has its length: typed, pasted, measured, one number for many. A cut length says what it is made of and what is not known | Not started | 0 / 3 | 0 / 5 | - |
| [H3d](steps/H3d.md) Wires: pick, find, change many | A wire is picked where you see it; its size, colour, type are changed there, for one or for twenty | Not started | 0 / 3 | 0 / 3 | - |
| [H3a](steps/H3a.md) Connectors: housing, terminals, seals | Each connector is filled in from its picture; what fits is proposed | Not started | 0 / 3 | 0 / 7 | - |
| [H3e](steps/H3e.md) Ends without a housing | Rings, push-ons and forks are chosen, stacked, counted; each wire of such an end shows what it is | Not started | 0 / 3 | 0 / 3 | - |
| [H8a](steps/H8a.md) The first papers | A harness on paper: its drawing, on one sheet or several, its bill of materials and its cut list; as CSV and Excel too | Not started | 0 / 3 | 0 / 5 | - |

## Milestone 2 - the whole machine

| Step | You can then | Status | Tasks | Requirements tested | Accepted |
|---|---|---|---|---|---|
| [H1b](steps/H1b.md) Inline connector: put in, take out | A wire is split by a connector and joined again, in one step | Not started | 0 / 3 | 0 / 5 | - |
| [H2d](steps/H2d.md) What belongs to which harness | Parts are put on, moved to another harness; the schematic shows the harnesses in colour | Not started | 0 / 2 | 0 / 7 | - |
| [H2g](steps/H2g.md) Cut, split and merge a harness | A harness is cut anywhere to the millimetre, with an inline connector; two are made one | Not started | 0 / 3 | 0 / 3 | - |
| [P2](steps/P2.md) Cabinets on the schematic | A cabinet is put on a page and drawn as a frame; devices inside it belong to it; the Devices list shows them under it | Not started | 0 / 3 | 0 / 1 | - |
| [H2e](steps/H2e.md) Cabinets and glands | The wiring inside a box is a harness of its own; wires go in by glands or a wall connector | Not started | 0 / 3 | 0 / 4 | - |
| [H3b](steps/H3b.md) Splices, branches, built-in components | Where a shared signal branches is chosen; a diode lies in the bundle it is crimped into | Not started | 0 / 2 | 0 / 7 | - |
| [H3c](steps/H3c.md) Fuse boxes and spare wires | A fuse is plugged into a slot of its box; a spare wire has its dead end | Not started | 0 / 4 | 0 / 7 | - |
| [H4](steps/H4.md) Cables | A shielded cable runs as one through the harness, with its cores and its shield | Not started | 0 / 4 | 0 / 8 | - |
| [H5](steps/H5.md) Protection and what is on the bundles | Conduit, tape, clips, grommets and labels are put on, changed and taken off, one or all | Not started | 0 / 3 | 0 / 11 | - |

## Milestone 3 - the shop, companies and add-ons

| Step | You can then | Status | Tasks | Requirements tested | Accepted |
|---|---|---|---|---|---|
| [H8d](steps/H8d.md) All tables of the shop | Charts, continuity test, markers, splices, cables, slots; one page *Tables* where any of them is filtered and filled in | Not started | 0 / 2 | 0 / 5 | - |
| [H8b](steps/H8b.md) The sheet and the prints window | The sheet has the tables you want where you want them; *Print all* gives the shop its papers | Not started | 0 / 3 | 0 / 5 | - |
| [H8c](steps/H8c.md) Marked wires and the overview | Chosen wires are lines from pin to pin; the machine is seen from its box outwards | Not started | 0 / 2 | 0 / 4 | - |
| [H9c](steps/H9c.md) A company's library | What your company decides once - units, values, columns of the cut list - is in its library, on every machine | Not started | 0 / 2 | 0 / 2 | - |
| [H9a](steps/H9a.md) Add-ons from a folder | An add-on is put in a folder and is there at the next start | Not started | 0 / 2 | 0 / 2 | - |
| [H9b](steps/H9b.md) The whole, measured and signed | The trial machine from schematic to prints; a vehicle-sized project stays quick | Not started | 0 / 3 | 0 / 3 | - |
