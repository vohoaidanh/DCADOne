// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using System.Text;
using Dcad.Core.Model;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>
/// The schematic page document (SC-DOC-01, REP-13): one tab per sheet, keyed by the sheet id; the first page opens with
/// the project; drawing tools on the tool strip and the drawing aids in the status bar. Its editors live in
/// <see cref="SchematicPages"/>, attached to the host before any project opens.
/// </summary>
public sealed class PageDocumentKind : IDocumentKind, IHostAttachable
{
    public const string KindId = "schematic.page";

    private static readonly CompositeFormat StatusFormat = CompositeFormat.Parse(SchematicStrings.StatusPage);

    public string Id => KindId;

    public string Workspace => SchematicModule.WorkspaceId;

    public string Title => SchematicStrings.PageTitle;

    public string Icon => "description";

    public bool IsPerItem => true;

    public bool OpenOnStart => true;

    /// <summary>The quick tools of docs/ui schematic.md (SC-TOOL default strip) that exist so far; Line / Rectangle arrive
    /// with U3.6.</summary>
    public IReadOnlyList<string> ToolStrip => ["SELECT", "WIRE", "PLACEDEVICE", "SPLICE", "OFFSHEET", "GROUND", "LABEL", "TEXT", "-", "ZOOM E"];

    public IReadOnlyList<string> StatusFields => ["grid", "snap", "ortho"];

    /// <summary>"2 Lights", or "Sheet 2" (localized) for an untitled sheet: the tab title and the Project tab entry.</summary>
    public static string TitleOf(Sheet sheet)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        return string.IsNullOrWhiteSpace(sheet.Title)
            ? $"{SchematicStrings.PageTitle} {sheet.Number.ToString(CultureInfo.InvariantCulture)}"
            : $"{sheet.Number.ToString(CultureInfo.InvariantCulture)} {sheet.Title}";
    }

    public void Attach(IUiHost host) => SchematicPages.For(host);

    public IReadOnlyList<DocumentEntry> ListDocuments(ProjectDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        return [.. document.Sheets.Values.OrderBy(s => s.Number).Select(s => new DocumentEntry(SchematicPages.KeyOf(s.Id), TitleOf(s)))];
    }

    public object CreateContent(IUiHost host, string? key) =>
        SchematicPages.TryParseKey(key, out var sheetId) && SchematicPages.For(host).EditorOf(sheetId) is { } editor
            ? new SheetView { Host = host, DataContext = editor }
            : throw new ArgumentException($"No sheet '{key}' in the open project.", nameof(key));

    /// <summary>The status bar's cursor field on a page: paper millimetres, one decimal, whatever the UI language.</summary>
    public static string CursorText(Dcad.Core.Point2 world) =>
        string.Create(CultureInfo.InvariantCulture, $"X {Shown(world.X):0.0} Y {Shown(world.Y):0.0} mm");

    /// <summary>How far a move goes, for the status bar's cursor field (CV-07).</summary>
    public static string DeltaText(Dcad.Core.Point2 delta) =>
        string.Create(CultureInfo.InvariantCulture, $"ΔX {Shown(delta.X):0.0} ΔY {Shown(delta.Y):0.0}");

    /// <summary>The status bar's zoom field: 100 % is real size on screen.</summary>
    public static string ZoomText(double zoom) =>
        string.Create(CultureInfo.InvariantCulture, $"{zoom / Dcad.Canvas.Viewport.FullSizeZoom * 100:0} %");

    // Rounded first, and + 0.0 turns -0.0 into 0.0: a position just left of the origin reads 0.0, not -0.0.
    private static double Shown(double millimetres) => Math.Round(millimetres, 1) + 0.0;

    public string? StatusText(ProjectDocument document, string? key)
    {
        ArgumentNullException.ThrowIfNull(document);
        return SchematicPages.TryParseKey(key, out var sheetId) && document.Sheets.TryGetValue(sheetId, out var sheet)
            ? string.Format(CultureInfo.CurrentCulture, StatusFormat, sheet.Number, document.Sheets.Count)
            : null;
    }

    public bool Reveal(IUiHost host) => SchematicPages.For(host).Reveal();

    public string? ViewStateOf(IUiHost host, string? key) => SchematicPages.For(host).ViewStateOf(key);

    public void RestoreViewState(IUiHost host, string? key, string state) => SchematicPages.For(host).RestoreViewState(key, state);
}
