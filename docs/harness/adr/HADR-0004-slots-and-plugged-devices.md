# HADR-0004 - Slots and plugged devices

**Status:** Accepted at G2, 2026-12-25 (D-H68); proposed 2026-12-23. From the owner's decision D-H23 ("Giá cầu chì -> như bạn đề xuất"); the model here is the
agent's.

## Context

A bought fuse box A20 takes 20 fuses. On the schematic each fuse is drawn in its own circuit (F3 in the headlamp circuit),
with its own part (a 15 A ATO fuse) and rating. On the harness the wires drawn to F3 really go to the box: to a pin of the
box's connector X1 (a box with connectors), or to the slot's own screw terminal (an open fuse holder). Moving F3 to another
slot must move its wires on the harness and change nothing on the schematic.

## Decision

1. A holder's part has **slots**: `SlotDef { Id, Pins, Accepts }`. `Pins` are pins of the holder's part in the order of the
   plugged device's pins (slot 3 = `S3.1`, `S3.2`); `Accepts` lists the product groups that fit (fuses, relays).
2. A device is **plugged into** a slot by `Device.PlugIn = { HolderId, SlotId }`; one device per slot (`SLOT_TAKEN`). It
   is done one at a time (*Plug into ▸ A20 ▸ slot 3*), for a run of fuses at once (F1…F12 into slots 1…12), or asked when a
   fuse is placed and the project has a holder with free slots.
3. **Nets**: the plugged device's pin `k` and the slot's pin `k` are one node (the net builder joins them, as it joins
   `Short` internal links). So the box's own links (a bus bar feeding slots 1…6) join the fuses' nets.
4. **Where a wire really ends** ([derived-data.md §6](../2-design/derived-data.md)): a wire drawn to F3:2 ends at the slot
   pin `S3.2`, and, if the box's part joins `S3.2` by a `Short` link to exactly one connector pin (`X1:5`), at that connector
   pin. The connector chart of A20.X1 lists the wire in cavity 5; the schematic keeps showing F3:2.
5. The fuse's symbol shows its slot and the real pin as texts (`A20/3`, `X1:5`) through the symbol's text fields
   (`TextField`), not by stored text.
6. The holder has a **slot overview**: slot, device, value, page, free (HR-34); it is also printed with the box.
7. A relay with its own socket (one to one) is not a slot: it is one device with two parts (D-H14).

## Consequences

- One new optional field on devices and one on parts; one new rule in the net builder; one Core function for the real end.
- The connector charts, assignment, paths and test tables read the real end; nothing reads `Wire.A` / `B` for the harness
  without passing through it (an architecture test names the one function).
- Changing a fuse's part (15 A → 20 A) keeps its slot; deleting a fuse frees its slot.

## Alternatives considered

| Alternative | Why not |
|---|---|
| Fuses as functions of the fuse box device | A fuse's part, rating and BOM row become values of the box; a fuse could not be replaced by another part; the schematic would show A20 everywhere |
| Wires drawn to the box's pins on the schematic | The circuit would no longer show the fuse where it protects; moving a fuse would mean redrawing |
| The fuse as a child of the box (`ParentId`) with pins mapped by name | `ParentId` means "put in a cabinet" (D-H11); a slot is a position with its own pins, not a container |

## References

D-H14, D-H23; HR-31…HR-34; [domain-model.md](../2-design/domain-model.md) §10.
