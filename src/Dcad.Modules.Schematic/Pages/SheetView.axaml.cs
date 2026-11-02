// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
using Avalonia.Input;
using CommunityToolkit.Mvvm.Input;
using Dcad.Canvas;
using Dcad.Canvas.Avalonia;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>
/// One page tab (M5-T7): the canvas, with its world-space pointer events routed to the
/// <see cref="SheetEditorViewModel"/>. Left button drives the active tool; right button cancels a running tool or opens
/// the page's context menu; middle-button panning and wheel zoom stay inside <see cref="CadCanvasControl"/>.
/// </summary>
public sealed partial class SheetView : UserControl
{
    public SheetView()
    {
        InitializeComponent();
        Canvas.CadPointerPressed += OnPressed;
        Canvas.CadPointerMoved += (_, e) =>
        {
            Host?.SetCursorStatus(PageDocumentKind.CursorText(e.WorldPoint));
            Editor?.PointerMove(e.WorldPoint, IsFree(e));
            Host?.SetSnapStatus(Editor?.SnapText);
        };
        Canvas.PointerExited += (_, _) => ClearPointerStatus();
        Canvas.DetachedFromVisualTree += (_, _) => ClearPointerStatus();
        Canvas.CadPointerReleased += OnReleased;
        Canvas.CadCancelRequested += (_, _) => Editor?.Cancel();
        Canvas.ViewportSized += (_, _) => Editor?.CanvasSized();
        Canvas.PropertyChanged += (_, e) =>
        {
            if (e.Property == CadCanvasControl.ViewportProperty || e.Property == CadCanvasControl.TemplateProperty)
            {
                ShowViewOnScrollBars();
            }
        };
        HorizontalBar.Scroll += (_, e) => Canvas.Viewport = ViewScroll.WithHorizontal(Canvas.Viewport, e.NewValue);
        VerticalBar.Scroll += (_, e) => Canvas.Viewport = ViewScroll.WithVertical(Canvas.Viewport, e.NewValue);
    }

    /// <summary>The host this tab was opened by: the waiting command, the active page and the commands the menu runs.</summary>
    public IUiHost? Host { get; init; }

    private SheetEditorViewModel? Editor => DataContext as SheetEditorViewModel;

    private static bool IsFree(CadPointerEventArgs e) => e.KeyModifiers.HasFlag(KeyModifiers.Alt);

    private void ClearPointerStatus()
    {
        Host?.SetCursorStatus(null);
        Host?.SetSnapStatus(null);
    }

    private void ShowViewOnScrollBars()
    {
        if (Canvas.Template is not { } template)
        {
            return;
        }

        var page = new Dcad.Core.Rect2(0, 0, template.WidthMm, template.HeightMm);
        Show(HorizontalBar, ViewScroll.Horizontal(Canvas.Viewport, page));
        Show(VerticalBar, ViewScroll.Vertical(Canvas.Viewport, page));

        static void Show(Avalonia.Controls.Primitives.ScrollBar bar, ScrollAxis axis)
        {
            bar.Minimum = axis.Minimum;
            bar.Maximum = axis.Maximum;
            bar.ViewportSize = axis.ViewportSize;
            bar.LargeChange = axis.ViewportSize; // a click beside the thumb moves a view, its arrows a tenth, like the arrow keys
            bar.SmallChange = axis.ViewportSize / 10;
            bar.Value = axis.Value;
        }
    }

    private void OnPressed(object? sender, CadPointerEventArgs e)
    {
        switch (e.ChangedButton)
        {
            case MouseButton.Left:
                Editor?.PointerDown(e.WorldPoint, IsFree(e));
                break;
            case MouseButton.Right:
                OnRightPressed(e);
                break;
        }
    }

    /// <summary>
    /// Right button (docs/ui SH-28): while a command or tool runs it cancels it, as before (and as in other CAD
    /// tools); in the default select mode it selects the item under the cursor if it is not selected yet, then opens
    /// the context menu of the selection (or of the empty paper).
    /// </summary>
    private void OnRightPressed(CadPointerEventArgs e)
    {
        if (Editor is not { } editor)
        {
            return;
        }

        var running = Host?.ActiveCommand;
        if (Host is not { } host || editor.ActiveTool is not Dcad.Canvas.Tools.SelectTool || (running is not null && running != "SELECT"))
        {
            editor.Cancel();
            return;
        }

        // Right-clicking a page that is not the active one makes it active first, as any click on a page does in a
        // CAD tool: the menu's commands (ROTATE, DELETE…) act on the active page.
        var pages = SchematicPages.For(host);
        if (!ReferenceEquals(pages.Active, editor))
        {
            pages.Open(editor.SheetId);
        }

        if (!editor.IsSelectedAt(e.WorldPoint))
        {
            editor.PointerDown(e.WorldPoint);
            editor.PointerUp(e.WorldPoint);
        }

        var menu = new ContextMenu();
        foreach (var entry in PageContextMenu.Entries(host, editor))
        {
            if (entry.IsSeparatorBefore)
            {
                menu.Items.Add(new Separator());
            }

            var gesture = Gesture(entry.Keys);
            var commandLine = entry.CommandLine;
            menu.Items.Add(new MenuItem
            {
                // An alias (RO, MI) is not a key: shown after the label instead of in the gesture column.
                Header = gesture is null && entry.Keys is { } alias ? $"{entry.Label}    {alias}" : entry.Label,
                InputGesture = gesture,
                Command = new RelayCommand(() => host.RunCommand(commandLine)),
            });
        }

        menu.Open(Canvas);
    }

    /// <summary>The key gesture to show for a menu entry, or null when the text is a typed alias, not a key.</summary>
    private static KeyGesture? Gesture(string? keys) => keys switch
    {
        "Del" => new KeyGesture(Key.Delete),
        "Enter" => new KeyGesture(Key.Enter),
        "Ctrl+E" => new KeyGesture(Key.E, KeyModifiers.Control),
        "Ctrl+8" => new KeyGesture(Key.D8, KeyModifiers.Control),
        _ => null,
    };

    private void OnReleased(object? sender, CadPointerEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left)
        {
            Editor?.PointerUp(e.WorldPoint, IsFree(e));
        }
    }
}
