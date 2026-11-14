// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Dcad.Canvas.Avalonia;
using Dcad.Modules.Library.PartEditor.Editor;

namespace Dcad.Modules.Library.PartEditor.Views;

/// <summary>
/// The part editor's view (PE-03): layout only. Enter commits a text field (as focus loss does), a click on a check
/// opens its field, and the view model is disposed with the tab (the shell disposes the content when the tab closes).
/// </summary>
public sealed partial class PartEditorView : UserControl, IDisposable
{
    private PartEditorViewModel? _viewModel;

    public PartEditorView()
    {
        InitializeComponent();
        AddHandler(KeyDownEvent, OnKeyDown, handledEventsToo: false);
        ChecksList.SelectionChanged += OnCheckChosen;
        Canvas.CadPointerPressed += OnCanvasPressed;
        Canvas.CadPointerMoved += (_, e) => PointerText.Text = string.Create(CultureInfo.InvariantCulture, $"X {e.WorldPoint.X:0.##}  Y {e.WorldPoint.Y:0.##}");
        Canvas.ViewportSized += (_, _) => Fit();
        Canvas.PropertyChanged += (_, e) =>
        {
            if (e.Property == CadCanvasControl.ViewportProperty && _viewModel is not null)
            {
                _viewModel.Interaction.Viewport = Canvas.Viewport;
            }
        };
    }

    public void Dispose()
    {
        if (_viewModel is not null)
        {
            _viewModel.FocusRequested -= OnFocusRequested;
            _viewModel.FitRequested -= OnFitRequested;
            _viewModel.Dispose();
            _viewModel = null;
        }
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_viewModel is not null)
        {
            _viewModel.FocusRequested -= OnFocusRequested;
            _viewModel.FitRequested -= OnFitRequested;
        }

        _viewModel = DataContext as PartEditorViewModel;
        if (_viewModel is not null)
        {
            _viewModel.FocusRequested += OnFocusRequested;
            _viewModel.FitRequested += OnFitRequested;
            Fit();
        }
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.D9 && e.KeyModifiers == KeyModifiers.Control)
        {
            Fit();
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

    private void OnCheckChosen(object? sender, SelectionChangedEventArgs e)
    {
        if (ChecksList.SelectedItem is CheckRow row && _viewModel is not null)
        {
            _viewModel.GoToCheckCommand.Execute(row);
            ChecksList.SelectedItem = null;
        }
    }

    // After the selection showed its sections they are laid out; then the control tagged with the field's key takes focus.
    private void OnFocusRequested(object? sender, string field) =>
        Dispatcher.UIThread.Post(() => PropertiesPane.GetVisualDescendants().OfType<Control>().FirstOrDefault(c => Equals(c.Tag, field) && c.IsVisible)?.Focus());

    private void OnFitRequested(object? sender, EventArgs e) => Dispatcher.UIThread.Post(Fit);

    /// <summary>CE-03: the drawing fitted with a margin (Ctrl+9, a function shown, the canvas sized).</summary>
    private void Fit()
    {
        if (_viewModel is null || Canvas.Viewport.ScreenWidth <= 0 || Canvas.Viewport.ScreenHeight <= 0)
        {
            return;
        }

        Canvas.Viewport = Canvas.Viewport.FitToRect(ComponentScene.Extent(_viewModel.Scene));
    }

    private void OnCanvasPressed(object? sender, CadPointerEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left && _viewModel is not null)
        {
            // About 6 screen pixels around the pointer.
            _viewModel.CanvasClicked(e.WorldPoint, 6 / Math.Max(Canvas.Viewport.Zoom, 0.01));
        }
    }

    private void OnDuplicate(object? sender, RoutedEventArgs e) => _ = _viewModel?.SaveAsAsync();
}
