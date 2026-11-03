// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
using Avalonia.Threading;
using Dcad.Modules.Schematic.Pages;

namespace Dcad.Modules.Schematic.Navigation;

/// <summary>SC-NAV-03: double-click = New device with the part; a press that moves = drag it onto a page.</summary>
public sealed partial class PartsTabView : UserControl
{
    public PartsTabView()
    {
        InitializeComponent();
        PartList.DoubleTapped += (_, e) => Parts?.NewDevice(PlacementDrag.RowAt<PartItem>(e));
        PlacementDrag.Attach<PartItem>(PartList, p => PlacementDrag.TextOf(p.Id), m => Parts?.ReportProblem(m));
    }

    public PartsTabView(SchematicPages pages)
        : this()
    {
        ArgumentNullException.ThrowIfNull(pages);

        // Posted: a command typed in the input box is still closing it, and the box would take the focus back.
        pages.LibraryRequested += (_, _) => Dispatcher.UIThread.Post(() => SearchBox.Focus());
    }

    private PartsTabViewModel? Parts => DataContext as PartsTabViewModel;
}
