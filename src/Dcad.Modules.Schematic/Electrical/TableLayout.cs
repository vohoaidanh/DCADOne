// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Schematic.Electrical;

/// <summary>A table's columns as the user left them: the hidden ones, their order and widths, by column key.</summary>
public sealed record TableLayoutState
{
    public List<string> Hidden { get; init; } = [];

    public List<string> Order { get; init; } = [];

    public Dictionary<string, double> Widths { get; init; } = [];
}

/// <summary>
/// CR-31: a project table's columns the way the user wants them - a column chooser (a check box per column and *Default
/// layout*), and the hidden columns, their order and widths remembered per table in the module's settings
/// (<c>table.&lt;id&gt;.layout</c>). One helper for every table: a table names its columns by report key and attaches.
/// </summary>
public sealed class TableLayout
{
    private readonly DataGrid _grid;
    private readonly string _key;
    private readonly IModuleSettings _settings;
    private readonly Panel _choices;
    private readonly IReadOnlyList<string?> _keys;
    private readonly List<(DataGridLength Width, bool Visible)> _defaults;
    private bool _applying;

    private TableLayout(DataGrid grid, string tableId, IReadOnlyList<string?> keys, IModuleSettings settings, Panel choices)
    {
        _grid = grid;
        _key = SettingsKey(tableId);
        _settings = settings;
        _choices = choices;
        _keys = keys;
        _defaults = [.. grid.Columns.Select(c => (c.Width, c.IsVisible))];
    }

    /// <summary>The settings key of a table's layout.</summary>
    public static string SettingsKey(string tableId) => $"table.{tableId}.layout";

    /// <summary>Gives <paramref name="grid"/> (its columns named by <paramref name="keys"/>, left to right; null = a column kept
    /// as it is, such as a status icon) the layout stored for <paramref name="tableId"/>, fills <paramref name="choices"/> with
    /// the column chooser and keeps what the user changes.</summary>
    public static TableLayout Attach(DataGrid grid, string tableId, IReadOnlyList<string?> keys, IModuleSettings settings, Panel choices)
    {
        ArgumentNullException.ThrowIfNull(grid);
        ArgumentNullException.ThrowIfNull(keys);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(choices);
        var layout = new TableLayout(grid, tableId, keys, settings, choices);
        layout.Apply(settings.Get(layout._key, new TableLayoutState()));
        grid.ColumnReordered += (_, _) => layout.Save();
        grid.DetachedFromVisualTree += (_, _) => layout.Save(); // widths: kept when the tab goes, not on every drag step
        return layout;
    }

    /// <summary>The layout as it is now.</summary>
    public TableLayoutState Current() => new()
    {
        Hidden = [.. Columns().Where(c => !c.Column.IsVisible).Select(c => c.Key)],
        Order = [.. Columns().OrderBy(c => c.Column.DisplayIndex).Select(c => c.Key)],
        Widths = Columns().Where(c => c.Column.Width.IsAbsolute)
            .ToDictionary(c => c.Key, c => c.Column.ActualWidth > 0 ? c.Column.ActualWidth : c.Column.Width.Value),
    };

    /// <summary>Shows or hides the column <paramref name="key"/> (the chooser's check box) and keeps it.</summary>
    public void SetVisible(string key, bool visible)
    {
        if (Columns().FirstOrDefault(c => c.Key == key).Column is not { } column
            || (!visible && Columns().Count(c => c.Column.IsVisible) <= 1))
        {
            return; // unknown, or the last visible column: a table always shows one
        }

        column.IsVisible = visible;
        Save();
    }

    /// <summary>*Default layout*: the columns as the table defines them; the stored layout is dropped.</summary>
    public void Reset()
    {
        _applying = true;
        try
        {
            for (var i = 0; i < _grid.Columns.Count && i < _defaults.Count; i++)
            {
                _grid.Columns[i].Width = _defaults[i].Width;
                _grid.Columns[i].IsVisible = _defaults[i].Visible;
                _grid.Columns[i].DisplayIndex = i;
            }
        }
        finally
        {
            _applying = false;
        }

        _settings.Write(_key, null);
        FillChoices();
    }

    private IEnumerable<(string Key, DataGridColumn Column)> Columns() =>
        _grid.Columns.Take(_keys.Count).Select((c, i) => (Key: _keys[i], Column: c)).Where(c => c.Key is not null).Select(c => (c.Key!, c.Column));

    private void Apply(TableLayoutState state)
    {
        _applying = true;
        try
        {
            var columns = Columns().ToDictionary(c => c.Key, c => c.Column);
            foreach (var (key, column) in columns)
            {
                column.IsVisible = !state.Hidden.Contains(key);
                if (state.Widths.TryGetValue(key, out var width) && width > 8 && column.Width.IsAbsolute)
                {
                    column.Width = new DataGridLength(width);
                }
            }

            // The stored order first, then any column the table has gained since; the slots of the keyed columns are shared
            // out in that order (a column kept as it is stays where it is).
            var order = state.Order.Where(columns.ContainsKey).Concat(columns.Keys.Where(k => !state.Order.Contains(k))).ToList();
            var slots = columns.Values.Select(c => c.DisplayIndex).Order().ToList();
            for (var i = 0; i < order.Count; i++)
            {
                columns[order[i]].DisplayIndex = slots[i];
            }

            if (columns.Values.All(c => !c.IsVisible))
            {
                columns.Values.First().IsVisible = true; // never a table with no column
            }
        }
        finally
        {
            _applying = false;
        }

        FillChoices();
    }

    private void FillChoices()
    {
        _choices.Children.Clear();
        foreach (var (key, column) in Columns().OrderBy(c => c.Column.DisplayIndex))
        {
            var choice = new CheckBox { Content = column.Header as string ?? key, IsChecked = column.IsVisible };
            choice.IsCheckedChanged += (_, _) =>
            {
                SetVisible(key, choice.IsChecked == true);
                choice.IsChecked = column.IsVisible; // the last column stays checked
            };
            _choices.Children.Add(choice);
        }

        var reset = new Button { Content = SchematicStrings.TableLayoutDefault, Margin = new Avalonia.Thickness(0, 6, 0, 0) };
        reset.Classes.Add("small");
        reset.Click += (_, _) => Reset();
        _choices.Children.Add(reset);
    }

    private void Save()
    {
        if (!_applying)
        {
            _settings.Set(_key, Current());
        }
    }
}
