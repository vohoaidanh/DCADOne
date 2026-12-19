# ADR 0017 — Drawing presentation model

- Status: Accepted for wire routing and `Ext` on wire drawings and labels (CORE-A1, CORE-A2, 2026-11-04). The other
  CORE-A, C and D items of [core-changes.md](../ui/core-changes.md) join this record when the step that builds them is
  reached.

## Context
A wire drawing stores its vertices, so moving a symbol leaves a slanted last leg, and every wire has to be drawn by
hand. dcad wants wires like QElectroTech's: a path computed from the two pins, that follows when parts move and can be
reshaped. Wire drawings and labels also have no `Ext`, against ADR 0013. No version has been released, so there are no
user files to keep ([CR-04](../ui/decisions.md#4-change-requests)).

## Decision
- **Two kinds of drawing (WR-03).** `WireGraphic.Routing` is `Auto` or `Manual`. An Auto drawing stores no vertices (a
  document invariant, `GRAPHIC_AUTO_HAS_VERTICES`): its path is computed whenever it is drawn, so a path that can be
  computed is never stored. A Manual drawing stores the user's profile.
- **The router is in the Canvas** (`Dcad.Canvas.Routing.WireRouter`), a pure function of the two ends and their
  directions, shared by the screen and the PDF. Its rules are in
  [routing.md](../ui/schematic/items/routing.md). Connectivity stays in pins (ADR 0001): a path never connects anything.
- **The file says as little as it can.** `vertices` present means Manual, absent means Auto. `routing` is written only
  for the one case that leaves unsaid: `"manual"` with no vertices. The format stays at version 1 and needs no migrator.
- **`Ext` on `WireGraphic` and `SignalLabel`** (CORE-A2), written only when not empty. `TextNote`, `CavityAssignment` and
  `SheetTemplate` get theirs with the steps that need them.

- **Amended 2026-12-19 (CR-47).** The path of an Auto wire depends on the page, not on its two ends alone: after routing,
  `WireSpreader` moves inner runs off other wires. Still a pure function of the document, computed when drawn and never stored.

## Consequences
- A file that stores no vertices draws by the router, so a drawing written before this may run differently from before.
  CR-04 accepts that. The bundled sample is such a file, and is meant to look routed.
- Every drawing tool has to say which kind it makes. The validator refuses vertices on an Auto drawing, so a tool that
  forgets is caught at once rather than leaving a path that silently stops following.
- The path is not in the document, so anything reading a wire's geometry reads the scene (`WireRenderItem.Points`), not
  `WireGraphic.Vertices`.
