// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
using Dcad.App.ViewModels;

namespace Dcad.App.Views;

/// <summary>The Project panel: double-click a sheet to open it, a device to place one of its symbols on the active sheet.</summary>
public sealed partial class ProjectPaneView : UserControl
{
    public ProjectPaneView()
    {
        InitializeComponent();
        SheetList.DoubleTapped += (_, _) => Tree?.OpenSheetCommand.Execute(SheetList.SelectedItem as SheetItem);
        DeviceList.DoubleTapped += (_, _) => Tree?.PlaceDeviceCommand.Execute(DeviceList.SelectedItem as DeviceItem);
    }

    private ProjectTreeViewModel? Tree => DataContext as ProjectTreeViewModel;
}
