# Area: checks

Layer 3 of the harness design ([README](../README.md)). Status: **draft 2026-12-23, split in two 2026-12-25 (D-H66); waits for G3.**

## Purpose

Say what stops a harness from being built, where the work is, with the way out beside it. **v1 has no list of harness warnings.** What is
missing or does not fit is `HarnessNeeds` (derived-data §12a) and shows in *Next*, *To do*, the list of harnesses and the Properties of the
thing. Judging a design is an add-on after v1; its first rules are kept below.

| In v1, as *needs* | After v1, as design rules of an add-on |
|---|---|
| HARN001…HARN004, HARN006…HARN008, HARN010; PHYS001…PHYS006, PHYS008, PHYS014 | HARN005, HARN009, HARN011; PHYS007, PHYS009…PHYS013, PHYS015 |

HARN012 is gone: a wire through a cabinet's wall is not asked about (D-H64).

## Requirements met

HR-91 (and HR-15 through the list of harnesses and the assignment's issues pane). HR-90 and HR-92 are the add-on's.

## How EPLAN and Capital do it, and what dcad chooses

Both run design-rule checks over the harness (missing terminals, incompatible parts, bundle and protection sizes, cross-harness
wires). dcad's checks run with the project's DRC panel (one list), each rule a class with its own tests, texts in the plugin's
resx made by `DrcText.Of` (F7), subjects as `EntityRef`s so a click reveals them.

## Rules

Severity: **E** error (the harness cannot be built as drawn), **W** warning (probably wrong), **I** notice.

| Id | Sev | Rule | Fix |
|---|---|---|---|
| HARN001 | W | Wire (or cable) in no harness | *Put in…*, *Assign end…* |
| HARN002 | E | Wire between two harnesses (no inline connector) | *Insert inline connector…* |
| HARN003 | E | Cable between two harnesses | *Insert inline connector…* (splits it) |
| HARN004 | E | Splice, flying-lead joint or ring with wires of two harnesses | *Put wire in…* |
| HARN005 | W | A wire's harness by hand differs from the harness of a housing at its end | *Use computed* |
| HARN006 | W | Connector end with no housing | *Auto-fill* (one choice) / choose |
| HARN007 | W | End not placed on its harness's topology | (opens *Not placed*) |
| HARN008 | W | Wire with no path, with the reason | depends on the reason |
| HARN009 | W | Forced route no longer a path | *Clear route* |
| HARN010 | I | Segment length still the draft's default (*to check*) | - |
| HARN011 | I | Wire drawn on no page (can be turned off per project, DE-04) | - |
| PHYS001 | W | Terminal's size range excludes the wire's size (or the sum of two wires) | *Auto-fill* / choose |
| PHYS002 | W | Seal's diameter range excludes the wire's outer diameter | *Auto-fill* / choose |
| PHYS003 | W | Cavity with a wire and no terminal | *Auto-fill* |
| PHYS004 | E | Terminal the housing's cavity does not accept | choose |
| PHYS005 | E | One cavity used by two pins | *Map cavities* |
| PHYS006 | E | Housing does not mate with the device's connector | choose |
| PHYS007 | E | More rings on a stud than it takes | *Share ring* |
| PHYS008 | E | Ring terminal's hole does not match the stud | choose |
| PHYS009 | W | Splice sleeve over its size or wire count | choose |
| PHYS010 | W | Cut length shorter than the strip lengths and allowances of its ends | - |
| PHYS011 | W | Protection too small for its bundle | *Resize* |
| PHYS012 | W | Gland's clamping range excludes what passes it | choose |
| PHYS013 | I | Empty cavity of a sealed housing with no cavity plug part in the housing | - |
| PHYS014 | E | Two wires in a sealed cavity: the seal takes one (D-H53) | *Splice before it* |
| PHYS015 | W | Splice that joins only two wires | *Take it out* |

The project's own rules still apply and are not repeated: ELEC005 (fuse rating against wire size), BUS001…BUS003 (CAN
terminations, CAN wires not twisted or in a cable pair), CONN001…CONN003, DATA001 (now per run, HADR-0002), DATA002.

## Behaviour

*In the Harness Studio:* each harness's checks are lines of its checklist, each with its fix in place: parts wired not placed
(*Add all*), lengths (*Type them*, the length table), routing, separate pieces, wires between harnesses (*Put … in …*, *Inline
connector between them*), parts to choose (*Auto-fill*, choice groups), parts that no longer fit (*Choose them again*), a wire no
part fits or a pin with no cavity (with *Show wire on the schematic*), a cable in two harnesses, protection; a step bar sums them.

*CK-01…CK-03 are the add-on's, after v1.*

**CK-01 One list.** The checks run with *Check* (`DRC`) and on demand from the harness's issues pane; the panel groups by
rule, errors first; results are stale after an edit, as today.

**CK-02 Reveal.** A click on an issue selects its subjects and shows them: on the topology when it is about a node, segment,
protection, path or end placement; else on the schematic page drawing them (`IUiHost.RevealSelection`).

**CK-03 Fix.** A rule's fix runs as one step and the issue goes away; a fix that needs a choice opens its dialog.

## Tests

One test class per rule: a case that raises it, a case that does not, and its fix where one exists. Example:

| Rule | Given | Then |
|---|---|---|
| HARN002 | A1.X2 housing in W2, Y1.X1 housing in W3, wire between | one E issue on the wire, fix *Insert inline connector* |
| PHYS007 | GP1 `MaxRings` 4, five rings | one E issue on GP1 |
| PHYS010 | cut 60 mm, strip 8 + 8, allowance 50 + 50 | one W issue on the wire |

## Open questions

None.
