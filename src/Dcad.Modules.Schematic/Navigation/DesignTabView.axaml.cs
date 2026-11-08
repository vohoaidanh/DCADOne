// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;

namespace Dcad.Modules.Schematic.Navigation;

/// <summary>
/// The Design tab view (SC-NAV-02): sub-tabs Devices and Signals.
/// </summary>
public sealed partial class DesignTabView : UserControl
{
    public DesignTabView()
    {
        InitializeComponent();

        SignalList.DoubleTapped += (_, e) =>
        {
            if (PlacementDrag.RowAt<DesignSignalNode>(e) is { } signal)
            {
                Tab?.HighlightSignalCommand.Execute(signal);
            }
        };

        PlacementDrag.Attach<DesignDeviceNode>(this, d => PlacementDrag.TextOf(d.Id), m => Tab?.ReportProblem(m));
    }

    private DesignTabViewModel? Tab => DataContext as DesignTabViewModel;
}

