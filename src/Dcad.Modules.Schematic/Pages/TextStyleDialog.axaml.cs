// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>The Text properties dialog (CR-21, CR-22): closes once the view model has a result; Cancel leaves the text as it
/// was. The preview is fitted to the text whenever it or the preview's size changes.</summary>
public sealed partial class TextStyleDialog : Window
{
    private TextStyleViewModel? _viewModel;

    public TextStyleDialog()
    {
        InitializeComponent();
        Opened += (_, _) => HeightBox.Focus();
        Preview.ViewportSized += (_, _) => FitPreview(); // the canvas knows its size: fit the text in it
        DataContextChanged += (_, _) =>
        {
            if (_viewModel is not null)
            {
                _viewModel.Accepted -= OnAccepted;
                _viewModel.PropertyChanged -= OnViewModelChanged;
            }

            _viewModel = DataContext as TextStyleViewModel;
            if (_viewModel is not null)
            {
                _viewModel.Accepted += OnAccepted;
                _viewModel.PropertyChanged += OnViewModelChanged;
                FitPreview();
            }
        };
    }

    private void OnAccepted(object? sender, EventArgs e) => Close();

    private void OnViewModelChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(TextStyleViewModel.PreviewScene))
        {
            FitPreview();
        }
    }

    private void FitPreview()
    {
        if (_viewModel is not null && Preview.Viewport.ScreenWidth > 0 && Preview.Viewport.ScreenHeight > 0)
        {
            Preview.Viewport = Preview.Viewport.FitToRect(_viewModel.PreviewExtent, 0.1);
        }
    }

    private void OnCancel(object? sender, RoutedEventArgs e) => Close();
}
