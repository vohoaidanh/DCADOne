# ADR 0015 — ECU / vehicle-controller I/O and vehicle networks are core (v1)

- Status: Accepted (2026-10-18)

## Context
Automotive electrics are built around ECUs and programmable vehicle controllers (body controllers,
mobile-machine controllers comparable to PLCs) with typed I/O channels (high-side/low-side outputs,
PWM, analog/digital inputs, sensor supplies) and networks (CAN, CAN FD, LIN, automotive Ethernet).
Engineers work with ECU pinouts and I/O lists daily. This is not an "automation-only" topic.

## Decision
- `PinDef` gets an optional **I/O channel description** (kind, ratings, capabilities).
- Devices whose part is an `Ecu`/`Controller` can carry **I/O assignments** (pin → signal, configured
  mode, load reference) for configurable channels.
- **Vehicle networks** (`BusNetwork`: CAN/CAN FD/LIN/Ethernet, bitrate, members, terminations) are core
  entities, with basic network DRC.
- v1 deliverables: ECU pinout grid, I/O list view, Excel import/export of pinouts and I/O lists,
  load-vs-output DRC, CAN termination/stub checks.
- Industrial PLC racks and fieldbus engineering remain in the v2 automation pack.

## Consequences
+ Matches daily automotive work (pinout tables, I/O lists, CAN topology) in v1.
− More model surface in M1; mitigated by keeping all new fields optional.
