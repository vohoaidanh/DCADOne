# Harness open questions

| Id | Question | Holds up | Raised |
|---|---|---|---|
| Q-H03 | Company part codes: one internal code for several interchangeable maker parts (relay of maker A or B = one company code); how they are kept and edited. For the whole project, not the harness only | the bill of materials (`3-areas/outputs.md`); a project-wide CR | 2026-12-23 |
| Q-H07 | Performance numbers (HR-123, architecture §6): 3 000 wires / 10 harnesses, an edit shown in ≤ 100 ms, a drawing in ≤ 1 s, assignment ≤ 20 ms, routes of a harness ≤ 30 ms | G1, H10 | 2026-12-23 |
| Q-H08 | Project defaults chosen by the agent (RT-08): end allowance 50 mm (the project setting in the code says 30 mm today), length step 5 mm, bundle factor 1.25, draft segment 500 mm, spare wire 300 mm; from D-H61: a splice 100 mm off the breakout, a protection 30 mm short of a connector or ring, a label takes a connector's name within 250 mm | H5 | 2026-12-23 |
| Q-H09 | Smaller choices in the areas, each with its reason there: cable and harness tags from one pool of `W` tags (CA-02); cable pieces tagged `W11.1` / `W11.2` (HADR-0001 §5); the inline mark on the page of end A (SS-03); the second-wire answers *Splice / Two wires in this cavity / Cancel* replacing *Allow / Cancel* (SS-04); spare wires on the connector's node (CN-06); cut list CSV with `;` (OU-01) | G3 | 2026-12-23 |


Answered: Q-H01 (scope, vision-scope §4), Q-H02 (D-H04), Q-H04 (D-H23), Q-H05 (D-H25), Q-H06 (D-H68), Q-H10 (D-H67).
