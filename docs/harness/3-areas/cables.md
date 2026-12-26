# Area: cables

Layer 3 of the harness design ([README](../README.md)). Status: **approved at G3, 2026-12-25** (D-H78); changed 2026-12-26 (D-H93). Model: [domain-model.md](../2-design/domain-model.md) §9; [HADR-0001](../adr/HADR-0001-inline-connector-splits-wires.md) §5.

## Purpose

Multi-core cables in harnesses and alone (D-H24): cores that are wires of the project, shields, a cable through an inline
connector (D-H35), bought and shop-twisted pairs (D-H36), glands, cable tables.

## Requirements met

HR-14, HR-25, HR-40…HR-45.

## How EPLAN and Capital do it, and what dcad chooses

| | Capital | EPLAN | dcad |
|---|---|---|---|
| Cable | A multicore object with its conductors; shields as conductors | Cable definition lines over connections; cable part with conductors | `Cable` with a cable part; each core is a `Wire` (existing model) |
| Shield | A conductor of the multicore, terminated or not | Shield symbol and connection | The cable's core `SH`: on a pin or a stud, or free (D-H44) |
| Twisted pair | Twisted-pair object over wires | Twisted pair as cable definition | Bought: a cable. Twisted by the shop: a twist group, a note (D-H36) |

## Behaviour

*In the Harness Studio (S5):* a cable counts once in a bundle, by its outer diameter; its tag runs along its bundles; the
connector tables have a *Cable* column; the part's Properties show the cable, its cores, its length (its longest core) and its
shield; the BOM gives cables in metres; a cable with cores in two harnesses is an error (D-H32). Demo: W10, 3 × 0.5 mm² +
shield, Ø 5.8, from the wall connector X10 to the boom sensor B1.

**CA-01 Cable parts.** A cable part has cores (id, colour or number, size), outer diameter, shield, sheath strip length,
and its bought twisted pairs (library area). *LAPP ÖLFLEX 7G1.0: cores 1…6 numbered + GNYE, Ø 9.8 mm, no shield.*

**CA-02 New cable.** *New cable* asks tag and part. Tags come from one pool with the harnesses (`W…`), so a cable and a
harness never share a tag. *W10, ÖLFLEX 7G1.0.*

**CA-03 Wires into a cable.** Select wires (schematic or tables) ▸ *Put in cable ▸ W10*, or draw a cable mark across them on
the schematic ([schematic-side.md](schematic-side.md)). A table maps wire → core, proposed by colour (RD → the red core),
else by number order; a wire whose colour or size differs from its core is listed, and *Take the core's* sets it (D-H18:
one value). Cores with no wire are spare. One step.

**CA-04 Out of a cable.** *Take out of cable* frees the wires (their colour and size stay); deleting a cable does the same.

**CA-05 Shield.** The shield and drain wire is the cable's core `SH`, a wire like the others (D-H44): *grounded* = its end
on a pin, a cavity or a stud (it gets a terminal, may share a ring on GP1); *free* = its end on a wire end, cut back and taped.
Properties of a cable offers *Shield at end A / B: grounded at… / free* and makes or moves that end. *CAN cable: SH on GP1
with a ring at the ECU end, free at the sensor.*

**CA-06 Its harness.** By hand, or computed from its cores' ends (derived-data §4); its cores follow and cannot be set alone.
Ends in two harnesses with no connector between: an error whose fix is *Insert inline connector* ([assignment.md](assignment.md) AS-07).

**CA-07 Through an inline connector.** Inserting a connector on a cable's cores splits the cable: `W11` → `W11.1` (in W2) and
`W11.2` (in W3), same part; the dialog asks for the shield core: *through cavity 12* (split like the other cores) or
*ended* (each piece's `SH` grounded or free there). Removing the connector joins the cables when their parts are the
same, else it asks which part to keep.

**CA-08 A cable alone.** In a harness with no topology a cable has one length (may be empty) and a sheath strip length per
end. *W10 in A30-W: 4 m, sheath 80 mm both ends.*

**CA-09 A cable on a topology.** The sheath runs between two sheath end nodes: by default the node where all cores of that
side end; else the engineer picks one (*Sheath ends here*). Beyond it the cores run as wires to their own ends. *W10 from XT2
(entry A30) to a breakout near Y1/Y2: cores 1–3 to Y1, 4–6 to Y2, GNYE to GP3.* The cable counts once in bundles along its
sheath; its cores count beyond the sheath ends.

**CA-10 Glands.** A cable passing an entry node proposes the gland by its outer diameter (CB-06).

**CA-11 Pairs twisted by the shop.** `TWIST` (exists) puts wires in a twist group; tables print *twisted with 1024* on each
row; nothing else is asked (D-H36). Through an inline connector each piece stays in the group.

**CA-12 Tables.** Cable list (tag, part, harness, cores used / spare, length, from, to); core table (cable, core, colour,
wire, both ends); cable cut list (tag, part, length, sheath strip each end). Spare cores are listed as *spare* (outputs area).

## Screens

*Cable ▾* in the small bar of the wires that are selected: a new one from a part, or into W10. The window of a cable: its cut face with the cores in their colours, each with its wire; both ends as they are cut back, the
shield at each end to click: on a stud, in a cavity, free; its part, only those that fit offered; its length. The cable list and the cores in the page *Tables*. To be drawn in the mockup before H4 (D-H93).

## Data and commands

| Command | Core | Change |
|---|---|---|
| `NEWCABLE` | `AddCable` | MC-30 |
| `PUTINCABLE <cable>`, `TAKEOUTOFCABLE` | `PutInCable`, `TakeOutOfCable` | MC-30 |
| `SHIELDEND` | moves the `SH` core's end (`ReconnectWireEnd`, `AddSpareWire`-style wire end) | MC-14 |
| (insert / remove inline) | `InsertInlineConnector`, `RemoveInlineConnector` | MC-21 |

## Tests

| Item | Given | When | Then |
|---|---|---|---|
| CA-03 | 7 wires, colours matching the part except one | put in W10 | 7 cores mapped; one row offers *Take the core's*; one step |
| CA-06 | W10's cores end in W1 and W3 | (computed) | W10 *between harnesses*, fix offered |
| CA-05 | CAN cable, SH free at the sensor | (cut list) | the SH wire is listed with its length; at the sensor end a wire end `DE…` |
| CA-07 | CAN cable W11 through new X20, shield through 12 | insert | `W11.1`, `W11.2`; the SH core split on X20.M:12 / X20.F:12; numbers kept per run |
| CA-09 | W10 cores to Y1 and Y2 | sheath end at the breakout | the cable's path ends at the breakout; the cores' paths continue; bundle counts the cable once |
| CA-11 | 1023 and 1024 twisted | insert X20 on both | the four pieces keep the group; the cut list notes it |

## Open questions

None.
