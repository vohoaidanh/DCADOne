// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Interactivity;

namespace Dcad.Modules.Schematic.Devices;

/// <summary>The New device dialog (D-74); closes itself once its <see cref="NewDeviceViewModel"/> created the device,
/// or when it asks for the Part selection dialog (the caller then opens it and shows this dialog again).</summary>
public sealed partial class NewDeviceDialog : Window
{
    /// <summary>The part line is dimmed while no part is chosen.</summary>
    public static readonly IValueConverter PartOpacity = new FuncValueConverter<bool, double>(has => has ? 1.0 : 0.6);

    private NewDeviceViewModel? _viewModel;

    public NewDeviceDialog() => InitializeComponent();

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        if (_viewModel?.HasPart == true)
        {
            TagBox.Focus();
        }
        else
        {
            ChooseButton.Focus();
        }
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        Detach();
        _viewModel = DataContext as NewDeviceViewModel;
        if (_viewModel is not null)
        {
            _viewModel.Created += OnDone;
            _viewModel.PartRequested += OnDone;
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        Detach();
    }

    private void Detach()
    {
        if (_viewModel is not null)
        {
            _viewModel.Created -= OnDone;
            _viewModel.PartRequested -= OnDone;
        }
    }

    private void OnDone(object? sender, EventArgs e) => Close();

    private void OnCancel(object? sender, RoutedEventArgs e) => Close();
}
