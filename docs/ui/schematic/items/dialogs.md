> **Spec area of [docs/ui](../../README.md)** · Workspace: Schematic · Plan step: **U3.9** ([PLAN.md](../../PLAN.md)) · Item status is tracked in [PLAN.md](../../PLAN.md); old IDs (LY-, WS-, PN-, CMD-) are mapped in [README.md §5](../../README.md#5-id-scheme-and-old-ids).

# 12 — Property dialogs

Dialogs complement the Properties panel: the panel is for quick inline edits of the selection, the dialogs are
for the full record of one item (EPLAN property dialogs, QElectroTech Ctrl+E). Every dialog commits as one
undoable transaction on OK; Cancel discards; Apply commits and stays open.

---

### DL-01 Device properties dialog
**Behaviour.** Tabs:
- *Device:* tag (rename runs `RenameDeviceTag`), description, location, parent, part (with *Change part…*
  using the part picker), variant expression (read-only until M10);
- *Connections:* every pin with its function, name, the wire(s) on it, the far end, CSA, colour; double-click a
  row = jump to the wire;
- *Symbols:* every symbol of the device (page, zone, variant) with *Go to*;
- *Harness:* harness connectors per port (tag, housing, harness, node) — editable later in M7;
- *I/O:* for ECUs, the IO assignments (read-only here; edited in the M6 I/O list);
- *Notes:* pin notes, free text.

**Ref.** E (device properties tabs), Q (element properties). **Layer.** App. **Core.** none.
**Check.** Open K1's dialog; rename it to K2; OK; undo.

### DL-02 New device dialog v2
**Behaviour.** The existing dialog plus a symbol preview of the chosen part and a "Place now" checkbox
(closes and starts placement).
**Layer.** App. **Core.** none.

### DL-03 Wire properties dialog
**Behaviour.** Number (+ lock), from/to (read-only, with *Go to*), CSA, colour (swatch drop-down), wire type
(part), signal name, marker text, twist/shield group, harness (read-only until M7), routing mode
(Auto/Manual + Reset), *Apply to net* (WR-20).
**Ref.** Q (conductor properties). **Layer.** App. **Core.** none (+ WR-03).

### DL-04 Page properties dialog
See PG-04.

### DL-05 Project properties dialog
See PR-02/PR-03.

### DL-06 Label and text properties
**Behaviour.** Signal name/text, height, alignment, rotation (TX-02).
**Layer.** App. **Core.** see TX-02.

### DL-07 Dialog conventions
**Behaviour.** All dialogs: Enter = OK, Esc = Cancel, remember size and position, validation errors shown
inline next to the field (red), OK disabled while invalid, localized (en/vi).
**Layer.** App. **Core.** none. **Tests.** A shared dialog base view model test.

### DL-08 Multi-selection dialog
**Behaviour.** Ctrl+E with several items of one kind selected opens the dialog in multi-edit mode: fields that
differ show "(varies)"; only edited fields are applied.
**Layer.** App. **Core.** none.
