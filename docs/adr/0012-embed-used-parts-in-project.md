# ADR 0012 — Embed used parts in the project

- Status: Accepted (2026-10-18)

## Context
A project sent to a colleague or customer must open without their having the same libraries,
and must not change when a library part is edited later.

## Decision
When a part is used, dcad copies it into the project's `parts/` folder with `sourceLibrary` and
`revision`. The project always resolves its own copy first. Updates from the library are explicit
(**Update from library** with a diff), never automatic.

## Consequences
+ Self-contained, reproducible projects (same approach as KiCad 6+ embedding symbols).
− Duplicate data on disk; update UX (diff, conflicts with wires on removed pins) must be built.
