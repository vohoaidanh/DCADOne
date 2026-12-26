// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Dcad.Canvas.Avalonia;
using Dcad.Core;
using Dcad.Modules.Library.PartEditor.Editor;

namespace Dcad.Modules.Library.PartEditor.Views;

/// <summary>CR-52 b: the symbol editor's view - layout, the canvas it shares with the part editor, and the drag of a point from the
/// list onto the drawing. Every decision is in the <see cref="PartEditorViewModel"/>.</summary>
public sealed partial class SymbolEditorView : UserControl, IDisposable
{
    private readonly EditorCanvas _canvas;
    private PartEditorViewModel? _viewModel;

    public SymbolEditorView()
    {
        InitializeComponent();
        AddHandler(KeyDownEvent, OnKeyDown, handledEventsToo: false);
        _canvas = new EditorCanvas(Canvas, PointerText, ZoomText);
        RowDrag.Attach<SymbolPointRow>(PointList, row => _viewModel?.DragTextOf(row), e => _viewModel?.ShowError(e.Message));
        DragDrop.SetAllowDrop(Canvas, true);
        Canvas.AddHandler(DragDrop.DragOverEvent, (_, e) =>
            e.DragEffects = _viewModel?.PointDragOver(e.DataTransfer.TryGetText(), WorldAt(e)) == true ? DragDropEffects.Copy : DragDropEffects.None);
        Canvas.AddHandler(DragDrop.DragLeaveEvent, (_, _) => _viewModel?.PointDragLeft());
        Canvas.AddHandler(DragDrop.DropEvent, (_, e) =>
            e.DragEffects = _viewModel?.PointDropped(e.DataTransfer.TryGetText(), WorldAt(e)) == true ? DragDropEffects.Copy : DragDropEffects.None);
    }

    public void Dispose()
    {
        if (_viewModel is not null)
        {
            _viewModel.ImportSvgRequested -= OnImportSvgRequested;
            _canvas.ViewModel = null;
            _viewModel.Dispose();
            _viewModel = null;
        }
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_viewModel is not null)
        {
            _viewModel.ImportSvgRequested -= OnImportSvgRequested;
        }

        _viewModel = DataContext as PartEditorViewModel;
        _canvas.ViewModel = _viewModel;
        if (_viewModel is not null)
        {
            _viewModel.ImportSvgRequested += OnImportSvgRequested;
        }
    }

    private Point2 WorldAt(DragEventArgs e)
    {
        var at = e.GetPosition(Canvas);
        return Canvas.Viewport.ScreenToWorld(new Point2(at.X, at.Y));
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (_canvas.KeyDown(e))
        {
            e.Handled = true;
            return;
        }

        var textBox = e.Source as TextBox ?? (e.Source as Visual)?.FindAncestorOfType<TextBox>();
        if (e.Key == Key.Enter && textBox is { IsReadOnly: false })
        {
            BindingOperations.GetBindingExpressionBase(textBox, TextBox.TextProperty)?.UpdateSource();
            e.Handled = true;
        }
    }

    private void OnDuplicate(object? sender, RoutedEventArgs e) => BackgroundTask.Run(_viewModel?.SaveAsAsync());

    private void OnImportSvgRequested(object? sender, EventArgs e) => BackgroundTask.Run(ImportAsync());

    private async Task ImportAsync()
    {
        if (await SvgFile.PickAsync(this, text => _viewModel?.ShowError(text)).ConfigureAwait(true) is { } file)
        {
            _viewModel?.ImportSvg(file.Bytes);
        }
    }
}
