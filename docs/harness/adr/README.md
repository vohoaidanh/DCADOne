# Harness architecture decisions

`HADR-nnnn-short-title.md`, numbered in order. A harness decision is written here; a decision of the whole project stays in
[`docs/adr/`](../../adr/) and is referred to by link. A HADR that changes a project ADR says so in its first lines.

Each one: Status (Proposed / Accepted with the owner's words and date / Superseded) · Context · Decision · Consequences ·
Alternatives considered · References.

| Id | Title | Status |
|---|---|---|
| [HADR-0001](HADR-0001-inline-connector-splits-wires.md) | An inline connector splits wires and cables | Accepted 2026-12-25 |
| [HADR-0002](HADR-0002-one-number-per-run.md) | One wire number per run (changes the project's unique-number rule) | Accepted 2026-12-25 |
| [HADR-0003](HADR-0003-wire-ends-for-spare-wires.md) | Spare wires end on a wire end device | Accepted 2026-12-25 |
| [HADR-0004](HADR-0004-slots-and-plugged-devices.md) | Slots and plugged devices | Accepted 2026-12-25 |
| [HADR-0005](HADR-0005-harness-topology-optional.md) | A harness may have no topology; cabinet wiring is a harness | Accepted 2026-12-25 |
| [HADR-0006](HADR-0006-ring-terminals-on-studs.md) | Ring terminals are stacked on the stud's end | Superseded by HADR-0009, 2026-12-26 |
| [HADR-0007](HADR-0007-harness-module-and-sdk-view.md) | The harness is a module; derived data is the Engine's; add-ons read an Sdk view | Accepted 2026-12-25 |
| [HADR-0008](HADR-0008-harness-studio-and-what-add-ons-add.md) | The Harness Studio, its Properties window, and what an add-on adds | Accepted 2026-12-25 |
| [HADR-0009](HADR-0009-terminals-without-a-housing.md) | Terminals without a housing are one thing | Accepted 2026-12-26 (D-H88) |
