# Harness - the register of functions

Every function the Harness Studio has, where it stands in the menus and every other way to it (D-H81; owner 2026-12-26: "ghi rõ các chức
năng trong doc để sau này khỏi bị mất"). It is the first thing read before the Studio is changed and the last thing checked after.

## Rules

1. **One function, one home.** Every function is in one of six menus - Home, Insert, Harness, Wiring, View, Output, named as the tabs of
   the Schematic. The tray, the bar, the small bar beside a selection and the right button hold only short cuts to what is in a menu. A
   setting that has no meaning outside its thing (a cavity, a row of a table) is in that thing's window; its row says so with `-`.
2. **Seen without a menu: only what is used all the time.** Tray: Select, Bundle, Cut, Bend, Measure, Protect, Attach, Table. Bar: next
   step, Tables, Lengths, Tidy, Fit, Print.
3. **Nothing leaves this list by itself.** A change that takes a function out, or moves its home, is put to the owner first and gets a
   decision; then the row changes. A function is not "folded into" another one without that.
4. **A function does not know where it stands** (D-H84). Its place in the menus, the bar, the tray, the small bar, the right button and its key are
   in one file, [ui/studio-layout.js](ui/studio-layout.js), by the command's name. To move or show it elsewhere, only that file is changed.
5. **Checked:** `node docs/harness/ui/check-features.mjs` says what was lost, what is not named here, what is in no menu or in two, and what moved. The
   columns *Menu* and *Also stands in* are written from the layout with `--accept`, after the owner has agreed to a move. It runs before a
   change is shown to the owner and before every commit of the Studio.
6. **In dcad** each row becomes a command (`ICommandContribution`) with its place in the ribbon, and a test that carries its id; the step of
   [plan.md](plan.md) that builds it is done when the test is there. An architecture test compares the ids with this file.

*What was lost before this file:* the button *Tables* in the bar (there from S2) was folded into *Show* with D-H69 and was missed at once;
it is back (D-H80). The button that switches the lines of marked wires went the same way: it is in View and on H.

## Home

| Id | Function | Menu | Other ways, in words | Since | Commands and windows | Also stands in |
|---|---|---|---|---|---|---|
| F-01 | Undo and redo, exact, every change | Home ▸ Undo | Ctrl+Z, Ctrl+Y, title bar, *Undo* in the message | S1 | `cmd:undo` `cmd:redo` `act:undo` | key |
| F-02 | Select a part, a bundle, a protection, a clip; more with Shift; a window with Shift + drag | Home ▸ Select | V, tray | D-H69 | `cmd:select` | tray, key |
| F-03 | Select every bundle | Home ▸ Select | Ctrl+A, right click on the page | D-H69 | `cmd:selectAll` | right, key |
| F-04 | Select all of one kind (every conduit, every clip) | Home ▸ Select | its row at the left, small bar, right click | D-H69 | `cmd:selectSame` `cmd:selectKind` `act:kindSel` | small, right |
| F-05 | Properties of what is selected: the window beside it | Home ▸ Change | double click, small bar, right click, right panel | D-H56, D-H60 | `cmd:properties` `act:cardOpen` `act:cardSeg` `act:cardClose` | small, right |
| F-06 | Delete, or take off, one or many: **only the thing itself goes**, a point between two bundles joins them, a part leaves its bundle; where it cannot be, it says why | Home ▸ Change | Del, small bar, right click; double click on a corner | D-H69, D-H85 | `cmd:delete` `act:selOff` `act:cardDel` | small, right, key |
| F-07 | Turn a branch by 15° | Home ▸ Layout | R, Shift+R, small bar; Shift + drag | S2 | `cmd:turnLeft` `cmd:turnRight` | small, right, key |
| F-08 | A corner on a bundle, only on the drawing; taken out again | Home ▸ Layout | tray *Bend*, right click, window of the bundle | S2 | `cmd:bendHere` `tool:bend` `cmd:straighten` `act:cardBend` | tray, small, right |
| F-09 | Move a branch, make it longer or shorter on the drawing (the length in mm stays) | Home ▸ Select | drag; Shift turns it, Alt moves the breakout alone | S2 | `cmd:select` | tray, key |
| F-10 | Tidy the whole drawing | Home ▸ Layout | bar, right click on the page | S11 | `cmd:tidy` | bar, right |

## Insert

| Id | Function | Menu | Other ways, in words | Since | Commands and windows | Also stands in |
|---|---|---|---|---|---|---|
| F-11 | Draw a bundle | Insert ▸ Harness | B, tray | S1 | `cmd:bundle` | tray, key |
| F-12 | Cut the harness: an inline connector, the far side a harness of its own or a service break; choose the place and the side that leaves | Insert ▸ Harness | C, tray, small bar and right click of a bundle | S3, D-H58 | `cmd:cutHere` `tool:cut` `tool:inline` `window:cut` `act:cardCut` `act:cardMode` `act:cardSwap` `act:cardDoCut` | tray, small, right, key |
| F-13 | Glands: at the wall or anywhere; which wires go through, mm inside | Insert ▸ Harness | tray *Attach* | D-H64 | `tool:gland` `window:gland` `act:glandHere` `act:glandTick` | - |
| F-14 | Protection: conduit, braid, shrink, tape; on one bundle, several, the bare ones or the whole harness; size, where it starts and stops | Insert ▸ Protection | tray *Protect*, small bar, right click, window of the bundle | D-H65, D-H69 | `cmd:protection` `tool:conduit` `tool:sleeve` `tool:shrink` `tool:tape` `window:bundle` `act:coverRest` `act:cardProt` | tray, small, right |
| F-15 | Clips, grommets, labels: place in mm, words of a label, another kind instead | Insert ▸ On the bundles | tray *Attach*, window | D-H65, D-H69 | `tool:clip` `tool:grommet` `tool:label` `window:thing` | tray |
| F-16 | Take all of one kind off | - its row at the left, the choices of its tool | left panel, tray | D-H69 | `act:kindOff` | - |
| F-17 | Tables on the sheet: bill of materials, wire list, continuity test, notes; dragged, in 1 to 4 columns, taken off | Insert ▸ Tables on the sheet | I, tray *Table*, small bar, right click on the table | D-H73, D-H75 | `cmd:sheetMore` `cmd:sheetLess` `cmd:sheetAuto` `table:bom` `table:wires` `table:test` `table:notes` `act:tabAuto` `act:tabCols` `act:tabOff` | tray, small, right, key |

## Harness

| Id | Function | Menu | Other ways, in words | Since | Commands and windows | Also stands in |
|---|---|---|---|---|---|---|
| F-18 | Whole harnesses made from the schematic, all or one by one | Harness ▸ New | the list at the left | S1, D-H48 | `cmd:genAll` `act:genAll` `act:gen` `act:genShow` | - |
| F-19 | A new, empty harness | Harness ▸ New | *+* at the left | S1 | `cmd:newHarness` `act:newHarness` | - |
| F-20 | Open a harness; its parts, cables and what is on it, in one list; parts and wires in no harness | Harness ▸ The whole machine | PageUp, PageDown | D-H56 | `cmd:nextHarness` `cmd:prevHarness` `act:tab` `act:navTab` `act:navFold` `act:navItem` `act:navCable` `act:navFree` `act:fold` | key |
| F-21 | Rename, colour, merge, delete a harness | Harness ▸ This harness | F2, *⋮* and right click of its row | D-H56 | `cmd:rename` `cmd:colour` `cmd:merge` `cmd:deleteHarness` `act:navMenu` | right, key |
| F-22 | Put parts on it: the wired ones at once, or one by one | Harness ▸ Its parts | drag from *Parts*, *+* on the row | S1 | `cmd:addWired` `act:addAllWired` `act:addOne` | - |
| F-23 | Move a connector to another harness; take a part off | Harness ▸ Its parts | small bar, right click, drag to its row | D-H56 | `cmd:moveTo` `act:moveEnd` `act:removeItem` | right |
| F-24 | Two harnesses that meet: an inline connector between them | - offered in *To do* where it is needed | right panel | S3 | `act:inlineBetween` | - |
| F-25 | Choose housing, terminals, seals, plugs: picture of the housing, one cavity or all alike; only what fits is offered | - the window of the connector | chart in the right panel | S2, D-H59 | `window:connector` `act:cardTab` `act:cardPin` `act:cardCav` `act:cardFlip` `act:cardHousing` `act:cardPart` `act:cardScope` `act:pickGroup` `act:ptab` | - |
| F-26 | Terminals without a housing: rings, push-ons, forks, one-way connectors, at a stud, a tab, a screw; what the end lands on, when nobody said it | - the window of the end | right panel; its tails on the drawing | S2, D-H59, D-H88 | `window:ring` `act:cardWire` | - |
| F-27 | Fill in where only one part fits; choose again what no longer fits | Harness ▸ Its parts | A, *To do*, window of the connector | S2 | `cmd:autoFill` `cmd:rechoose` `act:autoFill` `act:rechoose` | key |
| F-28 | What is left to do, and the next step | Harness ▸ Its parts | *Next* in the bar | D-H66 | `cmd:todo` | - |
| F-29 | Name, part number, title block fields of the harness | Output ▸ Sheet | *Info* in the right panel | S1, D-H71 | `cmd:titleBlock` `act:hField` | - |
| F-30 | Overview of the machine; find a part, a connector, a wire end to end | Harness ▸ The whole machine | O, first row at the left | D-H54 | `cmd:overview` `act:overview` `act:ovPick` `act:ovOpen` `act:ovMark` `act:ovFindClear` | key |
| F-31 | The schematic over the page; show a part, a harness or a wire on it | Harness ▸ The whole machine | title bar, preview at the right, right click | S1 | `cmd:schematic` `act:openSchematic` `act:closeOverlay` | right |
| F-32 | Assign parts to a harness from the schematic | - on the schematic page | click the devices there | S8 | `act:ovAdd` `act:ovClear` | - |
| F-33 | What a change on the schematic did to each harness (in the mockup; in dcad with versions, D-H100) | - offered on the harness it touched | - | S7 | `act:seen` | - |
| F-34 | Release a harness (switched off until versions are designed) | - off, D-H52 | - | S7, D-H52 | `act:release` | - |
| F-52 | **Settings of a harness**, one window: name and colour; what its drawing shows; which parts have a table, and its columns; paper, tables on the sheet, title block; the same for every harness | Harness ▸ This harness | *Settings* in the right panel, right click and *⋮* of its row | D-H82 | `cmd:settings` `window:harness` `act:settings` `act:lookColour` `act:lookParts` `act:lookAll` | right |

## Wiring

| Id | Function | Menu | Other ways, in words | Since | Commands and windows | Also stands in |
|---|---|---|---|---|---|---|
| F-35 | Type the lengths, one after the other on the drawing | Wiring ▸ Lengths | L, *Next* in the bar, small bar, double click on a length | S1 | `cmd:lengthOf` `cmd:lengths` `act:lengths` `act:segLen` | small, right, key |
| F-36 | Every length in one table; paste a column | Wiring ▸ Lengths | Shift+L, bar | S4 | `cmd:lenTable` `act:lenTable` | bar, key |
| F-37 | A distance taken on the machine between two parts, shared over the bundles between them | Wiring ▸ Lengths | M, tray | S4 | `tool:measure` `window:measure` `act:cardMeasure` `act:measure` `act:forgetMeas` | tray, key |
| F-38 | Wires: size, colour, type, for one or for many in one step; the schematic follows. The window of one: both its ends, strip and allowance, loop, how its cut length is made up | Wiring ▸ Wires | small bar, right panel, right click, double click in the list; window of its connector or cable | D-H60, D-H79, D-H89 | `cmd:wireSize` `cmd:wireColour` `cmd:wireType` `act:wireCol` `window:wire` `act:wireOpen` `window:point` `window:cable` | small, right |
| F-39 | Where a shared signal branches; a splice put in or taken out | Wiring ▸ Branches | window of the part, right panel, schematic | D-H57 | `cmd:branch` `act:branchAt` `act:spliceHere` `act:dropSplice` | right |
| F-40 | Marked wires: a line from pin to pin, green or a colour each | Wiring ▸ Lines of marked wires | the eye in *Wires* at the left, small bar, window, right click | D-H52, D-H55 | `cmd:wireLine` `act:wireMark` `cmd:markPart` `cmd:markHarness` `cmd:markEach` `cmd:markClear` `act:markWire` `act:markPart` `act:markOne` `act:markAll` `act:markEach` `act:markClear` `act:none` | small, right |
| F-41 | The way of the wires that are selected along the bundles | - a click on a wire | left and right panel | S1 | `act:navWire` `act:hiWire` | - |
| F-53 | Select wires: a click on one wherever it is seen - its row in the list or in a table, its tail at an end -, more with Shift and Ctrl, all like it, all that were found | Wiring ▸ Wires | the list *Wires*, a table, a tail; Ctrl+A | D-H89 | `cmd:wireAll` `cmd:wireSame` `act:wireAll` `act:wireSame` | small, right |
| F-54 | Find wires by what they are: number, colour, size (`1.5`, `16awg`, `>2.5`), signal, part, *no terminal*, *length open*, *no path*; typed, or by the chips under the box | Wiring ▸ Wires | W, the box over the list | D-H89 | `cmd:wireFind` `act:findChip` | key |
| F-55 | Terminals of the wires that are selected, those alike in one step | Wiring ▸ Wires | small bar, right panel, right click | D-H89 | `cmd:wireTerm` | small, right |
| F-56 | One length for many bundles; the lengths of the draft taken as they are | - the panel of the bundles that are selected | right panel | D-H90 | `act:lenRight` | - |

## View

| Id | Function | Menu | Other ways, in words | Since | Commands and windows | Also stands in |
|---|---|---|---|---|---|---|
| F-42 | Fit: the harness, again: the whole sheet | View ▸ Zoom | F, bar, right click on the page; wheel, drag | S1, D-H71 | `cmd:fit` | bar, right, key |
| F-43 | Tables beside connectors, studs and ground points: all, or one; back to its place | View ▸ Shown on the drawing | T, *Tables* in the bar; *Table* in the small bar, at the row on the left, right click; window ▸ *Table on the drawing* | S2, D-H60, D-H80 | `show:tables` `cmd:tableOf` `act:tableOf` `act:cardTableHome` | bar, small, right, key |
| F-44 | Columns of those tables, for each harness | View ▸ Shown on the drawing | window ▸ *Table on the drawing* | S2 | `cmd:columns` | small, right |
| F-45 | Show or hide: lines of marked wires, lengths, diameters, protection, clips, labels, tags of the cables, the sheet; everything, only the harness. **Each harness has its own**, printed as shown | View ▸ Shown on the drawing | S, H; eye at the left for one kind; the menu and the prints window say how many are hidden | D-H69, D-H82 | `cmd:hideKind` `act:lookShow` `show:marks` `show:len` `show:info` `show:prot` `show:fix` `show:label` `show:cable` `show:paper` `cmd:showAll` `cmd:showNone` `act:kindEye` | small, right, key |
| F-46 | Wire sizes in mm² or AWG | View ▸ Wire sizes | - | D-H76 | `cmd:mm2` `cmd:awg` | - |

## Output

| Id | Function | Menu | Other ways, in words | Since | Commands and windows | Also stands in |
|---|---|---|---|---|---|---|
| F-47 | Paper of the harness, A4 to A0, with the height of its letters | Output ▸ Sheet | the prints window; offered in *To do* when the letters are too small | D-H71 | `cmd:paper` `act:paperMenu` `act:paperUp` | - |
| F-57 | A harness on several sheets of its paper, cut between the rows of its trunk, each with the title block; the connector tables on their own page | Output ▸ Sheet | offered in *To do* when the letters are too small | D-H91 | `cmd:sheets` `act:moreSheets` `act:tablesApart` | - |
| F-48 | Prints: drawing, cut list (by type, size and colour), continuity test, markers; each as CSV | Output ▸ Print and export | P, bar, right click on the harness | D-H72, D-H79 | `print:drawing` `print:cut` `print:test` `print:markers` `act:openSheet` `act:printTab` `act:printCsv` `act:printSheet` | bar, right, key |
| F-49 | Print all of a harness | Output ▸ Print and export | the prints window | D-H72 | `cmd:printAll` `act:printAll` | - |
| F-50 | Print the overview, print the marked wires | Output ▸ Print and export | their pages | D-H54, D-H55 | `cmd:printOverview` `cmd:printMarked` `act:ovPrint` `act:markSheet` | - |

## Still to be drawn

Requirements that had no screen (D-H93). The place is where the function will stand; it is drawn in the mockup and shown to the owner before its step is coded, and its row moves up then.

| Id | Function | Menu | Other ways, in words | Since | Commands and windows | Also stands in |
|---|---|---|---|---|---|---|
| F-58 | Cables: a new one from a part, wires put in and taken out; its window with the cores, their wires, its length | - to be drawn: Wiring ▸ Cables | - | D-H93 | - | - |
| F-59 | The shield at each end of a cable: on a stud, in a cavity, free | - to be drawn: Wiring ▸ Cables | - | D-H93 | - | - |
| F-60 | Wires twisted together, a note on them | - to be drawn: Wiring ▸ Cables | - | D-H93 | - | - |
| F-61 | The slots of a fuse box on its face: plug in, move, swap, free | - to be drawn: Harness ▸ Its parts | - | D-H93 | - | - |
| F-62 | A spare wire from an empty cavity to a dead end | - to be drawn: Wiring ▸ Wires | - | D-H93 | - | - |
| F-63 | A bridge between cavities that are picked | - to be drawn: Wiring ▸ Branches | - | D-H93 | - | - |
| F-64 | A housing chosen where none is known to mate, and remembered for that part | - to be drawn: Harness ▸ Its parts | - | D-H93 | - | - |
| F-65 | A component built into the harness: put in a bundle, slid, taken out | - to be drawn: Insert ▸ On the bundles | - | D-H93 | - | - |
| F-66 | The page *Tables*: any table of the harnesses, filtered, filled in for many rows | - to be drawn: Harness ▸ The whole machine | - | D-H93 | - | - |

## Only in the mockup

| Id | Function | Menu | Other ways, in words | Since | Commands and windows | Also stands in |
|---|---|---|---|---|---|---|
| F-51 | Stand-ins: an edit on the schematic, start again | - not in dcad | title bar | S7 | `act:schEditMenu` `act:scenarioMenu` | - |
