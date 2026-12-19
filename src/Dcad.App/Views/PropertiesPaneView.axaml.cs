// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.Specialized;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Dcad.App.ViewModels;

namespace Dcad.App.Views;

/// <summary>
/// The Properties panel's content (M5-T8); all behaviour is in <see cref="ViewModels.PropertiesViewModel"/>.
/// Text fields commit on focus loss and also on Enter, so an edit is not lost when the user picks something
/// else on a canvas that does not take keyboard focus.
/// </summary>
public sealed partial class PropertiesPaneView : UserControl
{
    private PropertiesViewModel? _shown;
    private bool _isPending;

    public PropertiesPaneView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => Follow(DataContext as PropertiesViewModel);
        AddHandler(KeyDownEvent, OnKeyDown, handledEventsToo: false);
    }

    private void Follow(PropertiesViewModel? viewModel)
    {
        if (_shown is not null)
        {
            _shown.Sections.CollectionChanged -= OnSectionsChanged;
        }

        _shown = viewModel;
        if (viewModel is not null)
        {
            viewModel.Sections.CollectionChanged += OnSectionsChanged;
        }

        ShowSections();
    }

    /// <summary>The rows follow once the page has shown the selection and the mouse has been answered: laying them out is the slow part of
    /// a pick, and several changes in one go are laid out once.</summary>
    private void OnSectionsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (!_isPending)
        {
            _isPending = true;
            Dispatcher.UIThread.Post(ShowSections, DispatcherPriority.Background);
        }
    }

    private void ShowSections()
    {
        _isPending = false;
        SectionList.ItemsSource = _shown?.Sections.ToList();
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
