// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
using Avalonia.Input;
using Dcad.Core;

namespace Dcad.Modules.Library.PlotFrames.Editor;

/// <summary>The plot frame editor's view: the page on a canvas and the Properties column. It only keeps the page fitted in the window and
/// tells a field when its text is to be taken; every decision is in <see cref="PlotFrameEditorViewModel"/>.</summary>
public sealed partial class PlotFrameEditorView : UserControl
{
    private PlotFrameEditorViewModel? _viewModel;

    public PlotFrameEditorView()
    {
        InitializeComponent();
        Canvas.ViewportSized += (_, _) => Fit();
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_viewModel is not null)
        {
            _viewModel.FitRequested -= OnFitRequested;
        }

        _viewModel = DataContext as PlotFrameEditorViewModel;
        if (_viewModel is not null)
        {
            _viewModel.FitRequested += OnFitRequested;
            Fit();
        }
    }

    private void OnFitRequested(object? sender, EventArgs e) => Fit();

    private void Fit()
    {
        if (_viewModel is null || Canvas.Viewport.ScreenWidth <= 0 || Canvas.Viewport.ScreenHeight <= 0)
        {
            return;
        }

        var format = _viewModel.Frame.Format;
        const double Room = 12;
        Canvas.Viewport = Canvas.Viewport.FitToRect(new Rect2(-Room, -Room, format.WidthMm + Room, format.HeightMm + Room));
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
        if (sender is Control { DataContext: FrameFieldViewModel field })
        {
            field.Commit();
        }
    }
}
