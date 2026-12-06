# dcad base library (`dcad.base`)

Bundled part library loaded with the lowest priority (project copies and user/company libraries win).
Format: [docs/05-file-format.md](../docs/05-file-format.md) section 7 and [docs/14-library-sharing.md](../docs/14-library-sharing.md).

- All parts are **generic or fictional** (manufacturer "Generic"). Wire outer diameters are the ISO 6722-1
  thin-wall maximum values. No data was copied from vendor catalogs or proprietary libraries.
- Content license: **CC-BY-SA 4.0** (the code of dcad is MPL-2.0).
- Files must stay in canonical form; `dotnet test` checks this. To reformat after a hand edit run
  `DCAD_UPDATE_GOLDEN=1 dotnet test --project tests/Dcad.IO.Project.Tests` and review the diff.
- `symbols/dcad.iec/` holds the shared symbols, drawn by the project to [docs/16-drawing-standard.md](../docs/16-drawing-standard.md).
- **No parts yet** (ADR 0023, step P): the old parts were dropped when the part model changed (P4) and the library is rebuilt
  one part at a time through the Parts page (P11). Tests use their own parts in `tests/TestLibrary`.
- The built-in parts (`dcad/splice`, `dcad/ground-point`, `dcad/inline-connector`, `dcad/generic-*`) are defined
  in code (`Dcad.Core.Library.BuiltInParts`), not here.
