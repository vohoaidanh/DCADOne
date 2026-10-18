# ADR 0002 — C# / .NET 10 LTS, Avalonia 12, SkiaSharp

- Status: Accepted (2026-10-18)

## Context
Solo maintainer, cross-platform desktop (Windows, Linux, macOS), CAD canvas, rich tables,
DWG/DXF, Excel, PDF; permissive licensing preferred.

## Options
C++/Qt 6 (fast, slow to develop) · Rust + Tauri + TS (two languages, GPL LibreDWG) ·
Python + PySide6 (slow canvas, packaging) · **C#/.NET + Avalonia** (productive, MIT ecosystem).

## Decision
C# on .NET 10 LTS (supported to 2028-11-14), Avalonia 12 (MIT), SkiaSharp for 2D rendering,
ACadSharp (MIT) for DWG/DXF, ClosedXML (MIT) for Excel, Skia `SKDocument` / PDFsharp (MIT) for PDF,
Velopack (MIT) for installers.

## Consequences
+ High productivity, strong typing for a large model, single-language codebase, no GPL dependency.
− Canvas is custom-built; Skia lease API is unstable → isolated (ADR 0006).
− ACadSharp is beta → DWG features are isolated in a plugin and covered by golden tests.
