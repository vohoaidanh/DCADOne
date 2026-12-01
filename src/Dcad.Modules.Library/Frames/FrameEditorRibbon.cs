// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using System.Runtime.CompilerServices;
using Dcad.Drawing;
using Dcad.Modules.Library.PlotFrames;
using Dcad.Modules.Library.TitleBlocks;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Library.Frames;

/// <summary>
/// CR-36 c: the contextual ribbon tab of the plot frame and title block editors (caption FRAME EDITOR), shown while one of them is the
/// active document. Every item runs <c>FRAMEEDIT &lt;action&gt;</c> (<see cref="DrawingEditorViewModel.Actions"/>) on the active editor -
/// the same path as typing it; Align is a combo of its six ways. Title block, Placeholder and Show expressions come with slices d and e.
/// </summary>
public sealed class FrameEditorRibbon : IRibbonContribution
{
    public const string TabId = "library.frame.edit";

    public const string AlignItemId = "FE-ALIGN";

    private static readonly IReadOnlyList<string> Contexts =
        [RibbonContexts.Document(PlotFrameEditorDocumentKind.KindId), RibbonContexts.Document(TitleBlockEditorDocumentKind.KindId)];

    private static RibbonItemSpec Item(string id, string action, string icon, RibbonItemKind kind, string label, string? shortcut = null) =>
        new(id, $"{FrameEditCommand.Name} {action}", icon, kind, label) { Shortcut = shortcut, AvailableIn = "CR-36" };

    private static RibbonItemSpec Later(string id, string icon, RibbonItemKind kind, string label, string step) =>
        new(id, null, icon, kind, label) { AvailableIn = step };

    public IReadOnlyList<RibbonTabSpec> Tabs { get; } =
    [
        new RibbonTabSpec(TabId, "FeTab", 905, UiScopes.AllWorkspaces,
        [
            new RibbonGroupSpec("library.frame.file", "FeGroupFile", 1,
            [
                Item("FE-SAVE", "save", "save", RibbonItemKind.Large, "FeSave", "Ctrl+S"),
            ]),
            new RibbonGroupSpec("library.frame.draw", "FeGroupDraw", 2,
            [
                Item("FE-SELECT", "select", "select", RibbonItemKind.Large, "FeSelect", "Esc"),
                Item("FE-LINE", DrawTools.Line, "line", RibbonItemKind.Large, "FeLine", "L"),
                Item("FE-POLYLINE", DrawTools.Polyline, "polyline", RibbonItemKind.Small, "FePolyline", "P"),
                Item("FE-RECT", DrawTools.Rectangle, "rectangle", RibbonItemKind.Small, "FeRectangle", "B"),
                Item("FE-CIRCLE", DrawTools.Circle, "ellipse", RibbonItemKind.Small, "FeCircle", "C"),
                Item("FE-ARC", DrawTools.Arc, "ellipse", RibbonItemKind.Small, "FeArc", "A"),
                Item("FE-TEXT", DrawTools.Text, "text", RibbonItemKind.Large, "FeText", "T"),
            ]),
            new RibbonGroupSpec("library.frame.insert", "FeGroupInsert", 3,
            [
                Later("FE-TITLEBLOCK", "title-block", RibbonItemKind.Large, "FeTitleBlock", "CR-36 d"),
                Later("FE-PLACEHOLDER", "edit-text", RibbonItemKind.Large, "FePlaceholder", "CR-36 e"),
            ]),
            new RibbonGroupSpec("library.frame.modify", "FeGroupModify", 4,
            [
                Item("FE-COPYSTEP", "copystep", "duplicate", RibbonItemKind.Large, "FeCopyStep"),
                new RibbonItemSpec(AlignItemId, null, "align", RibbonItemKind.Combo, "FeAlign") { AvailableIn = "CR-36" },
                Item("FE-FRONT", "front", "next", RibbonItemKind.Small, "FeFront"),
                Item("FE-BACK", "back", "previous", RibbonItemKind.Small, "FeBack"),
                Item("FE-LOCK", "lock", "lock", RibbonItemKind.Small, "FeLock"),
                Item("FE-UNLOCK", "unlock", "lock", RibbonItemKind.Small, "FeUnlock"),
                Item("FE-DELETE", "delete", "delete", RibbonItemKind.Small, "FeDelete", "Del"),
            ]),
            new RibbonGroupSpec("library.frame.view", "FeGroupView", 5,
            [
                Item("FE-FIT", "fit", "fit-page", RibbonItemKind.Small, "FeFit"),
                Later("FE-EXPRESSIONS", "text", RibbonItemKind.Small, "FeExpressions", "CR-36 e"),
            ]),
        ], Contexts) { CaptionKey = "FeCaption" },
    ];

    public IReadOnlyList<RibbonGroupAddition> GroupAdditions { get; } = [];

    public string? Label(string labelKey, CultureInfo culture) => RibbonLabels.Find(PlotFrameStrings.ResourceManager, labelKey, culture);

    public IRibbonChoices? Choices(string itemId, IUiHost host) => itemId == AlignItemId ? new AlignChoices(host) : null;

    /// <summary>The six ways to align, run on the active editor.</summary>
    private sealed class AlignChoices(IUiHost host) : IRibbonChoices
    {
        private static readonly (DrawingAlign Align, Func<string> Name)[] Ways =
        [
            (DrawingAlign.Left, () => PlotFrameStrings.AlignLeft), (DrawingAlign.CentreX, () => PlotFrameStrings.AlignCentreX),
            (DrawingAlign.Right, () => PlotFrameStrings.AlignRight), (DrawingAlign.Top, () => PlotFrameStrings.AlignTop),
            (DrawingAlign.CentreY, () => PlotFrameStrings.AlignCentreY), (DrawingAlign.Bottom, () => PlotFrameStrings.AlignBottom),
        ];

        public event EventHandler? Changed
        {
            add { }
            remove { }
        }

        public string Current => string.Empty;

        public IReadOnlyList<string> Options => [.. Ways.Select(w => w.Name())];

        public void Choose(string choice)
        {
            if (Ways.FirstOrDefault(w => w.Name() == choice) is { Name: not null } way)
            {
                host.RunCommand($"{FrameEditCommand.Name} align{way.Align.ToString().ToLowerInvariant()}");
            }
        }
    }
}

/// <summary>CR-36 c: the frame editors that are open, by host, so a typed command reaches the active one.</summary>
internal static class FrameEditors
{
    private static readonly ConditionalWeakTable<IUiHost, Dictionary<string, WeakReference<DrawingEditorViewModel>>> Open = new();

    public static void Register(IUiHost host, string kind, string? key, DrawingEditorViewModel editor) =>
        Open.GetOrCreateValue(host)[kind + "|" + key] = new WeakReference<DrawingEditorViewModel>(editor);

    /// <summary>The editor of the active document when it is a plot frame or title block editor, else null.</summary>
    public static DrawingEditorViewModel? Active(IUiHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        return host.ActiveDocument is { Kind: PlotFrameEditorDocumentKind.KindId or TitleBlockEditorDocumentKind.KindId } active
            && Open.TryGetValue(host, out var open) && open.TryGetValue(active.Kind + "|" + active.Key, out var weak) && weak.TryGetTarget(out var editor)
            ? editor
            : null;
    }
}

/// <summary>CR-36 c: <c>FRAMEEDIT &lt;action&gt;</c> on the active plot frame or title block editor; <c>copystep</c> asks for its step first.</summary>
internal static class FrameEditCommand
{
    public const string Name = "FRAMEEDIT";

    public static void Run(IUiHost host, string arguments)
    {
        ArgumentNullException.ThrowIfNull(host);
        if (FrameEditors.Active(host) is not { } editor)
        {
            host.Report(PlotFrameStrings.FrameEditNoEditor, MessageSeverity.Warning);
            return;
        }

        var action = (arguments ?? string.Empty).Trim().ToLowerInvariant();
        if (action == "copystep")
        {
            host.Ask(Name, PlotFrameStrings.FrameEditCopyStepPrompt + $" <{editor.CopyStepX},{editor.CopyStepY},{editor.CopyCount}>", answer =>
            {
                var parts = answer.Split(',', StringSplitOptions.TrimEntries);
                if (parts.Length == 3)
                {
                    (editor.CopyStepX, editor.CopyStepY, editor.CopyCount) = (parts[0], parts[1], parts[2]);
                }
                else if (answer.Trim().Length > 0)
                {
                    return PlotFrameStrings.CopyStepInvalid;
                }

                editor.Run("copystep");
                return editor.Message;
            });
            return;
        }

        if (!editor.Run(action))
        {
            host.Report(PlotFrameStrings.Format(PlotFrameStrings.FrameEditUnknown, action), MessageSeverity.Warning);
        }
    }
}
