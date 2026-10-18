# ADR 0008 — Data grid control

- Status: Accepted, to be confirmed in M5-T5 (2026-10-18)

## Context (verified 2026-10-18)
- `Avalonia.Controls.DataGrid` 12.1.2 is MIT but **deprecated (bug fixes only)**.
- `Avalonia.Controls.TreeDataGrid` requires a commercial **Avalonia Accelerate** license since 11.2.
- **ProDataGrid** 12.1.0.6 (MIT, by the Dock.Avalonia author) is a maintained, performance-focused
  grid derived from Avalonia DataGrid.

## Decision
Use ProDataGrid behind a thin App-level adapter (column definitions, edit commit → command,
clipboard paste). Fallback: Avalonia DataGrid. TreeDataGrid is forbidden.

## Consequences
+ Maintained, MIT grid for device/wire/connector tables.
− Single-maintainer dependency; adapter limits the cost of switching.
