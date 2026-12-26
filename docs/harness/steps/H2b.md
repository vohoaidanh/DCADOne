# H2b - See the drawing

| | |
|---|---|
| **You can then** | Each harness stands on its sheet with title block, tables at the ends, lengths, diameters |
| **Status** | Not started |
| **Accepted** | - |
| **Needs** | [H2a](H2a.md) |
| **Changes** | MC-51 (topology, tables at the ends, plain sheet), MC-53 (drawing page), MC-56 (plot frames A1, A0) |
| **Read** | TP-01 TP-01a TP-06b TP-08 TP-09 RT-07a HD-01 HD-02 HD-04 HD-09 SS-10 |
| **Functions** | F-01 F-29 F-41 F-42 F-43 F-46 F-47 |
| **Not in it** | Changing the drawing (H2c), terminals and seals (H3a). |

## Built in this order

- [ ] painters, checked by pictures
- [ ] the page: zoom, the sheet with its title block, tables at the ends
- [ ] selection both ways with the schematic

## Requirements it finishes, and the test of each

| Requirement | Shown by |
|---|---|
| HR-62 | HD-02: 800 mm drawn 3 cm long reads 800 |
| HR-66 | RT-05, on the drawing |
| HR-85 | a wire picked on the drawing is picked on its page, and back |
| HR-129 | the owner |
| HR-149 | type 17: one row; click: its way lights up |
| HR-156 | the note is on every sheet |
| HR-165 | HD-01; A2 chosen, saved, opened |
| HR-169 | 2.5 mm² reads 14 AWG in list, table and window |
| HR-174 | studs, ground points and connectors have a table; one off, all off |

## The owner tries

1. Open each harness: the drawing, its tables, the title block are right.
2. Click a wire in the list: its way lights up; on the schematic it is picked too.
3. Choose A2, choose AWG, hide the tables, show one.
4. Does it look like a drawing your shop would accept?

## What happened

-
