// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Dcad.Modules.Schematic.Pages;

namespace Dcad.Modules.Schematic.Navigation;

/// <summary>Symbols tab view (CR-07, Step S2): double-click or drag symbol onto sheet to place.</summary>
public sealed partial class SymbolsTabView : UserControl
{
    private readonly SchematicPages? _pages;

    public SymbolsTabView()
    {
        InitializeComponent();
        SymbolList.SelectionChanged += (_, _) =>
        {
            if (SymbolList.SelectedItem is SymbolItem symbol && (SymbolList.IsFocused || SymbolList.IsPointerOver))
            {
                Symbols?.PlaceSymbolCommand.Execute(symbol);
            }
        };
        SymbolList.Tapped += (_, e) =>
        {
            if (PlacementDrag.RowAt<SymbolItem>(e) is { } symbol)
            {
                Symbols?.PlaceSymbolCommand.Execute(symbol);
            }
        };
        SymbolList.DoubleTapped += (_, e) => Symbols?.PlaceSymbolCommand.Execute(PlacementDrag.RowAt<SymbolItem>(e));
        SymbolList.KeyDown += (_, e) =>
        {
            if (e.Key is Avalonia.Input.Key.Enter && Symbols?.SelectedSymbol is { } symbol)
            {
                Symbols.PlaceSymbolCommand.Execute(symbol);
                e.Handled = true;
            }
        };
        PlacementDrag.Attach<SymbolItem>(SymbolList, s => PlacementDrag.TextOf(s.Id), m => Symbols?.ReportProblem(m));
    }

    public SymbolsTabView(SchematicPages pages)
        : this()
    {
        ArgumentNullException.ThrowIfNull(pages);
        _pages = pages;
    }

    private SymbolsTabViewModel? Symbols => DataContext as SymbolsTabViewModel;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (_pages is not null)
        {
            _pages.SymbolsRequested += OnSymbolsRequested;
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        if (_pages is not null)
        {
            _pages.SymbolsRequested -= OnSymbolsRequested;
        }
    }

    private void OnSymbolsRequested(object? sender, EventArgs e) => Dispatcher.UIThread.Post(() => SearchBox.Focus());
}

