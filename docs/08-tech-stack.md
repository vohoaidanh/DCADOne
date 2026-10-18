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
| Excel | ClosedXML | 0.105.1 | MIT | netstandard2.0/2.1 ([NuGet](https://www.nuget.org/packages/ClosedXML)) |
| PDF | SkiaSharp `SKDocument` (primary) / PDFsharp 6 (if needed) | PDFsharp 6.2.x | MIT | Same renderer for screen and PDF ([PDFsharp](https://pdfsharp.net/Licensing.ashx)) |
| Installer/updates | Velopack | latest | MIT | Windows, macOS, Linux ([GitHub](https://github.com/velopack/velopack)) |
| Interchange (later) | VEC 2.2 / KBL 2.4–2.5 XSD | — | **Unknown — check before redistributing XSDs** | ([eCAD wiki](https://ecad-wiki.prostep.org/specifications/)) |

## 2. To verify in milestone M0 (not yet checked)

| Component | Candidate | Check |
|---|---|---|
| MVVM | CommunityToolkit.Mvvm | License (expected MIT), Avalonia 12 compatibility |
| Tests | xUnit (v3), Verify, Avalonia.Headless | Versions; Verify license (expected MIT) |
| Architecture tests | NetArchTest.Rules or ArchUnitNET | License (MIT / Apache-2.0 expected), .NET 10 support |
| R-tree | Own implementation (preferred, ~300 LOC) or an external port | License if external |
| JSON Schema validation | JsonSchema.Net (tests only, not runtime) | License, .NET 10 support |
| SQLite (library index) | Microsoft.Data.Sqlite | License (expected MIT), native bundle on 3 OS |
| Mocking (only if needed) | NSubstitute | License (expected BSD) |

**Banned** (license changed to commercial or controversial): FluentAssertions 8+, MediatR (commercial
versions), AutoMapper (commercial versions), Moq. Use xUnit `Assert`, plain code, NSubstitute.
| Local environment | .NET 10 SDK, git, gh on the dev machine | Not checked yet |

## 3. Risks and mitigations

| Risk | Impact | Mitigation |
|---|---|---|
| ACadSharp still beta | DWG import bugs | Only inside `Dcad.Plugins.Dxf`; underlay first; golden-file tests; pinned version |
| Skia lease API unstable | Breaks on Avalonia upgrade | Isolated in `Dcad.Canvas.Avalonia` (one class); renderer works on plain `SKCanvas` |
| Avalonia DataGrid deprecated | No new features | ProDataGrid behind an adapter; fallback to DataGrid |
| Single maintainer for Dock + ProDataGrid | Bus factor | MIT → forkable; adapters limit blast radius |
| Large DWG files | Slow canvas | R-tree + cached base layer + LOD; benchmark in M5 |
