// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Input;
using Dcad.Canvas;
using Dcad.Canvas.Avalonia;
using Dcad.Canvas.Rendering;
using Dcad.Canvas.Tools;
using Dcad.Core;
using Dcad.Core.Model;
using Dcad.Modules.Schematic.Navigation;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>
/// One page tab (M5-T7): the canvas, with its world-space pointer events routed to the
/// <see cref="SheetEditorViewModel"/>. Left button drives the active tool; right button cancels a running tool or opens
/// the page's context menu; middle-button panning and wheel zoom stay inside <see cref="CadCanvasControl"/>.
/// </summary>
public sealed partial class SheetView : UserControl
{
    private Point _lastPointer;
    private SheetEditorViewModel? _quickInsertEditor;

    /// <summary>DP-01: the box opens at the cursor, kept inside the page view, with the text box focused.</summary>
    private void OnEditorQuickInsert(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SheetEditorViewModel.InPlaceEdit))
        {
            ShowInPlaceEdit();
            return;
        }

        if (e.PropertyName != nameof(SheetEditorViewModel.QuickInsert))
        {
            return;
        }

        if (Editor?.QuickInsert is null)
        {
            Canvas.Focus();
            return;
        }

        Avalonia.Controls.Canvas.SetLeft(QuickInsertBox, Math.Clamp(_lastPointer.X, 0, Math.Max(0, Bounds.Width - QuickInsertBox.Width - 20)));
        Avalonia.Controls.Canvas.SetTop(QuickInsertBox, Math.Clamp(_lastPointer.Y, 0, Math.Max(0, Bounds.Height - 340)));
        Avalonia.Threading.Dispatcher.UIThread.Post(() => QuickInsertText.Focus());
    }

    /// <summary>DP-03: the box over the tag or wire number, its first field focused with its text selected.</summary>
    private void ShowInPlaceEdit()
    {
        if (Editor?.InPlaceEdit is not { } box)
        {
            Canvas.Focus();
            return;
        }

        var at = Canvas.Viewport.WorldToScreen(box.At);
        Avalonia.Controls.Canvas.SetLeft(InPlaceBox, Math.Clamp(at.X - 4, 0, Math.Max(0, Bounds.Width - 260)));
        Avalonia.Controls.Canvas.SetTop(InPlaceBox, Math.Clamp(at.Y - 14, 0, Math.Max(0, Bounds.Height - 80)));
        Dispatcher.UIThread.Post(() =>
        {
            if (InPlaceBox.GetVisualDescendants().OfType<TextBox>().FirstOrDefault() is { } first)
            {
                first.Focus();
                first.SelectAll();
            }
        });
    }

    private void OnInPlaceKey(object? sender, KeyEventArgs e)
    {
        if (InPlaceBox.DataContext is not InPlaceEditViewModel box)
        {
            return;
        }

        if (e.Key == Key.Enter)
        {
            box.Apply(); // refused: the box stays with the reason
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            box.Discard();
            e.Handled = true;
        }
    }

    private void OnQuickInsertKey(object? sender, KeyEventArgs e)
    {
        if (QuickInsertBox.DataContext is not QuickInsertViewModel box)
        {
            return;
        }

        e.Handled = e.Key switch
        {
            Key.Down => Do(() => box.Move(+1)),
            Key.Up => Do(() => box.Move(-1)),
            Key.Enter => Do(() => box.Take()),
            Key.Escape => Do(box.Close),
            Key.Tab => Do(() =>
            {
                box.Complete();
                QuickInsertText.CaretIndex = box.Text.Length;
            }),
            _ => false,
        };

        static bool Do(Action action)
        {
            action();
            return true;
        }
    }

    /// <summary>Shift is held with the key the canvas passes to its tool (DP-G3).</summary>
    private bool Shift => Canvas.ToolKeyModifiers.HasFlag(KeyModifiers.Shift);

    public SheetView()
    {
        InitializeComponent();
        Canvas.PointerMoved += (_, e) => _lastPointer = e.GetPosition(this);
        QuickInsertText.AddHandler(KeyDownEvent, OnQuickInsertKey, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        InPlaceBox.AddHandler(KeyDownEvent, OnInPlaceKey, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        QuickInsertList.Tapped += (_, _) => (QuickInsertBox.DataContext as QuickInsertViewModel)?.Take();
        DataContextChanged += (_, _) =>
        {
            if (_quickInsertEditor is not null)
            {
                _quickInsertEditor.PropertyChanged -= OnEditorQuickInsert;
            }

            _quickInsertEditor = Editor;
            if (_quickInsertEditor is not null)
            {
                _quickInsertEditor.PropertyChanged += OnEditorQuickInsert;
            }
        };
        Canvas.CadPointerPressed += OnPressed;
        Canvas.DoubleTapped += (_, e) =>
        {
            if (Editor?.PolylineFinish() == true)
            {
                return;
            }

            var at = e.GetPosition(Canvas);
            var world = Canvas.Viewport.ScreenToWorld(new Point2(at.X, at.Y));
            if (Editor?.CrossReferenceAt(world) is { } xref && xref.TargetSheet is { } targetSheet && Host is not null)
            {
                SchematicPages.For(Host).NavigateTo(targetSheet, xref.TargetPosition, xref.TargetEntity);
                return;
            }

            if (Editor?.Template is { HasTitleBlock: true } template && template.TitleBlockBoundsMm.Contains(world))
            {
                Host?.RunCommand("PAGEPROPERTIES");
                return;
            }

            if (Editor?.ActiveTool is SelectTool && Editor.SymbolTextAt(world) is not null && Host is not null)
            {
                Editor.ContextPoint = world; // CR-22: a double click on a symbol's text opens its Text properties
                Host.RunCommand("TEXTSTYLE");
                return;
            }

            if (Editor?.ActiveTool is SelectTool && Editor.State.Selected.Count > 0)
            {
                if ((Editor.SelectedTexts.Count == 1 && Editor.SelectedLabels.Count == 0) || (Editor.SelectedLabels.Count == 1 && Editor.SelectedTexts.Count == 0))
                {
                    Host?.RunCommand("EDITTEXT"); // SR-TXT-01, the same as F2
                    return;
                }
                else if (Editor.SelectedSymbols.Count == 1)
                {
                    Host?.RunCommand("DEVICEPROPERTIES");
                    return;
                }
                else if (Editor.SelectedWires.Count == 1)
                {
                    Host?.RunCommand("WIREPROPERTIES");
                    return;
                }

                Host?.RunCommand("PROPERTIES");
            }
            else if (Editor?.State.Selected.Count == 0)
            {
                Host?.RunCommand("PAGEPROPERTIES");
            }
        };
        DragDrop.SetAllowDrop(Canvas, true);
        Canvas.AddHandler(DragDrop.DragOverEvent, (_, e) =>
        {
            e.DragEffects = Editor?.DragOver(PlacementText.Read(e.DataTransfer.TryGetText()), DragPoint(e)) == true ? DragDropEffects.Copy : DragDropEffects.None;
        });
        Canvas.AddHandler(DragDrop.DragLeaveEvent, (_, _) => Editor?.DragLeft());
        Canvas.AddHandler(DragDrop.DropEvent, (_, e) =>
        {
            e.DragEffects = Editor?.Drop(PlacementText.Read(e.DataTransfer.TryGetText()), DragPoint(e)) == true ? DragDropEffects.Copy : DragDropEffects.None;
        });
        Canvas.SpaceTapped += (_, _) =>
        {
            var clockwise = Canvas.ToolKeyModifiers.HasFlag(KeyModifiers.Shift); // DP-G3: Shift+Space turns the other way
            if (Editor?.PlacementRotate(clockwise) != true && Editor?.WireFlipBend() != true)
            {
                Editor?.RotateSelectionWhenIdle(clockwise); // SE-07
            }
        };
        Canvas.ToolKey = key => key switch
        {
            Key.R => Editor?.PlacementRotate(Shift) == true || Editor?.RotateSelectionWhenIdle(Shift) == true,
            Key.M when Shift => Editor?.PlacementMirror(topBottom: true) == true || (Editor?.ActiveTool is SelectTool && Editor.MirrorSelectionTopBottom()),
            Key.M => Editor?.PlacementMirror() == true,
            Key.V => Editor?.PlacementFocusValue() == true,
            Key.H => Editor?.ToggleChain() == true, // DP-07
            Key.Tab => Editor?.PlacementNextVariant() == true,
            Key.Back when Editor?.WireRemoveVia() == true => true,
            Key.Enter when Editor?.PolylineFinish() == true => true,
            Key.Enter or Key.Back or Key.Delete => Editor?.ActiveTool is PlaceSymbolTool, // none while a symbol is in hand (symbols-devices.md section E)
            _ => false,
        };
        Canvas.ArrowKey = (dx, dy, keys) => Editor?.Nudge(dx, dy, Modifiers(keys)) == true;
        Canvas.LostFocus += (_, _) => Editor?.HideGhost();
        _tooltipDelay.Tick += (_, _) => ShowTooltip();
        DataContextChanged += (_, _) => FollowEditor();
        Canvas.CadPointerMoved += (_, e) =>
        {
            Editor?.PointerMove(e.WorldPoint, Modifiers(e));
            ShowPointerStatus(e.WorldPoint);
            FollowTooltip(e.WorldPoint);
        };
        Canvas.PointerExited += (_, _) => ClearPointerStatus();
        Canvas.DetachedFromVisualTree += (_, _) => ClearPointerStatus();
        Canvas.CadPointerReleased += OnReleased;
        Canvas.CadPointerCaptureLost += (_, _) =>
        {
            Editor?.PointerCaptureLost();
            RefreshPointerStatus();
        };
        Canvas.CadCancelRequested += (_, _) =>
        {
            Editor?.Cancel();
            RefreshPointerStatus();
        };
        Canvas.ViewportSized += (_, _) => Editor?.CanvasSized();
        Canvas.PropertyChanged += (_, e) =>
        {
            if (e.Property == CadCanvasControl.ViewportProperty)
            {
                OnViewMoved();
            }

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

    private static readonly Lazy<Cursor> PenCursor = new(MakePenCursor);
    private static readonly Lazy<Cursor> MoveCursor = new(() => new Cursor(StandardCursorType.SizeAll)); // shown from every pointer move: one cursor, not one per move
    private static readonly Lazy<Cursor> PlaceCursor = new(() => new Cursor(StandardCursorType.Cross));

    private readonly DispatcherTimer _tooltipDelay = new() { Interval = TimeSpan.FromMilliseconds(500) };
    private (EntityRef? Hover, PinHit? Pin)? _tooltipTarget;
    private Point2? _pointer;
    private SheetEditorViewModel? _followed;
    private bool _attached;

    private SheetEditorViewModel? Editor => DataContext as SheetEditorViewModel;

    private static ToolModifiers Modifiers(CadPointerEventArgs e) => Modifiers(e.KeyModifiers);

    private static ToolModifiers Modifiers(KeyModifiers keys) =>
        (keys.HasFlag(KeyModifiers.Shift) ? ToolModifiers.Shift : ToolModifiers.None)
        | (keys.HasFlag(KeyModifiers.Control) || keys.HasFlag(KeyModifiers.Meta) ? ToolModifiers.Ctrl : ToolModifiers.None)
        | (keys.HasFlag(KeyModifiers.Alt) ? ToolModifiers.Alt : ToolModifiers.None);

    /// <summary>The cursor and snap fields, for the pointer and the tool as they are now (CV-07).</summary>
    private void ShowPointerStatus(Point2 pointer)
    {
        _pointer = pointer;
        Host?.SetCursorStatus(Editor?.CursorStatus(pointer) ?? PageDocumentKind.CursorText(pointer));
        ShowToolCursor(); // over a movable item, or dragging one, the select tool's cursor is the move cursor (CV-06)
        Host?.SetSnapStatus(Editor?.SnapText);
    }

    /// <summary>A running move or wire ended with no pointer event: it no longer has a Δ or a length to show.</summary>
    private void RefreshPointerStatus()
    {
        if (_pointer is { } pointer)
        {
            ShowPointerStatus(pointer);
        }
    }

    private void ClearPointerStatus()
    {
        _pointer = null;
        Host?.SetCursorStatus(null);
        Host?.SetSnapStatus(null);
        Editor?.PointerExited(); // a hidden tab gets no pointer exit: its highlight would be back with the tab
        HideTooltip();
        _tooltipTarget = null;
    }

    /// <summary>Panning and zooming bring no pointer move here, and what was under the pointer is no longer there: the
    /// hover and the tooltip wait for the next move.</summary>
    private void OnViewMoved()
    {
        HideTooltip();
        _tooltipTarget = null;
        Editor?.PointerExited();
        Host?.SetSnapStatus(null);
    }

    /// <summary>CV-11: a moment after the pointer settles on something, say what it is; moving onto something else starts over.</summary>
    private void FollowTooltip(Point2 pointer)
    {
        // Only over a page at rest: a drag that pauses asks nothing about what is under the pointer.
        var target = Editor is { ActiveTool: not SelectTool { IsInGesture: true } } editor ? (editor.State.Hover, editor.PinAt(pointer)) : ((EntityRef?, PinHit?)?)null;
        if (target != _tooltipTarget)
        {
            _tooltipTarget = target;
            HideTooltip();
            if (target is not (null, null) and not null)
            {
                _tooltipDelay.Start();
            }
        }
    }

    private void ShowTooltip()
    {
        _tooltipDelay.Stop();
        if (_pointer is { } pointer && Editor?.TooltipAt(pointer) is { } text)
        {
            ToolTip.SetTip(Canvas, text);
            ToolTip.SetIsOpen(Canvas, true);
        }
    }

    private void HideTooltip()
    {
        _tooltipDelay.Stop();
        ToolTip.SetIsOpen(Canvas, false);
        ToolTip.SetTip(Canvas, null);
    }

    private Point2 DragPoint(DragEventArgs e)
    {
        var at = e.GetPosition(Canvas);
        return Canvas.Viewport.ScreenToWorld(new Point2(at.X, at.Y));
    }

    // The page's editor belongs to the module and outlives this view (a closed tab's editor stays for the project), so a
    // view listens to it only while it is on screen: a closed tab must not stay alive through its editor's events.
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _attached = true;
        FollowEditor();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _attached = false;
        FollowEditor();
    }

    private void FollowEditor()
    {
        if (_followed is { } previous)
        {
            previous.PropertyChanged -= OnEditorChanged;
            previous.PlacementKeysClaimed -= OnPlacementKeysClaimed;
        }

        _followed = _attached ? Editor : null;
        if (_followed is { } editor)
        {
            editor.PropertyChanged += OnEditorChanged;
            editor.PlacementKeysClaimed += OnPlacementKeysClaimed;
        }

        ShowToolCursor();
    }

    private void OnEditorChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SheetEditorViewModel.ActiveToolName))
        {
            ShowToolCursor();
        }
    }

    /// <summary>Started from the Project tab or the ribbon, or picked in the Tool tab, the focus is still there and the place
    /// keys would not reach the tool. Posted: a command typed in the input box is still closing it.</summary>
    private void OnPlacementKeysClaimed(object? sender, EventArgs e) => Dispatcher.UIThread.Post(() => Canvas.Focus());

    /// <summary>CV-06: an arrow, cross arrows, a pen or a crosshair, by the running tool.</summary>
    private void ShowToolCursor() => Canvas.ToolCursor = Editor?.CursorKind switch
    {
        PageCursor.Move => MoveCursor.Value,
        PageCursor.Wire => PenCursor.Value,
        PageCursor.Place => PlaceCursor.Value,
        _ => Cursor.Default,
    };

    /// <summary>There is no standard pen cursor: drawn once, its tip at the hot spot. A platform that cannot make one from
    /// a bitmap gets the crosshair.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031", Justification = "A cursor is not worth failing a page for.")]
    private static Cursor MakePenCursor()
    {
        try
        {
            var bitmap = new RenderTargetBitmap(new PixelSize(24, 24));
            using (var context = bitmap.CreateDrawingContext())
            {
                var pen = StreamGeometry.Parse("M 2,22 L 4,16 L 17,3 L 21,7 L 8,20 Z");
                context.DrawGeometry(Brushes.White, new Pen(Brushes.Black, 1.2), pen);
            }

            return new Cursor(bitmap, new PixelPoint(2, 22));
        }
        catch (Exception)
        {
            return new Cursor(StandardCursorType.Cross);
        }
    }

    private void ShowViewOnScrollBars()
    {
        if (Canvas.Template is not { } template)
        {
            return;
        }

        var page = new Rect2(0, 0, template.WidthMm, template.HeightMm);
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
        HideTooltip();
        switch (e.ChangedButton)
        {
            case MouseButton.Left:
                if (Modifiers(e).HasFlag(ToolModifiers.Ctrl) && Host is not null)
                {
                    if (Editor?.CrossReferenceAt(e.WorldPoint) is { } xref && xref.TargetSheet is { } targetSheet)
                    {
                        SchematicPages.For(Host).NavigateTo(targetSheet, xref.TargetPosition, xref.TargetEntity);
                        return;
                    }
                }

                if (Editor is { Template: { HasTitleBlock: true } tpl } editor && tpl.TitleBlockBoundsMm.Contains(e.WorldPoint))
                {
                    editor.ClearSelection();
                    Host?.Selection.SelectEntities(new SelectionTarget { Sheet = editor.SheetId });
                }

                Editor?.PointerDown(e.WorldPoint, Modifiers(e));
                ShowPointerStatus(e.WorldPoint);
                break;
            case MouseButton.Right:
                OnRightPressed(e);
                break;
        }
    }

    /// <summary>
    /// Right button (docs/ui SH-28): while a command or tool runs it cancels it, as before (and as in other CAD
    /// tools); in the default select mode it selects the item under the cursor if it is not selected yet, then opens
    /// the context menu of the selection (or of the empty paper). A symbol in hand stays there: the menu opens for what is
    /// selected already, and the press selects nothing (symbols-devices.md section E).
    /// </summary>
    private void OnRightPressed(CadPointerEventArgs e)
    {
        if (Editor is not { } editor)
        {
            return;
        }

        if (editor.ActiveTool is SelectTool { IsInGesture: true })
        {
            editor.Cancel(); // the other button during a drag ends it, as Esc does
            RefreshPointerStatus();
            return;
        }

        var running = Host?.ActiveCommand;
        var placing = editor.ActiveTool is PlaceSymbolTool;
        if (Host is not { } host || (!placing && editor.ActiveTool is not SelectTool) || (running is not null && running != "SELECT"))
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

        if (!placing && !editor.IsSelectedAt(e.WorldPoint))
        {
            editor.PointerDown(e.WorldPoint);
            editor.PointerUp(e.WorldPoint);
        }

        editor.ContextPoint = e.WorldPoint; // Add bend / Remove bend act where the menu was opened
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
        "Shift+Del" => new KeyGesture(Key.Delete, KeyModifiers.Shift),
        "Ctrl+C" => new KeyGesture(Key.C, KeyModifiers.Control),
        "Ctrl+X" => new KeyGesture(Key.X, KeyModifiers.Control),
        "Ctrl+V" => new KeyGesture(Key.V, KeyModifiers.Control),
        "Ctrl+E" => new KeyGesture(Key.E, KeyModifiers.Control),
        "Ctrl+8" => new KeyGesture(Key.D8, KeyModifiers.Control),
        _ => null,
    };

    private void OnReleased(object? sender, CadPointerEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left)
        {
            Editor?.PointerUp(e.WorldPoint, Modifiers(e));
            ShowPointerStatus(e.WorldPoint); // a finished move or wire leaves no Δ or length behind
        }
    }
}
