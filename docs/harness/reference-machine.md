# Harness - the reference machine

A machine as it is built, to try the design against ([README](README.md)): the owner has no drawings that could serve ("Không có tài liệu thực nào chuẩn cả. Hãy tự tìm 1 sơ đồ
điện máy móc off highway nào đó phổ biến và làm", D-H87). The demo machine of the mockups shows every case on two pages; this one shows what size does.

## The machine and its sources

SkyTrak 6000M, a rough-terrain telehandler of 6 000 lb, 24 V, relays and no controller. Its three harnesses are printed in full: from which point to which point, circuit number, cut length.

| Source | What was taken |
|---|---|
| [TM 10-3930-660-24-2, WP 0325 00](https://constructionforklifts.tpub.com/TM-10-3930-660-24-2/), US Army | the wire lists of the frame, cab and joystick harness, their drawings, the schematic |
| [TM 10-3930-660-24P](https://www.skytrak.com/Content/files/SkyTrakManuals/PartsManualTM-10-3930-660.pdf), figures 71 to 75; "Approved for public release; distribution is unlimited" | the parts of each harness, to check the lists against |
| Service manual 31200796 of the later SkyTrak 6036 to 10054, on the maker's own site | nothing was copied: read to see what a machine with an engine controller has that this one has not |

The cover of the first manual could not be read where it was found; the parts manual of the same machine carries the release statement above. Points, circuit numbers and lengths are the
manual's; the words are ours. Not in the manual and not made up: colours (all black in our data), the size of three studs. Ours: a letter behind a circuit number that is on several wires
(`2A`, `2B`), because a wire number of dcad is one wire's own.

## Its size

| Harness | Wires | Ends (not counting splices) | in a housing | without one | Splices | With a printed length |
|---|---|---|---|---|---|---|
| W1 frame, 6602745 | 77 | 112 | 51 in 3 connectors | 61 | 13 | 35 |
| W2 cab, 6602765 | 154 | 225 | 61 in 6 connectors | 164 | 16 | 96 |
| W3 joystick, 6602583 | 13 | 19 | 8 in 1 connector | 11 | 2 | 13 |
| **The machine** | **244** | **356** | **120** | **236** | **31** | 144 |

Two wire ends of three have no housing: rings on studs, push-ons on tabs, one-way connectors, forks under screws. The largest connector has 37 pins, another has letters (A to X without I, O, Q);
14 wires meet in one splice; seven rings stand on one ground bar. Counted against the parts list of the frame harness: 26 one-way connectors in our data and in the list, 7 rings of 1/4 inch in
both, 3 multi-way connectors in both.

**The maker's own list contradicts itself in five places**: wire 50 is 70 inches at one end and 60 at the other; wire 19 119.5 and 118.5; the wire on J1-18 has number 9 on one row, 4 on the other;
the low oil pressure wire ends on J1-13 or on a splice; the fuel gauge has a pin 9 of four. A list typed twice does that; dcad has the wire once (D-H04).

## What it showed, and what became of it

Tried in the mockup, *Generate all* on the machine as it is, then after the changes of 2026-12-26:

| | Before | After | Decision |
|---|---|---|---|
| Harnesses found | the maker's three, but 2 wires in none (the ground bolts of the tail lights) | the three, every wire in one | D-H91 |
| Ends without a housing that ask for a terminal | 29 of 61 in W1, every stud taken for M8 | all 61, 6 of them "size not known" | D-H88 |
| Letters of W1 (53 ends) on A3 / A2 / A1 | 0.5 / 0.8 / 1.2 mm | 0.9 / 1.5 / 2.3 mm; four sheets of A3: 2.3 mm | D-H91 |
| Letters of W2 (78 ends) on A3 / A2 / A1 | 0.4 / 0.6 / 0.9 mm | 0.7 / 1.2 / 1.9 mm; connector tables on their own page, A1: 2.0 mm | D-H91 |
| Things on each other | parts of *Add all* and *Tidy* | none, in 21 cases of paper and sheets | D-H91 |
| Lengths to type | 151, one by one | 147; many at once with one number | D-H90 |

The maker prints W1 on two pages and W2 on four, cut where the trunk goes on: so does dcad.

## What the later machines of the maker add

Each is in the design; where to look:

| Found there | Here |
|---|---|
| Engine controller with a 60-way connector, bulkhead connectors between harnesses | connectors area; HADR-0001 |
| Two wires crimped into one relay terminal, from relay to relay | CN-07; D-H88 for terminals without a housing |
| Four diodes and a fuse holder in the wires of the harness | a component built into the harness, CN-14 (D-H92) |
| Relays and fuses in a block with a bus bar | slots, cabinets area |
| CAN pair and its terminating connector; a small extension harness for a sensor | cables area CA-11; a harness like any other |
| Tails for equipment that may be fitted later | an inline connector with one side wired |
| Circuit number with a letter for each piece (`27A`, `27B`), black and coloured wires of 10 to 20 AWG | wire numbers by signal exist (`WireNumbering`); D-H76 |

## How it is used

- **Mockup:** `ui/studio.html?machine=telehandler`, or *Start again*. Data: `ui/m2-telehandler.js`, with the maker's cut length of each wire.
- **Steps:** a step that touches whole harnesses is tried on it as well as on the demo machine; the trial of milestone 1 is its frame harness (A-11 in [acceptance.md](acceptance.md)).
- **Later:** `samples/telehandler.dcad`, made when the first harness goes to paper. A company's own machine takes its place as soon as there is one.
