// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;

namespace Dcad.Modules.Schematic.Navigation;

/// <summary>The Project tab: double-click a sheet to open it, a device to place one of its symbols on the active sheet.</summary>
public sealed partial class ProjectTabView : UserControl
{
    public ProjectTabView()
    {
        InitializeComponent();
        SheetList.DoubleTapped += (_, e) => Tree?.OpenSheetCommand.Execute(PlacementDrag.RowAt<SheetItem>(e));
        DeviceList.DoubleTapped += (_, e) => Tree?.PlaceDeviceCommand.Execute(PlacementDrag.RowAt<DeviceItem>(e));
        DeviceList.KeyDown += (_, e) =>
        {
            if (e.Key is Avalonia.Input.Key.Enter && Tree?.SelectedDevice is { } device)
            {
                Tree.PlaceDeviceCommand.Execute(device);
                e.Handled = true;
            }
        };
        DeviceList.Tapped += (_, e) =>
        {
            if (PlacementDrag.RowAt<DeviceItem>(e) is { } device && device.StatusGlyph == "○")
            {
                Tree?.PlaceDeviceCommand.Execute(device);
            }
        };
        PlacementDrag.Attach<DeviceItem>(DeviceList, d => PlacementDrag.TextOf(d.Id), m => Tree?.ReportProblem(m));
    }

    private ProjectTabViewModel? Tree => DataContext as ProjectTabViewModel;
}
