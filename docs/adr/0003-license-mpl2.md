# ADR 0003 — License: MPL-2.0

- Status: Accepted (2026-10-18)

## Decision
- Code: **MPL-2.0** (file-level copyleft: modified files stay open; proprietary plugins allowed).
- Library data: CC-BY-SA 4.0. File format specification: CC-BY 4.0.
- Contributions under DCO sign-off; no CLA.
- Dependencies must be MIT / Apache-2.0 / BSD / MPL-2.0 / public domain.

## Consequences
+ Core improvements flow back; companies can still build closed plugins → wider adoption.
− GPL libraries (e.g. LibreDWG) cannot be linked; use ACadSharp instead.
