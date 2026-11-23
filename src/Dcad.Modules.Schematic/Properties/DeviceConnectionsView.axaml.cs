// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
using Avalonia.Input;

namespace Dcad.Modules.Schematic.Properties;

/// <summary>D-109: a page of the Properties dialog (see its view model).</summary>
public sealed partial class DeviceConnectionsView : UserControl
{
    public DeviceConnectionsView() => InitializeComponent();

    private void OnDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (DataContext is DeviceLinksViewModel model)
        {
            var command = model.GoToWireCommand;
            if (command.CanExecute(null))
            {
                command.Execute(null);
            }
        }
    }
}
