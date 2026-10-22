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
    public SheetView()
    {
        InitializeComponent();
        Canvas.CadPointerPressed += OnPressed;
        Canvas.CadPointerMoved += (_, e) => Editor?.PointerMove(e.WorldPoint);
        Canvas.CadPointerReleased += OnReleased;
        Canvas.CadCancelRequested += (_, _) => Editor?.Cancel();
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
                Editor?.Cancel();
                break;
        }
    }

    private void OnReleased(object? sender, CadPointerEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left)
        {
            Editor?.PointerUp(e.WorldPoint);
        }
    }
}
