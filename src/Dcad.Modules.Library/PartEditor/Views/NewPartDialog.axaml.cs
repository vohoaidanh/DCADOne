// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
using Dcad.Modules.Library.PartEditor.Editor;

namespace Dcad.Modules.Library.PartEditor.Views;

/// <summary>The New part dialog (PE-01, CR-52 c): closes when its view model is done; the same view model may be shown again (a symbol
/// was drawn meanwhile). Every decision is in <see cref="NewPartViewModel"/>.</summary>
public sealed partial class NewPartDialog : Window
{
    private NewPartViewModel? _viewModel;

    public NewPartDialog() => InitializeComponent();

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_viewModel is not null)
        {
            _viewModel.Closed -= OnDone;
        }

        _viewModel = DataContext as NewPartViewModel;
        if (_viewModel is not null)
        {
            _viewModel.Closed += OnDone;
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        if (_viewModel is not null)
        {
            _viewModel.Closed -= OnDone;
        }
    }

    private void OnDone(object? sender, EventArgs e) => Close();
}
