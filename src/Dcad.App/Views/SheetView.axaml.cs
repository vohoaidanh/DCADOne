// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
using Avalonia.Input;
using Dcad.App.ViewModels;
using Dcad.Canvas.Avalonia;

namespace Dcad.App.Views;

/// <summary>
/// One sheet tab (M5-T7): the canvas, with its world-space pointer events routed to the
/// <see cref="SheetEditorViewModel"/>. Left button drives the active tool, right button cancels
/// like Escape; middle-button panning and wheel zoom stay inside <see cref="CadCanvasControl"/>.
/// </summary>
public sealed partial class SheetView : UserControl
{
    private bool _attached;
    private SheetEditorViewModel? _shownEditor;

    public SheetView()
    {
        InitializeComponent();
        Canvas.CadPointerPressed += OnPressed;
        Canvas.CadPointerMoved += (_, e) => Editor?.PointerMove(e.WorldPoint);
        Canvas.CadPointerReleased += OnReleased;
        Canvas.CadCancelRequested += (_, _) => Editor?.Cancel();

        // A hidden tab (another document active) lets its editor skip scene rebuilds until it is shown again.
        AttachedToVisualTree += (_, _) =>
        {
            _attached = true;
            UpdateShown();
        };
        DetachedFromVisualTree += (_, _) =>
        {
            _attached = false;
            UpdateShown();
        };
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        UpdateShown();
    }

    /// <summary>Reports this view to the editor it shows while attached (and only that one), so the editor counts its views.</summary>
    private void UpdateShown()
    {
        var editor = _attached ? Editor : null;
        if (ReferenceEquals(editor, _shownEditor))
        {
            return;
        }

        _shownEditor?.ViewHidden();
        _shownEditor = editor;
        editor?.ViewShown();
    }

    private SheetEditorViewModel? Editor => DataContext as SheetEditorViewModel;

    private void OnPressed(object? sender, CadPointerEventArgs e)
    {
        switch (e.ChangedButton)
        {
            case MouseButton.Left:
                Editor?.PointerDown(e.WorldPoint);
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

        var shell = TopLevel.GetTopLevel(this)?.DataContext as MainWindowViewModel;
        var running = shell?.CommandLine.ActiveCommandName;
        if (shell is null || editor.ActiveTool is not Dcad.Canvas.Tools.SelectTool || (running is not null && running != "SELECT"))
        {
            editor.Cancel();
            return;
        }

        // Right-clicking a page that is not the active one makes it active first, as any click on a page does in a
        // CAD tool: the menu's commands (ROTATE, DELETE…) act on the active page.
        if (!ReferenceEquals(shell.ActiveSheet, editor))
        {
            shell.OpenSheet(editor.SheetId);
        }

        if (!editor.IsSelectedAt(e.WorldPoint))
        {
            editor.PointerDown(e.WorldPoint);
            editor.PointerUp(e.WorldPoint);
        }

        var menu = new ContextMenu();
        foreach (var entry in shell.CanvasMenuEntries())
        {
            if (entry.IsSeparatorBefore)
            {
                menu.Items.Add(new Separator());
            }

            var gesture = Gesture(entry.Keys);
            menu.Items.Add(new MenuItem
            {
                // An alias (RO, MI) is not a key: shown after the label instead of in the gesture column.
                Header = gesture is null && entry.Keys is { } alias ? $"{entry.Label}    {alias}" : entry.Label,
                InputGesture = gesture,
                Command = entry.Command,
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
            Editor?.PointerUp(e.WorldPoint);
        }
    }
}
