// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Engine.Devices;
using Dcad.Modules.Schematic.Navigation;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>What a Quick insert row puts in hand (DP-01).</summary>
public enum QuickInsertKind
{
    Device,
    Symbol,
    Part,
}

/// <summary>One row of Quick insert: its kind's glyph, its name, what it is, and what it places.</summary>
public sealed record QuickInsertRow(QuickInsertKind Kind, string Name, string Detail, object Key)
{
    public string Glyph => Kind switch
    {
        QuickInsertKind.Device => "○",
        QuickInsertKind.Symbol => "◇",
        _ => "●",
    };
}

/// <summary>
/// DP-01 Quick insert (<c>INSERT</c>, key I or Insert): a search box at the cursor that puts anything placeable in hand.
/// Rows: devices not fully placed whose tag starts with the text, then symbols, then parts (inside a group: the name
/// starts with the text, then contains it, then by name; LB-05 terms, <c>key:value</c> included), ten at most. Empty
/// text lists the last five placements of the session. Enter takes the row (device: PD, symbol: SF-03, part: SY-19),
/// Tab completes the text to its name, Esc closes and leaves the running tool as it was.
/// </summary>
public sealed partial class QuickInsertViewModel : ObservableObject
{
    public const int MaxRows = 10;
    public const int MaxRecent = 5;

    private readonly IUiHost _host;
    private readonly IReadOnlyList<QuickInsertRow> _devices;
    private readonly IReadOnlyList<(QuickInsertRow Row, CatalogRow Source)> _symbols;
    private readonly IReadOnlyList<(QuickInsertRow Row, CatalogRow Source)> _parts;

    [ObservableProperty]
    private string _text = string.Empty;

    [ObservableProperty]
    private int _selectedIndex;

    public QuickInsertViewModel(IUiHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        _host = host;
        var store = host.Store ?? throw new InvalidOperationException("Quick insert needs an open project.");
        var document = store.Current;
        var catalog = store.Context.Parts;
        var functions = DeviceFunctions.All(document, catalog);
        var drawn = document.Sheets.Values.SelectMany(s => s.Symbols.Values.Select(v => v.DeviceId)).ToHashSet();
        _devices = [.. document.Devices.Values
            .Where(d => !drawn.Contains(d.Id) || (functions.TryGetValue(d.Id, out var pieces) && pieces.Any(p => p.Role is not null && p.IsFree)))
            .OrderBy(d => d.Tag, StringComparer.OrdinalIgnoreCase)
            .Select(d => new QuickInsertRow(QuickInsertKind.Device, d.Tag, SchematicStrings.QuickInsertNotPlaced, d.Id))];
        _symbols = [.. CatalogRows.Symbols(document, catalog).Select(r => (new QuickInsertRow(QuickInsertKind.Symbol, r.Title, SchematicStrings.QuickInsertSymbol, r.Key), r))];
        _parts = [.. CatalogRows.Parts(document, catalog, host.Library).Select(r => (new QuickInsertRow(QuickInsertKind.Part, r.Title, SchematicStrings.QuickInsertPart, r.Key), r))];
        Refresh();
    }

    /// <summary>The box closed (taken or Esc).</summary>
    public event EventHandler? Closed;

    public ObservableCollection<QuickInsertRow> Rows { get; } = [];

    public QuickInsertRow? Selected => SelectedIndex >= 0 && SelectedIndex < Rows.Count ? Rows[SelectedIndex] : null;

    partial void OnTextChanged(string value) => Refresh();

    partial void OnSelectedIndexChanged(int value) => OnPropertyChanged(nameof(Selected));

    /// <summary>↑ / ↓.</summary>
    public void Move(int by)
    {
        if (Rows.Count > 0)
        {
            SelectedIndex = Math.Clamp(SelectedIndex + by, 0, Rows.Count - 1);
        }
    }

    /// <summary>Tab: the text becomes the selected row's name.</summary>
    public void Complete()
    {
        if (Selected is { } row)
        {
            Text = row.Name;
        }
    }

    /// <summary>Enter or a click: the row goes in hand and the box closes. False with nothing to take.</summary>
    public bool Take(QuickInsertRow? row = null)
    {
        row ??= Selected;
        if (row is null)
        {
            return false;
        }

        var pages = SchematicPages.For(_host);
        switch (row.Key)
        {
            case DeviceId device:
                pages.PlaceDevice(device);
                _host.RepeatWith($"PLACEDEVICE {row.Name}");
                break;
            case SymbolRef symbol:
                pages.PlaceSymbol(symbol);
                break;
            case PartId part:
                pages.PlacePart(part);
                break;
        }

        pages.RememberQuickInsert(row);
        Closed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    /// <summary>Esc: nothing changes.</summary>
    public void Close() => Closed?.Invoke(this, EventArgs.Empty);

    private void Refresh()
    {
        Rows.Clear();
        var text = Text.Trim();
        IEnumerable<QuickInsertRow> rows;
        if (text.Length == 0)
        {
            rows = SchematicPages.For(_host).RecentQuickInserts;
        }
        else
        {
            var terms = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var first = terms[0];
            rows = _devices.Where(d => d.Name.StartsWith(first, StringComparison.OrdinalIgnoreCase))
                .Concat(Ranked(_symbols, terms, first))
                .Concat(Ranked(_parts, terms, first));
        }

        foreach (var row in rows.Take(MaxRows))
        {
            Rows.Add(row);
        }

        SelectedIndex = Rows.Count > 0 ? 0 : -1;
        OnPropertyChanged(nameof(Selected));
    }

    private static IEnumerable<QuickInsertRow> Ranked(IReadOnlyList<(QuickInsertRow Row, CatalogRow Source)> rows, string[] terms, string first) =>
        rows.Where(r => terms.All(r.Source.Matches))
            .OrderBy(r => r.Row.Name.StartsWith(first, StringComparison.OrdinalIgnoreCase) ? 0 : r.Row.Name.Contains(first, StringComparison.OrdinalIgnoreCase) ? 1 : 2)
            .ThenBy(r => r.Row.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(r => r.Row);
}
