# H2a - The harnesses are found

| | |
|---|---|
| **You can then** | The Harness workspace lists the harnesses of the machine: *Generate all*, their parts and wires, each wire with its cut length |
| **Status** | Not started |
| **Accepted** | - |
| **Needs** | [H1a](H1a.md), [H0c](H0c.md), [P5](P5.md) |
| **Changes** | MC-20, MC-29 (draft), MC-40, MC-41, MC-41b, MC-53 (workspace, left panel), MC-53b |
| **Read** | AS-00 AS-01 AS-12 TP-02 RT-01 RT-05 |
| **Functions** | F-18 F-19 F-20 F-31 |
| **Not in it** | The drawing (H2b). |

## Built in this order

- [ ] Engine first, no screen: the harness of each wire, paths, lengths, bundles, Quick start on the demo machine
- [ ] the module: workspace, commands, layout
- [ ] the left panel: harnesses, parts, wires

## Requirements it finishes, and the test of each

| Requirement | Shown by |
|---|---|
| HR-01 | make, rename, delete, undo; deleted: its wires unassigned |
| HR-02 | a harness with none gains a topology and loses it |
| HR-61 | TP-02 |
| HR-63 | RT-01, both cases |
| HR-130 | the demo machine: 3 harnesses and the box wiring; AS-12: the reference machine and `machine-24v`, no wire left, one undo step |
| HR-171 | every command in one tab (architecture test over the layout) |
| HR-172 | a test layout moves a command to another tab, bar and key; no code changes |
| HR-12 | the cases of derived-data §3, one test each |

## The owner tries

1. Open the demo machine ▸ Harness ▸ *Generate all*, then the telehandler: are these the harnesses you would make?
2. Open each in the list: its parts and its wires are the right ones.
3. Look through the menus: is each function where you look for it?
4. Undo until nothing is left.

## What happened

-
