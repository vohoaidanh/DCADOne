> **Spec area of [docs/ui](../../README.md)** · Workspace: Schematic · Plan step: **U3.8** ([PLAN.md](../../PLAN.md)) · Item status is tracked in [PLAN.md](../../PLAN.md); old IDs (LY-, WS-, PN-, CMD-) are mapped in [README.md §5](../../README.md#5-id-scheme-and-old-ids).

# 10 — Cross-references and navigation

Current state (M5): the Engine computes device and off-sheet cross-references; the scene draws
`sheet.zone` texts beyond off-sheet arrows and under multi-sheet device symbols (M5-T11).

---

### XR-01 Cross-reference format
**Behaviour.** A project setting (PR-03): `2.3B` (sheet.column+row, default), `/2.3` (EPLAN style
page.column), `2/3B`. The format applies to every cross-reference text.
**Layer.** Canvas (formatter). **Core.** none (settings in Ext or with the PR-02 ADR).
**Tests.** Formatter tests. **Check.** Switch the format; all texts change.

### XR-02 Off-sheet arrow symbol
**Behaviour.** An off-sheet end is drawn as an arrow flag (5 × 3 mm) pointing out of the page, with the target
text after it and, optionally, the signal name inside the flag.
**Ref.** E (interruption point with cross-reference). **Layer.** Canvas. **Core.** none.
**Check.** Snapshot of both ends of a cross-sheet wire.

### XR-03 Device cross-reference text
**Behaviour.** For a device shown on several pages, each symbol lists the other locations under the tag (exists;
restyled per VS). Relay coil/contact: the contact image (SY-16).
**Layer.** Canvas. **Core.** none.

### XR-04 Unresolved cross-references
**Behaviour.** An off-sheet end whose other end is not drawn anywhere shows `?` in red and a tooltip "Wire 1009
is not drawn on any other page".
**Layer.** Canvas. **Core.** none.

### XR-05 Jump to target
**Behaviour.** Double-click (or Ctrl+click) on a cross-reference text opens the target page, centres the
target symbol/arrow and selects it. Alt+Left returns to the previous position (navigation history).
**Ref.** both. **Layer.** App. **Core.** none.
**Check.** Double-click the `2.3B` text on page 1.

### XR-06 Navigation history
**Behaviour.** Back/Forward (Alt+Left/Alt+Right, mouse buttons 4/5) through pages and views visited by jumps,
navigator double-clicks and DRC clicks.
**Layer.** App. **Core.** none.

### XR-07 "Show all locations" for a device
**Behaviour.** Context menu on a symbol or a navigator entry: a list of every symbol of the device with its page
and zone; click to jump.
**Layer.** App. **Core.** none.

### XR-08 Cross-references update live
**Behaviour.** After moving a symbol to another zone or renumbering pages, every affected text updates
immediately (derived, cached per snapshot).
**Layer.** Canvas. **Core.** none. **Tests.** Scene rebuild after a move changes the text.
