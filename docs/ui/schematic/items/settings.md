> **Spec area of [docs/ui](../../README.md)** · Workspace: Schematic · Plan step: **U3.9** ([PLAN.md](../../PLAN.md)) · Item status is tracked in [PLAN.md](../../PLAN.md); old IDs (LY-, WS-, PN-, CMD-) are mapped in [README.md §5](../../README.md#5-id-scheme-and-old-ids).

# 14 — Settings dialog (Edit ▸ Settings…)

Current state (M5): a Settings dialog with one "General" page (autosave minutes, undo limit), built from
`ISettingsPage` contributions. Every page below is a built-in `ISettingsPage`; values are stored in
`AppSettings` (user-local) unless marked *project* (then they belong to Project properties, PR-03).

---

### ST-01 General
Autosave interval, undo limit (exist), language (moved here from the View menu, applies at restart), check
for a crashed session at start (on/off).

### ST-02 Appearance
Theme (light/dark/system), UI font size (90–150 %), icon size (small/large), toolbar visibility.

### ST-03 Canvas
Paper colour, outside colour, selection colour, hover colour, smooth zoom on/off, full-screen crosshair
on/off, prompt hint near cursor on/off (CMD-08), level-of-detail thresholds (advanced).

### ST-04 Grid and snap
Show grid, grid style (dots/lines), default snap step for new pages (*project* default in PR-03),
object-snap kinds (pin, endpoint, segment) on/off, snap radius (px), key for free move (Alt).

### ST-05 Drawing defaults
Tag display (`K1` / `-K1`), show pin numbers, show wire numbers, show wire colours, text heights for
tag/pin/wire number (*project* override in PR-03), cross-reference format (*project*, XR-01).

### ST-06 Wire tool
Continuous mode on/off, return to Select after a wire, routing obstacle avoidance on/off (WR-05),
place-to-connect on/off (WR-21), second-wire default answer (Allow/Splice/Ask).

### ST-07 Placement
Repeat placement (SY-20) on/off, open device properties after placing on/off, default rotation.

### ST-08 Keyboard (later)
Shortcut table and rebinding (CMD-07).

### ST-09 Settings mechanics
**Behaviour.** Changes apply immediately where possible (theme, colours, grid); otherwise a note "applies at
restart / to new pages". *Reset this page* and *Reset all* restore defaults. Settings load tolerates missing or
unknown keys (old/new versions).
**Layer.** App. **Core.** none. **Tests.** Settings round-trip and defaults; each page view model.
