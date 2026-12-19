> **Spec area of [docs/ui](../../README.md)** · Workspace: Schematic · Plan step: **U3.4** ([PLAN.md](../../PLAN.md)) · Written for WR-01, closes gap G10. Code: `Dcad.Canvas.Routing.WireRouter`. Decision: [ADR 0017](../../../adr/0017-drawing-presentation-model.md).

# Routing an automatic wire

How the path of an Auto wire is computed from its two ends, and then kept apart from the other wires of the page (CR-47). The owner reviews this page with the test sheet
`samples/output/routing-sheet.png` (`DCAD_EXPORT_SAMPLES=1`), which draws all 16 direction pairs at four positions.

## Terms

| Term | Meaning |
|---|---|
| End | A pin or an off-sheet arrow: a position and a direction a wire leaves it by. A pin's direction is its `Outward`, turned with its symbol. An arrow is left against the way it points. |
| Stub | The first or last run, straight out of an end: at least 2.5 mm, one step of the pin grid. |
| Segment | One straight run between two points of a path. |
| Bend | A point where a path turns 90°. A path has 0 to 4. |
| Middle line | The inner segment of a Z or a U. |
| Profile | The shape of a Manual wire: its stored vertices (WR-04). |

## Rules

A path is found by trying candidates in a fixed order, keeping the valid one with the fewest bends, then the shortest,
then the first tried. So the result depends only on the ends, and the screen and the PDF match.

**Valid** means: every segment is horizontal or vertical; it leaves the first end along its direction and arrives at the
second against that end's direction, each for at least a stub; it never goes straight back on itself; and no two segments
that are not neighbours touch.

**Candidates, between the two stub ends:**

1. Nothing, if the stub ends are on one line.
2. The centred Z: across at the middle, on the grid. Tried along the axis the first end leaves by, then the other.
3. The L: one corner, either way round. It also serves as a Z hugging an end.
4. Around: across or along one grid step beyond the further of the two stubs, on either side.

Trying the centred Z before the others is what makes a Z symmetric when several are equally short.

**Two exceptions come before and after the candidates:**

- *Facing on one line:* two ends looking at each other take the straight line, however close, with no stubs to respect.
- *Too close for stubs:* when nothing is valid, such as two facing pins one grid step apart on both axes, whose stubs
  would cross, the path takes one bend on the grid rather than a knot, and may arrive from the side. Two ends on the same
  point give a line of no length. Neither is an error.

**Numbers (G10).** Stub 2.5 mm. The middle line is the mean of the two stub ends, rounded to the 2.5 mm grid, a tie going
up or right. "Around" clears the further stub by 2.5 mm. Ends on the grid give a path on the grid, because the stub, the
middle line and the clearance are all multiples of the grid step. The grid here is the pin grid, whatever the page's
display grid is set to.

## The 16 direction pairs

With the second end 25 mm right of and 15 mm above the first. Columns: how the wire leaves the second end. Each cell gives
the bends and the path from the first end at (0, 0). The other three positions are on the test sheet.

| Leaves first by | Left | Right | Up | Down |
|---|---|---|---|---|
| **Left** | 2: (−2.5, 0) (−2.5, 15) | 4: (−2.5, 0) (−2.5, 7.5) (27.5, 7.5) (27.5, 15) | 3: (−2.5, 0) (−2.5, 17.5) (25, 17.5) | 3: (−2.5, 0) (−2.5, 7.5) (25, 7.5) |
| **Right** | 2: (12.5, 0) (12.5, 15) | 2: (27.5, 0) (27.5, 15) | 3: (15, 0) (15, 17.5) (25, 17.5) | 1: (25, 0) |
| **Up** | 1: (0, 15) | 3: (0, 10) (27.5, 10) (27.5, 15) | 2: (0, 17.5) (25, 17.5) | 2: (0, 7.5) (25, 7.5) |
| **Down** | 3: (0, −2.5) (12.5, −2.5) (12.5, 15) | 3: (0, −2.5) (27.5, −2.5) (27.5, 15) | 4: (0, −2.5) (12.5, −2.5) (12.5, 17.5) (25, 17.5) | 2: (0, −2.5) (25, −2.5) |

## Examples

Facing, with an offset, the usual case (*Right*, *Left*): a symmetric Z.

```
A───────┐
        │
        └───────B
```

Both out the same way (*Right*, *Right*): a U past the further stub.

```
A───────────────┐
                │
        B───────┘
```

Leaving at a right angle, where one bend will do (*Right*, *Down*, the second end above the first):

```
                B
                │
A───────────────┘
```

Back to back on one line (*Right*, *Left*, the second end behind the first): around.

```
┌─B     A───────┐
│               │
└───────────────┘
```

## Wires keep apart (CR-47)

The router looks at one wire. After it, `Dcad.Canvas.Routing.WireSpreader` looks at the page: an automatic wire that lies on
another moves beside it.

**What moves.** The inner runs of an Auto path, each across itself. The ends, the stubs and the number of bends stay, and the
moved path is valid by the rules above. A Manual wire never moves, and the others keep clear of it; a slanted run of one
keeps nothing away. A straight wire and an L have no inner run: they stay, and the others give way to them.

**Who moves.** The wires are taken in the order they were made. Straight, L and Manual wires count as there from the start;
each other one looks at the wires before it, so a new wire gives way to the old ones. Two more passes look at every wire, for
what an earlier wire could not know. An old wire can therefore still move by a step when a new one leaves it no choice.

**When.** The path runs on top of another wire, or has a corner on another wire's run, which reads as a joint. Two wires of one
pin may share its stub.

**Where to.** Up to 15 mm to either side, by 2.5 mm; one inner run first, two together when one is not enough. For wires that
share a pin, also right beside the stub, however far. Of these places the wire takes the one, in this order,

1. through the fewest symbols (their edges and pin tips count),
2. on other wires for the shortest length,
3. with the fewest crossings,
4. nearest to the path of the router.

With nothing better it stays. A wire always starts from the router's path, so it never wanders off step by step.

**What is left on each other.** Wires of one pin that all arrive as an L: lamps in a column to one ground point draw one trunk
with branches, and are one net. And a wire that runs straight through the symbols of its own row (WR-05).

**Numbers.** A page of 500 wires takes under 50 ms. The preview of a move and of a wire over a pin runs the same rules, so nothing
jumps on release. Off per project: Settings ▸ Drawing ▸ *Keep automatic wires apart* (`DrawingSettings.KeepWiresApart`).

## When an end of a Manual wire moves

The first or last segment stretches, the point next to the moved end stays on that segment's line through it, and the
inner segments stay where they were (`ManualProfile.Follow`). An inner segment may flip over: the shape is still there.

**The shape can no longer be kept** (G10) when the first or last segment would run the other way, an end having moved
past the inner segment; or when the path would stop being horizontal and vertical, or would go straight back on itself; or when an end is
reconnected to a pin facing another way (WR-11). A
straight Manual wire with no vertices stays straight only while its ends stay on one line. The wire then goes back to Auto
and the Output line says so. WR-04 first proposed inserting a bend to keep the wire Manual; this is simpler, and the
wire can be reshaped again.

## Not here

The router does not know about symbols, so a path can cross a symbol's body or another wire; avoiding bodies is WR-05 (P5).
A crossing never connects anything (ADR 0001). A signal name keeps its place on the page: when the wire it names is routed
another way, after a move or beside a new wire, the name is moved by hand.
