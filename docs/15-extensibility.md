# 15 — Extensibility: plugins and domain packs

**Scope rule:** v1 is **automotive only** (including ECUs, vehicle controllers, I/O and vehicle
networks — ADR 0015). The core is designed now so that other domains (industrial automation,
panel layout) can be added later as plugins without rewriting it (ADR 0014).

## 1. Plugin package

```
Dcad.Plugin.Example/
├─ plugin.json              # manifest
├─ Dcad.Plugin.Example.dll  # entry assembly (+ dependencies)
├─ resources/               # localized strings (en, vi)
├─ library/                 # bundled parts/symbols (optional)
├─ templates/               # sheet / report templates (optional)
└─ schemas/                 # JSON schemas of the plugin's extension data
```

```json
{
  "id": "org.example.plc",
  "name": "Example PLC tools",
  "version": "0.3.0",
  "sdk": ">=1.0 <2.0",
  "entryAssembly": "Dcad.Plugin.Example.dll",
  "license": "MPL-2.0",
  "dependsOn": []
}
```

```csharp
public sealed class ExamplePlugin : IDcadPlugin
{
    public void Register(IPluginRegistry r)
    {
        r.PartCategories.Add(new TerminalBlockCategory());
        r.ExtensionData.Register<TerminalLevelData>("org.example.plc.terminal-level", schemaVersion: 1);
        r.Commands.Add(new AssignTerminalLevelsCommand());
        r.Tools.Add(new PlaceTerminalStripTool());
        r.RenderItems.Add(new TerminalStripRenderItemProvider());
        r.DocumentKinds.Add(new TerminalDiagramDocument()); // Workspace = "*": a document of every workspace
        r.PropertyEditors.Add(new TerminalLevelPropertyEditor());
        r.DrcRules.Add(new TerminalOverloadRule());
        r.Reports.Add(new TerminalDiagramReport());
        r.Exporters.Add(new TerminalListCsvExporter());
    }
}
```

## 2. Extension points (`Dcad.Sdk`)

| Interface | Purpose | Introduced |
|---|---|---|
| `IDcadPlugin`, `IPluginRegistry` | Entry point and registration | M3 |
| `IImporter`, `IExporter` | File formats | M3 / M6 |
| `IDrcRule` | Design rules | M3 |
| `IReportGenerator` | Tabular reports | M6 |
| `ICommandContribution` | Commands, menu items, aliases, toolbar buttons | M5 |
| `ISymbolGenerator` | Automatic symbols | M4 |
| `IPartCategory` | New part categories with attribute schema and validation | M1 (design) / M9 (UI) |
| `IExtensionDataType` | Typed data attached to core entities (ADR 0013) | M1 |
| `IPluginCollection` | Plugin-owned entity collections stored in `ext/<pluginId>/` | M2 |
| `IToolContribution` | Canvas tools (state machines) | M4 |
| `IRenderItemProvider` | Render items for plugin entities / extension data | M4 |
| `IPropertyEditorContribution` | Editors in the Properties panel | M5 |
| `IWorkspaceContribution`, `IRibbonContribution`, `IDocumentKind`, `INavigationTabContribution`, `IRepresentationProvider`, `IEntityKindContribution` | Workspaces, ribbon data, document kinds (every document tab - canvas- or grid-based; the M5 `IViewContribution` merged into `IDocumentKind` in U2.5), left-column tabs, view kinds, plugin entity kinds (docs/ui/representations.md §5, ADR 0016) | U2.1 |
| `IPanelContribution`, `ISettingsPage` | Left-column / Output tabs (by `Placement`, SH-26), settings pages (SH-21) | M5 |

**Dogfooding:** built-in features register through the same interfaces (sheet view, harness view,
DRC basic, Excel, PDF, DXF). If a built-in feature needs a private hook, the SDK is incomplete.

## 3. Data rules for plugins

1. Plugins never mutate the document directly — only via `IDocumentCommand` (undo works).
2. Extension data is namespaced by plugin id and versioned (own schema + migrations).
3. **Unknown data is preserved.** Opening a project that contains extension data or `ext/` files of a
   plugin that is not installed shows a warning and **round-trips that data unchanged** on save.
4. Deleting a core entity deletes its attached extension data in the same transaction.
5. Plugins read derived data (nets, routes, DRC) through `DerivedModel`; they may add their own derived
   computations but never persist derived data.

## 4. Scripting (later)

Lightweight scripts (C# script or Python) for company reports, custom checks and bulk edits.
Read-only access to the document, or edits through commands. Not before plugin stage 2 (ADR 0007).

## 5. Future domain packs (not in v1)

### 5.1 Industrial automation pack (`Dcad.Plugins.Automation`, v2)
- Potential rails (L1/L2/L3/N/PE, 24 V/0 V) and **logical connections** with physical wire generation
  by connection sequence (core extension, see ADR 0014).
- IEC 81346 multi-level device designation (`=function +location -device`).
- Industrial PLC racks/cards, I/O overview pages, I/O list exchange (CSV / AutomationML) with PLC tools.
- Terminal strips (levels, jumpers), terminal diagrams, cable plans.
- Page templates with current-path numbering.

### 5.2 Panel layout pack (`Dcad.Plugins.Panel`, after v1)
- Enclosure / mounting plate, DIN rails, wiring ducts, device placement on rails (snap, real widths from
  `Part.Mechanical`), door devices and **cut-out/drilling drawings** (DXF for CNC).
- Placement linked to existing devices ("Unplaced devices" panel), BOM incl. rail/duct lengths.
- **Reuses the harness topology engine**: ducts = segments, device terminals = nodes → panel wire lengths,
  cut lists, duct fill %.
- Also serves automotive fuse/relay boxes (PDU) and vehicle electrical cabinets (buses, special vehicles).
- DRC: overlaps, rail overfill, duct fill limit, unplaced devices.

Both packs must be buildable on the public SDK only; this is the acceptance test of the SDK.
