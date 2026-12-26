// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;

namespace Dcad.Modules.Schematic.Navigation;

/// <summary>The palette's view (CR-55); an item is dragged onto a page like a row of the Devices navigator.</summary>
public sealed partial class PaletteTabView : UserControl
{
    private PaletteViewModel? _palette;

    public PaletteTabView()
    {
        InitializeComponent();
        PlacementDrag.Attach<PaletteItem>(GroupList, i => i.DragText, m => _palette?.ReportProblem(m));
        PlacementDrag.Attach<PaletteItem>(FoundList, i => i.DragText, m => _palette?.ReportProblem(m));
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_palette is not null)
        {
            _palette.FocusRequested -= OnFocusRequested;
        }

        _palette = DataContext as PaletteViewModel;
        if (_palette is not null)
        {
            _palette.FocusRequested += OnFocusRequested;
        }
    }

    private void OnFocusRequested(object? sender, EventArgs e)
    {
        SearchBox.Focus();
        SearchBox.SelectAll();
    }
}
