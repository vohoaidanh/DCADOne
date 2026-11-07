// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Dcad.Modules.Schematic.Pages;

namespace Dcad.Modules.Schematic.Navigation;

/// <summary>SC-NAV-03: double-click = New device with the part; a press that moves = drag it onto a page.</summary>
public sealed partial class PartsTabView : UserControl
{
    private readonly SchematicPages? _pages;

    public PartsTabView()
    {
        InitializeComponent();
        PartList.SelectionChanged += (_, _) =>
        {
            if (PartList.SelectedItem is PartItem part && (PartList.IsFocused || PartList.IsPointerOver))
            {
                Parts?.PlacePartCommand.Execute(part);
            }
        };
        PartList.Tapped += (_, e) =>
        {
            if (PlacementDrag.RowAt<PartItem>(e) is { } part)
            {
                Parts?.PlacePartCommand.Execute(part);
            }
        };
        PartList.DoubleTapped += (_, e) => Parts?.PlacePartCommand.Execute(PlacementDrag.RowAt<PartItem>(e));
        PartList.KeyDown += (_, e) =>
        {
            if (e.Key is Avalonia.Input.Key.Enter && Parts?.SelectedPart is { } part)
            {
                Parts.PlacePartCommand.Execute(part);
                e.Handled = true;
            }
        };
        PlacementDrag.Attach<PartItem>(PartList, p => PlacementDrag.TextOf(p.Id), m => Parts?.ReportProblem(m));
    }

    public PartsTabView(SchematicPages pages)
        : this()
    {
        ArgumentNullException.ThrowIfNull(pages);
        _pages = pages;
    }

    private PartsTabViewModel? Parts => DataContext as PartsTabViewModel;

    // The pages live as long as the host: only a view on screen stays subscribed.
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (_pages is not null)
        {
            _pages.LibraryRequested += OnLibraryRequested;
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        if (_pages is not null)
        {
            _pages.LibraryRequested -= OnLibraryRequested;
        }
    }

    // Posted: a command typed in the input box is still closing it, and the box would take the focus back.
    private void OnLibraryRequested(object? sender, EventArgs e) => Dispatcher.UIThread.Post(() => SearchBox.Focus());
}
