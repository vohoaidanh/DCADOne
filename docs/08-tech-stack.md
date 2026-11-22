# 08 — Tech Stack (verified 2026-10-18)

Only permissive licenses compatible with MPL-2.0 are allowed: MIT, Apache-2.0, BSD, MPL-2.0,
public domain. **No GPL/LGPL/AGPL, no commercial/"source-available" packages.**

## 1. Verified

| Component | Choice | Version seen | License | Notes / source |
|---|---|---|---|---|
| Runtime | .NET 10 LTS | 10.0.x (GA 2025-11-11) | MIT | Supported until **2028-11-14** ([policy](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core)) |
| UI | Avalonia | 12.1.4 | MIT | Targets net8.0/net10.0 ([NuGet](https://www.nuget.org/packages/Avalonia)) |
| Docking | Dock.Avalonia (Wiesław Šoltés) | 12.1.x | MIT | ([GitHub](https://github.com/wieslawsoltes/Dock)) |
| Data grid | **ProDataGrid** (Wiesław Šoltés) | 12.1.0.6 | MIT | Derived from Avalonia DataGrid ([NuGet](https://www.nuget.org/packages/ProDataGrid)); see ADR 0008 |
| Data grid (fallback) | Avalonia.Controls.DataGrid | 12.1.2 | MIT | **Deprecated, bug fixes only** ([NuGet](https://www.nuget.org/packages/Avalonia.Controls.DataGrid)) |
| ⛔ TreeDataGrid | — | — | Requires **Avalonia Accelerate** license since 11.2 | **Do not use** ([discussion #19804](https://github.com/AvaloniaUI/Avalonia/discussions/19804)) |
| 2D rendering | SkiaSharp (bundled with Avalonia) | per Avalonia | MIT | Custom draw via `ICustomDrawOperation` + `ISkiaSharpApiLeaseFeature` — **lease API marked unstable** ([docs](https://docs.avaloniaui.net/docs/graphics-animation/custom-rendering)) |
| DWG/DXF | ACadSharp | 2.3.x **beta** | MIT | DXF AC1012–AC1032, DWG read AC1014+; DWG writing limited (AC1018 most stable) ([GitHub](https://github.com/DomCR/ACadSharp)) |
| Excel | ClosedXML | 0.105.1 | MIT | netstandard2.0/2.1 ([NuGet](https://www.nuget.org/packages/ClosedXML)); in use since S8 d (`Dcad.Plugins.Excel`, RP-05). Brings DocumentFormat.OpenXml 3.1.1, ExcelNumberFormat 1.1.0, RBush 4.0.0 (MIT) and SixLabors.Fonts 1.0.0 (Apache-2.0; 2.x is not, keep 1.x) |
| PDF | SkiaSharp `SKDocument` (primary) / PDFsharp 6 (if needed) | PDFsharp 6.2.x | MIT | Same renderer for screen and PDF ([PDFsharp](https://pdfsharp.net/Licensing.ashx)) |
| Installer/updates | Velopack | latest | MIT | Windows, macOS, Linux ([GitHub](https://github.com/velopack/velopack)) |
| Interchange (later) | VEC 2.2 / KBL 2.4–2.5 XSD | — | **Unknown — check before redistributing XSDs** | ([eCAD wiki](https://ecad-wiki.prostep.org/specifications/)) |

## 2. Verified in M0 (2026-10-18, from NuGet nuspec files)

| Package | Version | License | Used for | Status |
|---|---|---|---|---|
| Avalonia, Avalonia.Desktop, Avalonia.Themes.Fluent | 12.1.4 | MIT | UI | in use |
| Avalonia.Headless.XUnit | 12.1.4 | MIT | UI smoke tests | in use (depends on xunit.v3 3.2.2) |
| Dock.Avalonia, Dock.Model.Avalonia, Dock.Avalonia.Themes.Fluent | 12.1.0.12 | MIT | Docking | in use |
| CommunityToolkit.Mvvm | 8.4.2 | MIT | MVVM source generators | in use |
| xunit.v3.mtp-v2 | **3.2.2** (pinned) | Apache-2.0 | Tests | in use. `Avalonia.Headless.XUnit` 12.1.4 is compiled against xunit 3.2.2 (4.0.2 failed discovery). The `mtp-v2` flavour is required by coverlet.MTP (Microsoft.Testing.Platform v2) |
| Verify.XunitV3 / Verify | **32.0.1** (pinned) | MIT | Snapshot tests | in use (M4, Dcad.Canvas.Tests renderer snapshots). Pinned below latest 33.3.4: that depends on xunit.v3.extensibility.core 4.x, conflicting with the xunit.v3.mtp-v2 3.2.2 pin; 32.0.1 is the newest release still on xunit v3 3.2.2 |
| SkiaSharp (direct, no Avalonia) | 3.119.4 | MIT | `Dcad.Canvas` renderer (`SKCanvas`, `SKDocument`) | in use (M4), same version bundled transitively via Avalonia |
| Microsoft.Data.Sqlite | 10.0.13 | MIT | Library search index (ADR 0011) | approved, add in M9 |
| ProDataGrid | 12.1.0.6 | MIT | Data grid (ADR 0008) | added, M5-T5 (device manager grid) |
| NSubstitute | 6.2.0 | BSD-3-Clause | Mocking, only if needed | approved |
| coverlet.MTP | 10.1.0 | MIT | Code coverage on Microsoft.Testing.Platform (`--coverlet`) | in use (M1). `Microsoft.Testing.Extensions.CodeCoverage` rejected: proprietary license file |
| TngTech.ArchUnitNET | 0.13.4 | Apache-2.0 | — | not needed (see below) |
| Microsoft.NET.Test.Sdk, xunit.runner.visualstudio, coverlet.collector | — | MIT / Apache-2.0 / MIT | VSTest only | **removed**: .NET 10 `dotnet test` runs xunit.v3 on Microsoft.Testing.Platform (`global.json` -> `test.runner`) |
| NetArchTest.Rules | 1.3.2 | **not declared in nuspec** | — | **not used** |
| JsonSchema.Net | 9.4.1 | **OSMF EULA (maintenance-fee license)** | — | **banned** — replaced by NJsonSchema in tests (D2) |
| NJsonSchema | 11.6.1 | MIT (deps: Newtonsoft.Json MIT, Namotion.Reflection MIT) | JSON Schema validation **in tests only** (`schemas/v1`) | in use (M2). Never referenced by runtime code |
| PdfPig | 0.1.10 | Apache-2.0 (no dependencies) | reads exported PDFs back **in tests only** (pages, sizes, text; RP-01) | in use (S8). Never referenced by runtime code |
| LateApexEarlySpeed.Json.Schema, Corvus.Json.Validator | 4.2.2, 5.7.9 | BSD-3-Clause, Apache-2.0 | — | not chosen in M2: latest releases younger than two weeks; Corvus pulls a large code-generation tree |

**Architecture tests use no library:** `tests/Dcad.Architecture.Tests` parses the `.csproj` files directly
(project references, package references, banned and approved packages). This is more reliable than
inspecting assemblies, because the C# compiler drops unused references.

**Still open (decide when the task starts):** R-tree (own implementation preferred, ~300 LOC).

**Bundled assets (not packages):** Material Symbols Outlined icons (weight 300, 20 px), Apache-2.0, Google —
SVG files copied unchanged into `src/Dcad.App/Assets/Icons/` with the licence text, fetched by
`docs/ui/tools/fetch-icons.mjs` and compiled into `IconData.g.cs` (docs/ui CR-02, 2026-10-24). UI fonts: the
system fonts; the mockups' web fonts (Be Vietnam Pro, IBM Plex, SIL OFL 1.1) are not bundled — OFL is not on
the allowlist above.
The drawings' font is the one exception (docs/ui VS-02, which allows OFL for a font, not a code dependency): Inter Regular,
SIL OFL 1.1, © The Inter Project Authors, taken unchanged from the Avalonia.Fonts.Inter 12.1.4 package and embedded in
`Dcad.Canvas` with its licence (`Assets/Fonts/OFL.txt`), since a PDF needs the font inside it.
The same exception covers the other drawing fonts (docs/ui CR-22, 2026-11-22), each SIL OFL 1.1 with Vietnamese, taken
unchanged and embedded with its licence: Roboto Condensed (variable `RobotoCondensed[wght].ttf` from google/fonts, read at its
default weight 400; © The Roboto Project Authors; `Assets/Fonts/RobotoCondensed-VF.ttf`, `RobotoCondensed-OFL.txt`) and
JetBrains Mono 2.305 Regular (© The JetBrains Mono Project Authors; `Assets/Fonts/JetBrainsMono-Regular.ttf`,
`JetBrainsMono-OFL.txt`). The licences are copied to `Licenses/` next to the executable.

**Banned** (license changed to commercial / maintenance-fee, or controversial): FluentAssertions,
MediatR, AutoMapper, Moq, JsonSchema.Net, Avalonia `TreeDataGrid`. Use xUnit `Assert`, plain code, NSubstitute.
The ban list and the approved-package list are enforced by the architecture tests.

**Local toolchain:** .NET SDK 10.0.402 is installed project-locally in `.dotnet/` by `scripts/install-sdk.*`
(pinned in `global.json`, `rollForward: latestFeature`). Machine tools seen on the dev machine: git 2.55.0,
Node 24.15, `ocr` 1.13.1, no global .NET, no `gh`.

## 3. Risks and mitigations

| Risk | Impact | Mitigation |
|---|---|---|
| ACadSharp still beta | DWG import bugs | Only inside `Dcad.Plugins.Dxf`; underlay first; golden-file tests; pinned version |
| Skia lease API unstable | Breaks on Avalonia upgrade | Isolated in `Dcad.Canvas.Avalonia` (one class); renderer works on plain `SKCanvas` |
| Avalonia DataGrid deprecated | No new features | ProDataGrid behind an adapter; fallback to DataGrid |
| Single maintainer for Dock + ProDataGrid | Bus factor | MIT → forkable; adapters limit blast radius |
| Large DWG files | Slow canvas | R-tree + cached base layer + LOD; benchmark in M5 |
