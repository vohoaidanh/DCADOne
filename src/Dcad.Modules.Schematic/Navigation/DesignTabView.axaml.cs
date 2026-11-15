// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using Dcad.Canvas.Avalonia;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Schematic.Navigation;

/// <summary>
/// The Devices navigator's view (SC-NAV-02, CR-10): a click on a device selects it, a double-click opens it; a click on a
/// piece shows it (placed) or puts it in hand (free); a free role piece or a whole device is dragged onto a page.
/// </summary>
public sealed partial class DesignTabView : UserControl
{
    public DesignTabView()
    {
        InitializeComponent();

        SignalList.DoubleTapped += (_, e) =>
        {
            if (RowDrag.RowAt<DesignSignalNode>(e) is { } signal)
            {
                Tab?.HighlightSignalCommand.Execute(signal);
            }
        };

        GroupList.Tapped += (_, e) =>
        {
            if (Tab is not { } tab)
            {
                return;
            }

            switch ((e.Source as Avalonia.StyledElement)?.DataContext)
            {
                case DesignFunctionNode piece:
                    tab.OpenFunctionCommand.Execute(piece);
                    break;
                case DesignDeviceNode device when !IsChevron(e):
                    tab.SelectedDevice = device;
                    break;
            }
        };
        GroupList.DoubleTapped += (_, e) =>
        {
            if (RowDrag.RowAt<DesignDeviceNode>(e) is { HasPieces: true } device && !IsChevron(e))
            {
                device.IsExpanded = !device.IsExpanded;
            }
        };

        // MD-02, CR-10: a free contact goes onto a page by dragging it; a device row drags the device (its next piece).
        PlacementDrag.Attach<DesignFunctionNode>(GroupList, f => f.CanDrag ? PlacementText.Of(f.Device, f.Role) : null, m => Tab?.ReportProblem(m));
        PlacementDrag.Attach<DesignDeviceNode>(GroupList, d => PlacementText.Of(d.Id), m => Tab?.ReportProblem(m));
    }

    private DesignTabViewModel? Tab => DataContext as DesignTabViewModel;

    private static bool IsChevron(TappedEventArgs e) =>
        e.Source is Avalonia.Visual visual && visual.FindAncestorOfType<Avalonia.Controls.Primitives.ToggleButton>(includeSelf: true) is not null;
}
