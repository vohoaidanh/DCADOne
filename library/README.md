# dcad base library (`dcad.base`)

Bundled part library loaded with the lowest priority (project copies and user/company libraries win).
Format: [docs/05-file-format.md](../docs/05-file-format.md) section 7 and [docs/14-library-sharing.md](../docs/14-library-sharing.md).

- All parts are **generic or fictional** (manufacturer "Generic"). Wire outer diameters are the ISO 6722-1
  thin-wall maximum values. No data was copied from vendor catalogs or proprietary libraries.
- Content license: **CC-BY-SA 4.0** (the code of dcad is MPL-2.0).
- Files must stay in canonical form; `dotnet test` checks this. To reformat after a hand edit run
  `DCAD_UPDATE_GOLDEN=1 dotnet test --project tests/Dcad.IO.Project.Tests` and review the diff.
- `symbols/dcad.iec/` holds the shared symbols, drawn by the project to [docs/16-drawing-standard.md](../docs/16-drawing-standard.md).
- The parts are rebuilt group by group (ADR 0023, step P11; order in
  [schematic-finish-plan.md](../docs/ui/schematic-finish-plan.md) F3). Tests use their own parts in `tests/TestLibrary`.
- Splices, ground points and inline connectors are devices with no part (ADR 0023 §3), so there is no part for them here.

## What the parts were checked against

The datasheets below were read to check the ratings, voltage and terminals of a series. The parts stay generic: no maker's
part number, curve or picture is in them. A rating nobody could check stays out.

| Parts | Ratings (A) | Checked against |
|---|---|---|
| `ato-fuse-*` | 1, 2, 3, 5, 7.5, 10, 15, 20, 25, 30, 40 | Littelfuse 287 (ATOF): series range 1-40 A, 32 V, from its product listings; **the datasheet itself was not read** |
| `mini-fuse-*` | 2, 3, 4, 5, 7.5, 10, 15, 20, 25, 30 | Littelfuse 297 datasheet |
| `micro2-fuse-*` | 5, 7.5, 10, 15, 20, 25, 30 | Littelfuse 327 datasheet |
| `maxi-fuse-*` | 20, 25, 30, 35, 40, 50, 60, 70, 80 | Littelfuse 299 datasheet, 2023 |
| `midi-fuse-*` | 30, 40, 50, 60, 70, 80, 100, 125 | Littelfuse 498 datasheet; 150 and 200 A left out, they protect against short circuits only |
| `mega-fuse-*` | 60, 80, 100, 125, 150, 175, 200, 225, 250 | Littelfuse 298 datasheet; 300 A and more left out for the same reason, 40 A is not in ISO 8820 |
| `breaker-ato-*` | 5, 7.5, 10, 15, 20, 25, 30 | Eaton Bussmann series 22X datasheet (223: type III, 24 V) |

Fusible link wire has no part yet: no datasheet was found to check one against.
