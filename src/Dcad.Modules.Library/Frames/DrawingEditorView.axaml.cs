// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
using Avalonia.Input;
using Dcad.Canvas.Avalonia;
using Dcad.Core;
using Dcad.Modules.Library.PlotFrames.Editor;

namespace Dcad.Modules.Library.Frames;

/// <summary>The view of an editor of drawn elements (a plot frame, a title block): the drawing on a canvas and the Properties column. It
/// only keeps the drawing fitted in the window, binds the canvas to the drawing controller (<see cref="DrawingCanvasBinding"/>) and tells a
/// field when its text is to be taken; every decision is in the <see cref="DrawingEditorViewModel"/>.</summary>
public sealed partial class DrawingEditorView : UserControl, IDisposable
{
    private DrawingEditorViewModel? _viewModel;
    private DrawingCanvasBinding? _binding;
    private bool _wasSelecting;

    public DrawingEditorView()
    {
        InitializeComponent();
        Canvas.ViewportSized += (_, _) => Fit();
        Canvas.CadPointerPressed += (_, e) =>
        {
            if (e.ClickCount == 1)
            {
                _wasSelecting = _viewModel?.IsSelecting == true; // heard before the drawing takes the press
            }
        };
        Canvas.DoubleTapped += (_, e) =>
        {
            if (_wasSelecting && _viewModel?.IsSelecting == true) // not the double click that put a title block down or ended a line
            {
                _viewModel.OpenAt(WorldAt(e.GetPosition(Canvas)));
            }
        };
        StructureList.DoubleTapped += (_, e) =>
        {
            if (RowDrag.RowAt<StructureNode>(e) is { ItemId: { } id })
            {
                _viewModel?.OpenItem(id);
            }
        };
        DragDrop.SetAllowDrop(Canvas, true);
        Canvas.AddHandler(DragDrop.DragOverEvent, (_, e) =>
            e.DragEffects = _viewModel?.DragOver(TitleBlockGalleryView.BlockIdOf(e.DataTransfer.TryGetText()), WorldAt(e.GetPosition(Canvas))) == true ? DragDropEffects.Copy : DragDropEffects.None);
        Canvas.AddHandler(DragDrop.DragLeaveEvent, (_, _) => _viewModel?.DragLeft());
        Canvas.AddHandler(DragDrop.DropEvent, (_, e) =>
            e.DragEffects = _viewModel?.Drop(TitleBlockGalleryView.BlockIdOf(e.DataTransfer.TryGetText()), WorldAt(e.GetPosition(Canvas))) == true ? DragDropEffects.Copy : DragDropEffects.None);
    }

    public void Dispose()
    {
        _binding?.Dispose();
        _binding = null;
    }

    protected override void OnDetachedFromVisualTree(Avalonia.VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        Dispose();
    }

    protected override void OnAttachedToVisualTree(Avalonia.VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (_binding is null && _viewModel is not null)
        {
            _binding = new DrawingCanvasBinding(Canvas, _viewModel.Drawing, _viewModel.Interaction);
        }

        _viewModel?.OnShown(); // the libraries may have changed while the tab was away
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_viewModel is not null)
        {
            _viewModel.FitRequested -= OnFitRequested;
        }

        _binding?.Dispose();
        _binding = null;
        _viewModel = DataContext as DrawingEditorViewModel;
        if (_viewModel is not null)
        {
            _viewModel.FitRequested += OnFitRequested;
            _binding = new DrawingCanvasBinding(Canvas, _viewModel.Drawing, _viewModel.Interaction);
            Fit();
        }
    }

    private Point2 WorldAt(Avalonia.Point at) => Canvas.Viewport.ScreenToWorld(new Point2(at.X, at.Y));

    private void OnFitRequested(object? sender, EventArgs e) => Fit();

    private void Fit()
    {
        if (_viewModel is null || Canvas.Viewport.ScreenWidth <= 0 || Canvas.Viewport.ScreenHeight <= 0)
        {
            return;
        }

        var extent = _viewModel.Extent;
        const double Room = 12;
        Canvas.Viewport = Canvas.Viewport.FitToRect(new Rect2(extent.MinX - Room, extent.MinY - Room, extent.MaxX + Room, extent.MaxY + Room));
    }

    private void OnFieldAction(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (sender is Control { DataContext: FieldViewModel field })
        {
            field.Run();
        }
    }

    private void OnFieldLostFocus(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => Commit(sender);

    private void OnFieldKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            Commit(sender);
            e.Handled = true;
        }
    }

    private static void Commit(object? sender)
    {
        if (sender is Control { DataContext: FieldViewModel field })
        {
            field.Commit();
        }
    }
}
