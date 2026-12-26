# HADR-0008 - The Harness Studio, its Properties window, and what an add-on adds

**Status:** Accepted at G2, 2026-12-25 (D-H68); proposed 2026-12-25 by the agent. Follows HADR-0007 (module, Sdk view), ADR 0016 (modules), CR-25 / D-109
(one Properties dialog), and the owner's D-H48, D-H56, D-H58, D-H60, D-H61.

## Context

The owner wants to work on the harness itself: tools dropped on it, a double click that opens the thing, and an app that is easy to
extend. The mockup did this with lists anyone can add to (`TOOLS`, `CARDS`, `CARD_TABS`, `EXT`). Two questions remain for the product:

- **Which lists are promises to others?** What is in the Sdk cannot be changed freely later. Every list of the mockup made public
  would bind dcad to a page that is still young.
- **The Properties window.** dcad has one Properties dialog, in the shell, over the property contributions (D-109): it blocks the page and
  writes with OK. The Studio's window stays open beside the harness, draws the thing and writes at once. A second kind of
  Properties window owned by the harness would break D-109: two places for the same fields.

## Decision

1. **A tool is a class of its own**, `IHarnessTool` in the Sdk: id, name, picture, key, what it takes (a place on a bundle, a place or a
   breakout, a part), `Preview` (what to draw where the pointer is, from Engine's plan) and `Use` (commands to run, one undo step, or a
   window to open). dcad's own tools are made the same way; the tray is the list.
2. **One Properties window, the shell's, in two ways of standing.** The harness gives its things (a connector, a stud, a bundle, a splice, a
   cable, an item) as `IPropertySectionContribution`s with pages (`PropertyContent.Pages`), as every module. The shell gains *in
   place*: the window does not block, follows the selection, and each edit runs at once as one step. A contribution says which way it
   wants; the schematic keeps OK / Apply. The right column shows the same contributions. So there is one list of fields, and an
   add-on adds a tab as it does today.
3. **Three more things an add-on may add:** a picture by kind of part (`IPartPicture`: a terminal kind, a thing on the harness, LB-07), a
   column of the connector tables (`IConnectorTableColumn`), a check (`IDrcRule`, as today). What only a check or the
   next step needs comes from `HarnessNeeds`.
4. **Inside the module, not in the Sdk:** Quick start's ways of finding harnesses, the layout of a generated drawing, how a part is placed.
   They are lists too, so opening one later is moving an interface, not a change of the page; it is done when an add-on asks.
5. **The page works out nothing.** Tools, windows and lists read Engine (`HarnessRoutes`, `HarnessNeeds`, `Placing`) and run Core commands;
   the preview and the command read the same plan, so what is shown is what is done.

6. **Each of these interfaces is made with the first thing of dcad's own that uses it** (D-H98): the column with the tables at the ends (H2b), the tool with the first tool (H2c), the picture with the
   faces of connectors (H3a), the report with the first table (H8a). The test add-on gets one more thing each time.
7. **What an add-on or a check reads is `HarnessView`**, never the types of the Engine (D-H98).

## Consequences

- A small change in the shell (MC-53a) with its own CR in `docs/ui/decisions.md`; the schematic may use *in place* later, or never.
- A test add-on (HR-124) adds one of each: a tool, a tab, a picture, a column, a check.
- The mockup's files name the pieces: `studio-tools.js`, `studio-cards.js`, `studio-props.js`, `studio-inplace.js`.

## Alternatives considered

| Alternative | Why not |
|---|---|
| A window of the harness's own | Two Properties for the same fields; an add-on would have to add its tab twice (D-109) |
| Keep the blocking dialog in the Studio | The owner works on the harness while the window is open: a click on the next connector shows that one |
| Every list of the mockup in the Sdk | Each is a promise; most have no second user yet |
| No Sdk tools, add-ons only read | The owner asked for easy add-ons (D-H58) |

## References

ADR 0013, ADR 0016; D-109, D-110 (`docs/ui/decisions.md`); D-H48…D-H62; HR-124, HR-151, HR-152; [architecture.md](../2-design/architecture.md).
