# dcad base library (`dcad.base`)

Bundled part library loaded with the lowest priority (project copies and user/company libraries win).
Format: [docs/05-file-format.md](../docs/05-file-format.md) section 7 and [docs/14-library-sharing.md](../docs/14-library-sharing.md).

- Parts under `parts/generic/` are **generic** (manufacturer "Generic"). The other folders hold **parts of real makers**, a few per kind,
  for off-highway and autonomous machines. Their ratings and terminals were read from the maker's datasheet and entered by hand; no
  vendor file, drawing, picture or text was copied. Names and part numbers belong to their owners and say nothing about a
  recommendation. **Check the current datasheet before you order or build.**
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

### Parts of real makers (read 2026-12-19)

| Parts | Checked against |
|---|---|
| `hella/4ra-007-957-001`, `hella/4ra-965-400-031`, `hella/4rd-933-332-091`, `hella/4rd-007-794-041`, `hella/4rd-933-319-011`, `hella/4rd-933-319-001`, `hella/4ra-003-437-221` | [HELLA J02263/01.26](https://www.hella.com/resources-soe/assets/documents/2263-Kurz-Info-Minirelais-Mikrorelais-Hochleistungsrelais-FORVIA-HELLA-EN.pdf); the current is the make contact's at 80 °C, the sheet gives none for 87a |
| `te/v23134-j1053-d642` | [TE Power Relay F7, 04-2013](https://assets.rs-online.com/v1699044454/Datasheets/da2e19e2a00cf526f3d462032ef10e31.pdf) |
| `sensata/gv141cab`, `sensata/gv141bab` | [Sensata GIGAVAC GV14, 2022](https://assets.rs-online.com/v1678788940/Datasheets/4a0bae0e7fd498f7fa40bdf0da3a02c0.pdf); the coil power is the holding power, pick-up takes 1.6 A (24 V) or 3.9 A (12 V) for 75 ms |
| `enersys/odx-agm31` | [EnerSys ODX-AGM31, 2021](https://cdn.shopify.com/s/files/1/0645/4932/3005/files/Odyssey-Battery-ODX-AGM31-Data-Sheet.pdf) |
| `littelfuse/880064`, `littelfuse/880154` | [Littelfuse battery disconnect selection guide](https://www.waytekwire.com/userfiles/content%20page%20images/tools%20and%20resources/battery%20management/littelfuse_battery_disconnect_switch_selection_guide.pdf); the studs have no numbers there, 1 and 2 are ours |
| `eao/84-5241.8d20` | [EAO 84-5241.8D20](https://docs.rs-online.com/2da3/A700000015672805.pdf) |
| `danfoss/js1000-can` | [Danfoss JS1000, 2017](https://assets.danfoss.com/documents/75733/AI152886481222en-001202.pdf) |
| `megatron/try54` | [MEGATRON TRY54](https://megatron.de/en/products/hand-joysticks/hand-joystick-try54/download/1335.html); the sheet says 6-35 V in one table and 7-35 V at the pin, the narrower is entered |
| `hella/1ga-996-188-501` | [HELLA Power Beam 1000 compact, 05.25](https://www.hella.com/resources-soe/assets/documents/2046-ki-power-beam-1000-compact-forvia-hella-en.pdf); which pin is plus is not said, the lamp is protected against reversal |
| `hella/2rl-010-979-001` | [HELLA RotaLED, 03.24](https://www.hella.com/resources-soe/assets/documents_global/2036_KI_RotaLED_FORVIA_HELLA_EN.pdf); the sheet does not describe the connection, two leads 1 and 2 are ours |
| `ecco/575` | [ECCO 575](https://images.carid.com/ecco/items/pdf/575-data-sheet.pdf); the colours of the leads are not said |
| `hydraforce/4325324`, `hydraforce/4325312` | [HydraForce coil 10-XXEX, 07.2026](https://www.hydraforce.com/globalassets/2.-products/product-pdf-override-files/coil_10-xxex-x_2026-07-22.pdf); cold current |
| `hydraforce/4301524` | [HydraForce coil 08-XXDX, 07.2026](https://www.hydraforce.com/globalassets/2.-products/product-pdf-override-files/coil_08-xxdx-x_2026-07-22.pdf); cold current |
| `danfoss/mbs-1250-3416-c3gb04`, `danfoss/mbs-1250-3411-c3gb04` | [Danfoss MBS 1200 / 1250, 2019](https://assets.danfoss.com/documents/latest/86730/AI217486428195en-001001.pdf); the codes are put together by its ordering table |
| `danfoss/mbt-3270-pt1000-dt04` | [Danfoss MBT 3270, 2026.05](https://assets.danfoss.com/documents/588044/AI561858455166en-010101.pdf) |
| `danfoss/11094003`, `danfoss/11101205` | [Danfoss EMD speed sensor, 2021](https://assets.danfoss.com/documents/185976/BC152886484579en-000501.pdf) |
| `novatel/smart7` | [NovAtel SMART7 manual v4A](https://docs.novatel.com/OEM7/Content/PDFs/SMART7_Installation_Operation_Manual.pdf) |
| `ouster/os1-rev06` | [Ouster OS1 hardware manual, Rev 06](https://docs.clearpathrobotics.com/assets/files/clearpath_robotics_028848-TDS2-870c00d28f13b07f3f60f6c6b3e9fd65.pdf); Ethernet is on the pins by name, with no function (no symbol for a four-pair port yet) |
| `danfoss/mc024-01a` | [Danfoss MC024-01A, 2017](https://assets.danfoss.com/documents/75596/AI152886480782en-000605.pdf) |
| `ifm/cr710s` | [ifm CR710S, 24.07.2026](https://media.ifm.com/dam/019f950d-7594-73a8-be64-2add4356b98d/Original/CR710S-02_EN-US.pdf); pins 1, 32, 36, 37, 44, 45, 72 and the M12 ports are named but have no function |
| `ifm/cr711s` | [ifm CR711S, 24.07.2026](https://media.ifm.com/dam/019fa2c7-417a-7d24-9a29-0a6d8ca0c9e8/Original/CR711S-02_EN-US.pdf), its pin table against the wiring diagram of the operating instructions; the pin table calls pins 31 and 32 OUT0300 and OUT0301, the diagram and the instructions OUT3000 and OUT3001, which is entered; the sensor supply gives 0.2 A at 10 V (entered) or 0.4 A at 5 V; pin 32 (analog output) and the M12 ports are named but have no function |
| `danfoss/cs500` | [Danfoss CS500, 2023](https://assets.danfoss.com/documents/latest/358600/AI384967975537en-000201.pdf) |
| `amphenol/at06-2s-ec01` | [Amphenol AT06-2S-EC01](https://www.amphenol-industrial.de/media/pages/produkte/a-serie/at/kabeldose-2-polig-at062sec01/d673123a99-1771720700/cdr-at06-2s-ec01-01-000.pdf) |
| `amphenol/at06-4s`, `amphenol/at62-201-16141`, `amphenol/at62-14-0122` | [Amphenol AT06-4S with its contact list, 10-2023](https://docs.rs-online.com/93b0/A700000013301390.pdf) |
| `generic/wire-flry-b-*` | [Prysmian FLRY-B, DF 049-2000, 2020](https://na.prysmian.com/sites/na.prysmian.com/files/media/documents/DB-F-049V2000%20FLRY-B%20ISO%20Chrysler%20Ford%20GMW%20LV.pdf); the greatest outside diameter per size, to ISO 6722-1 |

Looked for and left out, since the pins or the ratings could not be read: radar (ARS 408), 3D camera (ifm O3M), wireless emergency
stop (FORT VSC), alternator and starter (Delco Remy, Prestolite), ignition switch, safety relay.
