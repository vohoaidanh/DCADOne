// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Drawing;
using Dcad.Modules.Library.PartEditor.Editing;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Library.PartEditor.Editor;

/// <summary>
/// The component editor's contextual ribbon tabs (CE-10, D-84): Component and Draw, under the caption COMPONENT
/// EDITOR, shown while a part editor tab is the active document; Draw is the symbol editor's (P9, CR-52 b). Every item runs <c>PARTEDIT &lt;action&gt;</c>, the
/// typed command that acts on the active editor - the same path as a key, so the ribbon, the keys and the menus read
/// one action set.
/// </summary>
public sealed class PartEditorRibbon : IRibbonContribution
{
    public const string ComponentTabId = "library.part.component";

    public const string DrawTabId = "library.part.draw";

    private static RibbonItemSpec Item(string id, string action, string icon, RibbonItemKind kind, string label, string? shortcut = null) =>
        new(id, $"{PartEditCommand.Name} {action}", icon, kind, label) { Shortcut = shortcut, AvailableIn = "S4" };

    public IReadOnlyList<RibbonTabSpec> Tabs { get; } =
    [
        new RibbonTabSpec(ComponentTabId, "RibComponentTab", 900, UiScopes.AllWorkspaces,
        [
            new RibbonGroupSpec("library.part.component.file", "RibGroupComponent", 1,
            [
                Item("CE-SAVE", "save", "save", RibbonItemKind.Large, "RibSave", "Ctrl+S"),
                Item("CE-SAVEAS", "saveas", "save-as", RibbonItemKind.Small, "RibSaveAs"),
                Item("CE-PLACE", "place", "place-device", RibbonItemKind.Small, "RibPlace"),
            ]),
            new RibbonGroupSpec("library.part.component.functions", "RibGroupFunctions", 2,
            [
                Item("CE-ADDSYM", "addsymbol", "symbol", RibbonItemKind.Large, "RibAddSymbol"),
                Item("CE-LINK", PartEditorViewModel.LinkMode, "link", RibbonItemKind.Small, "RibLink", "I"),
            ]),
        ], [RibbonContexts.Document(PartEditorDocumentKind.KindId)]) { CaptionKey = "RibCaption" },
        new RibbonTabSpec(DrawTabId, "RibDrawTab", 901, UiScopes.AllWorkspaces,
        [
            new RibbonGroupSpec("library.part.draw.file", "RibGroupSymbol", 0,
            [
                Item("SE-SAVE", "save", "save", RibbonItemKind.Large, "RibSave", "Ctrl+S"),
                Item("SE-SAVEAS", "saveas", "save-as", RibbonItemKind.Small, "RibSaveAsSymbol"),
            ]),
            new RibbonGroupSpec("library.part.draw.select", "RibGroupSelect", 1,
            [
                Item("CE-SELECT", PartEditorViewModel.SelectTool, "select", RibbonItemKind.Large, "RibSelect", "Esc"),
            ]),
            new RibbonGroupSpec("library.part.draw.shapes", "RibGroupShapes", 2,
            [
                Item("CE-LINE", DrawTools.Line, "line", RibbonItemKind.Large, "RibLine", "L"),
                Item("CE-POLYLINE", DrawTools.Polyline, "polyline", RibbonItemKind.Large, "RibPolyline", "P"),
                Item("CE-RECT", DrawTools.Rectangle, "rectangle", RibbonItemKind.Large, "RibRectangle", "B"),
                Item("CE-CIRCLE", DrawTools.Circle, "ellipse", RibbonItemKind.Large, "RibCircle", "C"),
                Item("CE-ELLIPSE", DrawTools.Ellipse, "ellipse", RibbonItemKind.Small, "RibEllipse", "E"),
                Item("CE-ARC", DrawTools.Arc, "arc", RibbonItemKind.Small, "RibArc", "A"),
                Item("CE-TEXT", DrawTools.Text, "text", RibbonItemKind.Small, "RibText", "T"),
            ]),
            new RibbonGroupSpec("library.part.draw.connection", "RibGroupConnection", 3,
            [
                Item("CE-PIN", PartEditorViewModel.PinMode, "pin", RibbonItemKind.Large, "RibPin", "N"),
                Item("CE-PINROW", PartEditorViewModel.PinRowMode, "pin-row", RibbonItemKind.Small, "RibPinRow", "Shift+N"),
                Item("CE-PROPTEXT", PartEditorViewModel.PropertyTextMode, "property-text", RibbonItemKind.Small, "RibPropertyText", "K"),
            ]),
            new RibbonGroupSpec("library.part.draw.insert", "RibGroupInsert", 4,
            [
                Item("CE-INSSYM", "insertsym", "quick-insert", RibbonItemKind.Small, "RibInsertGraphics"),
                Item("CE-SVG", "svg", "image", RibbonItemKind.Small, "RibImportSvg"),
            ]),
            new RibbonGroupSpec("library.part.draw.modify", "RibGroupModify", 5,
            [
                Item("CE-ROTATE", "rotate", "rotate", RibbonItemKind.Small, "RibRotate", "R"),
                Item("CE-MIRROR", "mirror", "mirror", RibbonItemKind.Small, "RibMirror", "M"),
                Item("CE-DELETE", "delete", "delete", RibbonItemKind.Small, "RibDelete", "Del"),
            ]),
            new RibbonGroupSpec("library.part.draw.view", "RibGroupView", 6,
            [
                Item("CE-FIT", "fit", "fit-page", RibbonItemKind.Small, "RibFit", "Ctrl+9"),
            ]),
        ], [RibbonContexts.Document(SymbolEditorDocumentKind.KindId)]) { CaptionKey = "RibSymbolCaption" },
    ];

    public IReadOnlyList<RibbonGroupAddition> GroupAdditions { get; } = [];

    public string? Label(string labelKey, CultureInfo culture) => RibbonLabels.Find(LibraryStrings.ResourceManager, labelKey, culture);
}

/// <summary>PARTEDIT &lt;action&gt;: a tool (<see cref="DrawTools"/>, <c>select</c>), a change of the selection
/// (<c>rotate</c>, <c>mirror</c>, <c>delete</c>) or an action of the editor (<c>save</c>, <c>saveas</c>, <c>place</c>,
/// <c>addsymbol</c>, <c>fit</c>), on the active part editor tab.</summary>
internal static class PartEditCommand
{
    public const string Name = "PARTEDIT";

    public static void Run(IUiHost host, string arguments)
    {
        if (PartEditorOpening.Active(host) is not { } editor)
        {
            host.Report(LibraryStrings.NoActiveEditor, MessageSeverity.Warning);
            return;
        }

        editor.Run(arguments.Trim().ToLowerInvariant());
    }
}
