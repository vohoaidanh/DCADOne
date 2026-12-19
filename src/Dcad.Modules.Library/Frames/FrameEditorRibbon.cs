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
/// the same path as typing it; Align is a combo of its six ways. The fields a block prints are its Fields list (CR-46).
/// </summary>
public sealed class FrameEditorRibbon : IRibbonContribution
{
    public const string TabId = "library.frame.edit";

    public const string AlignItemId = "FE-ALIGN";

    public const string ExpressionsItemId = "FE-EXPRESSIONS";

    private static readonly IReadOnlyList<string> Contexts =
        [RibbonContexts.Document(PlotFrameEditorDocumentKind.KindId), RibbonContexts.Document(TitleBlockEditorDocumentKind.KindId)];

    private static RibbonItemSpec Item(string id, string action, string icon, RibbonItemKind kind, string label, string? shortcut = null) =>
        new(id, $"{FrameEditCommand.Name} {action}", icon, kind, label) { Shortcut = shortcut, AvailableIn = "CR-36" };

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
                Item("FE-TITLEBLOCK", "titleblock", "title-block", RibbonItemKind.Large, "FeTitleBlock"),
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
                Item(ExpressionsItemId, "expressions", "text", RibbonItemKind.Toggle, "FeExpressions"),
            ]),
        ], Contexts) { CaptionKey = "FeCaption" },
    ];

    public IReadOnlyList<RibbonGroupAddition> GroupAdditions { get; } = [];

    public string? Label(string labelKey, CultureInfo culture) => RibbonLabels.Find(PlotFrameStrings.ResourceManager, labelKey, culture);

    public IRibbonChoices? Choices(string itemId, IUiHost host) => itemId == AlignItemId ? new AlignChoices(host) : null;

    public IRibbonToggle? Toggle(string itemId, IUiHost host) => itemId == ExpressionsItemId ? new ExpressionsToggle(host) : null;

    /// <summary>Pressed while the active editor shows expressions.</summary>
    private sealed class ExpressionsToggle : IRibbonToggle
    {
        private readonly IUiHost _host;
        private DrawingEditorViewModel? _editor;

        public ExpressionsToggle(IUiHost host)
        {
            _host = host;
            host.ActiveDocumentChanged += (_, _) => Follow();
            FrameEditors.OnRegistered(host, Follow); // a tab may be active before its editor is made
        }

        public event EventHandler? Changed;

        public bool IsOn => FrameEditors.Active(_host)?.ShowExpressions == true;

        private void Follow()
        {
            var active = FrameEditors.Active(_host);
            if (!ReferenceEquals(active, _editor))
            {
                if (_editor is not null)
                {
                    _editor.PropertyChanged -= OnEditorChanged;
                }

                _editor = active;
                if (_editor is not null)
                {
                    _editor.PropertyChanged += OnEditorChanged;
                }
            }

            Changed?.Invoke(this, EventArgs.Empty);
        }

        private void OnEditorChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(DrawingEditorViewModel.ShowExpressions))
            {
                Changed?.Invoke(this, EventArgs.Empty);
            }
        }
    }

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
    private static readonly ConditionalWeakTable<IUiHost, OpenEditors> Open = new();

    /// <summary>The editors of one host, and who wants to know of a new one.</summary>
    private sealed class OpenEditors
    {
        public Dictionary<string, WeakReference<DrawingEditorViewModel>> ByTab { get; } = new(StringComparer.Ordinal);

        public Action? Registered { get; set; }
    }

    public static void Register(IUiHost host, string kind, string? key, DrawingEditorViewModel editor)
    {
        var open = Open.GetValue(host, Follow);
        open.ByTab[kind + "|" + key] = new WeakReference<DrawingEditorViewModel>(editor);
        open.Registered?.Invoke();
    }

    /// <summary>Calls <paramref name="then"/> whenever an editor is opened.</summary>
    public static void OnRegistered(IUiHost host, Action then) => Open.GetValue(host, Follow).Registered += then;

    /// <summary>The editor of an open tab, else null.</summary>
    public static DrawingEditorViewModel? Find(IUiHost host, string kind, string? key) =>
        Open.TryGetValue(host, out var open) && open.ByTab.TryGetValue(kind + "|" + key, out var weak) && weak.TryGetTarget(out var editor) ? editor : null;

    /// <summary>The plot frame editors of the open tabs.</summary>
    public static IReadOnlyList<PlotFrames.Editor.PlotFrameEditorViewModel> PlotFrames(IUiHost host) =>
        Open.TryGetValue(host, out var open)
            ? [.. open.ByTab.Values.Select(w => w.TryGetTarget(out var editor) ? editor : null).OfType<PlotFrames.Editor.PlotFrameEditorViewModel>()]
            : [];

    /// <summary>A closed tab's editor is forgotten at once, so nothing is ever put into a frame nobody sees.</summary>
    private static OpenEditors Follow(IUiHost host)
    {
        var open = new OpenEditors();
        host.DocumentClosed += (_, closed) => open.ByTab.Remove(closed.Kind + "|" + closed.Key);
        return open;
    }

    /// <summary>The editor of the active document when it is a plot frame or title block editor, else null.</summary>
    public static DrawingEditorViewModel? Active(IUiHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        return host.ActiveDocument is { Kind: PlotFrameEditorDocumentKind.KindId or TitleBlockEditorDocumentKind.KindId } active ? Find(host, active.Kind, active.Key) : null;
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
