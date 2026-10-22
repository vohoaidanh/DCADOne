// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace Dcad.App.Views;

/// <summary>
/// The Properties panel's content (M5-T8); all behaviour is in <see cref="ViewModels.PropertiesViewModel"/>.
/// Text fields commit on focus loss and also on Enter, so an edit is not lost when the user picks something
/// else on a canvas that does not take keyboard focus.
/// </summary>
public sealed partial class PropertiesPaneView : UserControl
{
    public PropertiesPaneView()
    {
        InitializeComponent();
        AddHandler(KeyDownEvent, OnKeyDown, handledEventsToo: false);
    }

    private static void OnKeyDown(object? sender, KeyEventArgs e)
    {
        // The key event's source may be the text box's inner presenter.
        var textBox = e.Source as TextBox ?? (e.Source as Visual)?.FindAncestorOfType<TextBox>();
        if (e.Key == Key.Enter && textBox is { IsReadOnly: false })
        {
            BindingOperations.GetBindingExpressionBase(textBox, TextBox.TextProperty)?.UpdateSource();
            e.Handled = true;
        }
    }
}
