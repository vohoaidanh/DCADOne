// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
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
    }

    public void Dispose()
    {
        if (_viewModel is not null)
        {
            _viewModel.FocusRequested -= OnFocusRequested;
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
        }

        _viewModel = DataContext as PartEditorViewModel;
        if (_viewModel is not null)
        {
            _viewModel.FocusRequested += OnFocusRequested;
        }
    }

    private static void OnKeyDown(object? sender, KeyEventArgs e)
    {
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

    // After the section was selected its template is laid out; then the control tagged with the field's key takes focus.
    private void OnFocusRequested(object? sender, string field) =>
        Dispatcher.UIThread.Post(() => Tabs.GetVisualDescendants().OfType<Control>().FirstOrDefault(c => Equals(c.Tag, field) && c.IsVisible)?.Focus());

    private void OnDuplicate(object? sender, RoutedEventArgs e) => _ = _viewModel?.SaveAsAsync();
}
