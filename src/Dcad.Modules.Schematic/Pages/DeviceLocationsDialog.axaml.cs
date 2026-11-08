// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Dcad.Modules.Schematic.Pages;

public partial class DeviceLocationsDialog : Window
{
    public DeviceLocationsDialog()
    {
        InitializeComponent();
    }

    private void OnClose(object? sender, RoutedEventArgs e)
    {
        Close(false);
    }

    private void OnRowDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (DataContext is DeviceLocationsViewModel vm)
        {
            vm.GoToCommand.Execute(null);
        }
    }
}

