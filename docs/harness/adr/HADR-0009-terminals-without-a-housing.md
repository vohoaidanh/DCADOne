# HADR-0009 - Terminals without a housing are one thing

**Status:** Accepted with D-H88, 2026-12-26; changed by the owner's word only. Takes the place of [HADR-0006](HADR-0006-ring-terminals-on-studs.md), whose rules for rings stay as one case.

## Context

On the [reference machine](../reference-machine.md) 236 of 356 wire ends have no housing: rings on studs, push-ons on the tabs of switches and relays, one-way connectors on lamps, forks under
screws. The design had rings on studs (HADR-0006) and put every other such terminal in `Cavities`, as if it sat in a connector. So an end on a tab had no place on a harness's drawing (derived-data §7
knew connectors, splices, wire ends and rings), nobody asked for its terminal, and it was missing from the bill of materials with no word said. A device with tabs, like a stud, may take wires of
two harnesses.

## Decision

1. **A direct terminal** is a terminal at a wire's end with no housing round it: ring, fork, push-on, bullet or one-way connector, ferrule, bare end. The harness end of a port of kind `Stud`, `Blade`,
   `Terminal` or `Solder`, and of a ground point, holds a list `Direct` of them: id, pin, its wires, terminal part, node on its harness's drawing
   ([domain-model.md §6](../2-design/domain-model.md)). `Cavities` is for what is inside a housing, only.
2. On a stud the list has an order: first = against the stud. Several wires of one harness may share one direct terminal, decided per end (D-H30).
3. A wire that no direct terminal lists has one of its own, proposed and shown as proposed.
4. Its harness is its wires' harness. The device belongs to none (D-H29), so a relay's tabs may be wired by two harnesses.
5. **What it lands on** has a size: the thread of a stud, the width of a tab, the screw or clamp (`PortDef.ContactSize`; on the device while it has no part). Terminals are offered by that size and the
   wire's. Where nobody said the size, dcad says so and offers every size: it never takes one for granted.
6. Several ends of one device lie at one point of the drawing. Each wire is drawn as a tail with its terminal, its pin and its number; the columns of the tables stand on the tail (TP-06c).

## Consequences

- Rings, push-ons and ferrules have one set of commands, one window, one row in the bill of materials.
- `RingTerminal` was not in the code yet: nothing has to be moved.
- The limit of a stud stays (`PortDef.MaxTerminals`, was `MaxRings`).

## Alternatives considered

| Alternative | Why not |
|---|---|
| A push-on is a one-cavity connector | Forty more "connectors" to assign, house and chart; the shop crimps a terminal, no more |
| Keep rings, give `Cavities` a node | Two ways for one thing; wires of two harnesses on one relay could not be told apart |

## References

D-H16, D-H29, D-H30, D-H88; HR-56, HR-57, HR-175; HADR-0006.
