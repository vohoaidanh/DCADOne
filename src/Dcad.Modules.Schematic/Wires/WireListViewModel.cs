// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.Immutable;
using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Wires;
using Dcad.Core.Model;
using Dcad.Engine.Reports;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Schematic.Wires;

/// <summary>The columns of the Wires table, in grid order (a paste fills them in this order from the focused cell).</summary>
public enum WireColumn
{
    Number,
    From,
    To,
    Csa,
    Color,
    Type,
    Signal,
    Locked,
}

/// <summary>
/// The Wires table (SC-DOC-03, RP-06): the open project's wires by number (natural order), edited like the Devices table.
/// Every cell edit is one command; *Fill* (Ctrl+Enter) puts one value in a column of every selected row, and a paste of
/// tab-separated text fills from the focused cell - each one <see cref="Transaction"/>, checked first, all or nothing.
/// A filter per column narrows the rows (contains; <c>=x</c> exactly; <c>&gt;x</c> / <c>&lt;x</c> for numbers). From and
/// To select and show the pin's device. Follows the host's open project; one per open tab, released
/// (<see cref="Dispose"/>) when the tab closes.
/// </summary>
public sealed partial class WireListViewModel : ObservableObject, IDisposable, IVisibilityAware
{
    private readonly IUiHost _host;
    private readonly Dictionary<WireId, WireRowViewModel> _rows = [];
    private DocumentStore? _attachedStore;
    private bool _isShown = true;
    private bool _stale;

    [ObservableProperty]
    private string? _lastError;

    [ObservableProperty]
    private string _filterNumber = string.Empty;

    [ObservableProperty]
    private string _filterFrom = string.Empty;

    [ObservableProperty]
    private string _filterTo = string.Empty;

    [ObservableProperty]
    private string _filterCsa = string.Empty;

    [ObservableProperty]
    private string _filterColor = string.Empty;

    [ObservableProperty]
    private string _filterType = string.Empty;

    [ObservableProperty]
    private string _filterSignal = string.Empty;

    public WireListViewModel(IUiHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        _host = host;
        _host.StoreChanged += OnStoreChanged;
        Attach(_host.Store);
    }

    /// <summary>The rows the filters let through, by number.</summary>
    public ObservableCollection<WireRowViewModel> Rows { get; } = [];

    /// <summary>"12 of 40 wires" while a filter hides some.</summary>
    public string ShownText => SchematicStrings.Format(SchematicStrings.WireShownCount, Rows.Count, _attachedStore?.Current.Wires.Count ?? 0);

    /// <summary>Whether the table's tab is on screen (<see cref="IVisibilityAware"/>, said by the shell; true without a tab). A hidden table
    /// does not follow edits; it catches up once when shown again.</summary>
    public bool IsShown
    {
        get => _isShown;
        set
        {
            _isShown = value;
            if (value && _stale)
            {
                Refresh();
            }
        }
    }

    public void Dispose()
    {
        _host.StoreChanged -= OnStoreChanged;
        Attach(null);
    }

    /// <summary>RP-04 *Export…*: the shell's Export tables with the wire list ticked.</summary>
    public void Export() => _host.RunCommand($"EXPORTTABLES {ReportIds.Wires}");

    /// <summary>CR-06: deletes <paramref name="wires"/> from the project, every drawing of them with them, as one undo step.</summary>
    public bool Delete(IEnumerable<WireId> wires)
    {
        ArgumentNullException.ThrowIfNull(wires);
        if (_attachedStore is not { } store)
        {
            return false;
        }

        var commands = wires.Distinct().Where(store.Current.Wires.ContainsKey).Select(IDocumentCommand (id) => new DeleteWire(id)).ToList();
        if (commands.Count == 0)
        {
            return false;
        }

        var result = store.Execute(new Transaction(SchematicStrings.Format(SchematicStrings.UndoDeleteWires, commands.Count), commands));
        if (!result.Succeeded)
        {
            _host.Report(SchematicStrings.Said("DELETE", string.Join("; ", result.Errors.Select(e => e.Message))), MessageSeverity.Error);
        }

        return result.Succeeded;
    }

    /// <summary>RP-06: one cell typed - one command, or refused with the reason on the row.</summary>
    public bool Edit(WireId wire, WireColumn column, string text) => Apply([(wire, column, text)], SchematicStrings.Format(SchematicStrings.UndoEditWire, NumberOf(wire)));

    /// <summary>RP-06 *Fill* (Ctrl+Enter): <paramref name="text"/> in <paramref name="column"/> of every wire of
    /// <paramref name="wires"/>, as one step ("Edit n wires"); nothing when any of them refuses it.</summary>
    public bool Fill(WireColumn column, string text, IEnumerable<WireId> wires)
    {
        ArgumentNullException.ThrowIfNull(wires);
        var cells = wires.Distinct().Select(id => (id, column, text)).ToList();
        return cells.Count > 0 && Apply(cells, $"Edit {cells.Count} wires");
    }

    /// <summary>RP-06 paste: tab-separated lines from the row at <paramref name="startRow"/> (of the rows shown) and the
    /// column <paramref name="startColumn"/> to the right, grid order; From and To take a cell and are left as they are.
    /// Checked first, then one step; the reasons when nothing was applied.</summary>
    public IReadOnlyList<string> Paste(int startRow, WireColumn startColumn, string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        var cells = new List<(WireId, WireColumn, string)>();
        for (var i = 0; i < lines.Length; i++)
        {
            if (lines[i].Length == 0 && i == lines.Length - 1)
            {
                break; // the clipboard's last line break, not an empty row
            }

            var rowIndex = startRow + i;
            if (rowIndex < 0 || rowIndex >= Rows.Count)
            {
                break; // the table only edits wires it has; new wires are drawn
            }

            var values = lines[i].Split('\t');
            for (var c = 0; c < values.Length && (int)startColumn + c <= (int)WireColumn.Locked; c++)
            {
                var column = (WireColumn)((int)startColumn + c);
                if (column is not (WireColumn.From or WireColumn.To))
                {
                    cells.Add((Rows[rowIndex].Id, column, values[c]));
                }
            }
        }

        var errors = new List<string>();
        if (cells.Count > 0)
        {
            Apply(cells, SchematicStrings.Format(SchematicStrings.UndoPasteWires, cells.Select(c => c.Item1).Distinct().Count()), errors);
        }

        return errors;
    }

    /// <summary>RP-06: From or To clicked - the pin's device selected and shown on a page.</summary>
    public bool RevealEnd(WireRowViewModel row, bool from)
    {
        ArgumentNullException.ThrowIfNull(row);
        if ((from ? row.FromDevice : row.ToDevice) is not { } device || _attachedStore?.Current.Devices.ContainsKey(device) != true)
        {
            return false;
        }

        _host.Selection.SelectEntities(new SelectionTarget { Devices = ImmutableHashSet.Create(device) }, this);
        return _host.RevealSelection();
    }

    /// <summary>The wire with <paramref name="text"/> in <paramref name="column"/>, or why not. Pure: the number's
    /// uniqueness over the whole project is checked by the caller after every cell of the step.</summary>
    internal static (Wire? Wire, string? Error) ApplyCell(ProjectDocument document, Wire wire, WireColumn column, string text)
    {
        var value = (text ?? string.Empty).Trim();
        switch (column)
        {
            case WireColumn.Number:
                return value.Length == 0 ? (null, SchematicStrings.PropWireNeedsNumber) : (wire with { Number = value }, null);
            case WireColumn.Signal:
                return (wire with { SignalName = value.Length == 0 ? null : value }, null);
            case WireColumn.Csa:
                return double.TryParse(value.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var csa) && csa > 0 && double.IsFinite(csa)
                    ? (wire with { CsaMm2 = csa }, null)
                    : (null, SchematicStrings.Format(SchematicStrings.PropInvalidCsa, text));
            case WireColumn.Color:
                var codes = value.ToUpperInvariant().Split('/', StringSplitOptions.TrimEntries);
                if (value.Length == 0)
                {
                    return (null, SchematicStrings.PropWireNeedsColor);
                }

                var unknown = codes.FirstOrDefault(c => c.Length == 0 || !document.ColorTable.ContainsKey(c));
                return unknown is null ? (wire with { Color = string.Join('/', codes) }, null)
                    : (null, SchematicStrings.Format(SchematicStrings.WireColourUnknown, unknown.Length == 0 ? value : unknown));
            case WireColumn.Type:
                return value.Length == 0 ? (wire with { WireTypePartId = null }, null)
                    : PartId.TryParse(value, out var type) ? (wire with { WireTypePartId = type }, null)
                    : (null, SchematicStrings.Format(SchematicStrings.PropInvalidPartId, text));
            case WireColumn.Locked:
                return ParseYesNo(value) is { } locked ? (wire with { NumberLocked = locked }, null) : (null, SchematicStrings.Format(SchematicStrings.WireLockedInvalid, text));
            default:
                return (null, SchematicStrings.Format(SchematicStrings.WireCellReadOnly, column == WireColumn.From ? SchematicStrings.WireFrom : SchematicStrings.WireTo));
        }
    }

    /// <summary>Whether a row's cell passes a column's filter: empty passes; <c>=x</c> equals; <c>&gt;x</c> / <c>&lt;x</c>
    /// compare numbers; anything else is contained (case-insensitive).</summary>
    internal static bool Matches(string cell, string filter)
    {
        var f = (filter ?? string.Empty).Trim();
        if (f.Length == 0)
        {
            return true;
        }

        if (f[0] == '=')
        {
            return string.Equals(cell, f[1..].Trim(), StringComparison.OrdinalIgnoreCase);
        }

        if (f[0] is '>' or '<' && double.TryParse(f[1..].Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var limit))
        {
            return double.TryParse(cell, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) && (f[0] == '>' ? number > limit : number < limit);
        }

        return cell.Contains(f, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>A typed cell of <paramref name="row"/>: applied, or the row shows its wire again with the reason.</summary>
    internal void EditFromRow(WireRowViewModel row, WireColumn column, string text)
    {
        if (!Edit(row.Id, column, text) && _attachedStore?.Current is { } document && document.Wires.TryGetValue(row.Id, out var wire))
        {
            Load(row, wire, document);
        }
    }

    private static bool? ParseYesNo(string value) => value.ToUpperInvariant() switch
    {
        "1" or "X" or "Y" or "YES" or "TRUE" or "CÓ" or "✓" => true,
        "" or "0" or "N" or "NO" or "FALSE" or "KHÔNG" => false,
        _ => null,
    };

    private string NumberOf(WireId id) => _attachedStore?.Current.Wires.TryGetValue(id, out var wire) == true ? wire.Number : "?";

    private bool Apply(IReadOnlyList<(WireId Wire, WireColumn Column, string Text)> cells, string description, List<string>? errors = null)
    {
        errors ??= [];
        if (_attachedStore is not { } store)
        {
            return false;
        }

        var document = store.Current;
        var drafts = new Dictionary<WireId, Wire>();
        foreach (var (id, column, text) in cells)
        {
            if (!document.Wires.TryGetValue(id, out var original))
            {
                continue;
            }

            var (updated, error) = ApplyCell(document, drafts.GetValueOrDefault(id, original), column, text);
            if (updated is null)
            {
                errors.Add(SchematicStrings.Format(SchematicStrings.WireRowError, original.Number, error));
                RowOf(id)?.SetError(error);
                continue;
            }

            drafts[id] = updated;
        }

        // A number is the wire's own: taken by a wire this step leaves alone, or given to two wires of the step, it is refused.
        if (errors.Count == 0)
        {
            var clashes = document.Wires.Values.Select(w => drafts.GetValueOrDefault(w.Id, w)).GroupBy(w => w.Number, StringComparer.Ordinal).Where(g => g.Count() > 1);
            foreach (var clash in clashes)
            {
                foreach (var wire in clash.Where(w => drafts.ContainsKey(w.Id) && w.Number != document.Wires[w.Id].Number))
                {
                    var error = SchematicStrings.Format(SchematicStrings.WireNumberTaken, clash.Key);
                    errors.Add(SchematicStrings.Format(SchematicStrings.WireRowError, document.Wires[wire.Id].Number, error));
                    RowOf(wire.Id)?.SetError(error);
                }
            }
        }

        if (errors.Count > 0)
        {
            LastError = errors.Count == 1
                ? SchematicStrings.Format(SchematicStrings.WireEditFailed, errors[0])
                : SchematicStrings.Format(SchematicStrings.WireEditFailedMore, errors[0], errors.Count - 1);
            return false;
        }

        LastError = null;
        foreach (var id in drafts.Keys)
        {
            RowOf(id)?.SetError(null);
        }

        var commands = drafts.Where(d => d.Value != document.Wires[d.Key]).Select(IDocumentCommand (d) => new UpdateWire(d.Value)).ToList();

        // CR-32: a signal name typed here is drawn too - its labels follow first, the rows' own updates (with the name) after.
        var renamed = drafts.Where(d => d.Value.SignalName != document.Wires[d.Key].SignalName).GroupBy(d => d.Value.SignalName, d => d.Key);
        commands.InsertRange(0, renamed.SelectMany(g => Pages.SignalNames.Set(document, store.Context.Parts, g, g.Key)));
        if (commands.Count == 0)
        {
            return true;
        }

        var result = store.Execute(commands.Count == 1 ? commands[0] : new Transaction(description, commands));
        if (!result.Succeeded)
        {
            LastError = SchematicStrings.Format(SchematicStrings.WireEditFailed, string.Join("; ", result.Errors.Select(e => e.Message)));
            errors.AddRange(result.Errors.Select(e => e.Message));
        }

        return result.Succeeded;
    }

    private WireRowViewModel? RowOf(WireId id) => _rows.GetValueOrDefault(id);

    partial void OnFilterNumberChanged(string value) => Refresh();

    partial void OnFilterFromChanged(string value) => Refresh();

    partial void OnFilterToChanged(string value) => Refresh();

    partial void OnFilterCsaChanged(string value) => Refresh();

    partial void OnFilterColorChanged(string value) => Refresh();

    partial void OnFilterTypeChanged(string value) => Refresh();

    partial void OnFilterSignalChanged(string value) => Refresh();

    /// <summary>DP-G3 chip *Not drawn*: only the wires drawn on no page.</summary>
    [ObservableProperty]
    private bool _onlyNotDrawn;

    partial void OnOnlyNotDrawnChanged(bool value) => Refresh();

    private void OnStoreChanged(object? sender, EventArgs e) => Attach(_host.Store);

    private void Attach(DocumentStore? store)
    {
        if (_attachedStore is { } previous)
        {
            previous.DocumentChanged -= OnDocumentChanged;
        }

        _attachedStore = store;
        _rows.Clear();
        Rows.Clear();
        if (store is not null)
        {
            store.DocumentChanged += OnDocumentChanged;
        }

        Refresh();
    }

    /// <summary>Rows show wires and their ends' device tags, so only wire and device changes matter; while hidden they
    /// are only noted.</summary>
    private void OnDocumentChanged(object? sender, DocumentChangedEventArgs e)
    {
        if (e.Changes.Wires.IsEmpty && e.Changes.Devices.IsEmpty && e.Changes.Sheets.IsEmpty)
        {
            return; // a page change may draw or undraw a wire (the Drawn column)
        }

        if (_isShown)
        {
            Refresh();
        }
        else
        {
            _stale = true;
        }
    }

    /// <summary>Reconciles <see cref="Rows"/> in place (a row keeps its instance while its wire lives, so the grid keeps its
    /// selection and scroll position across edits), like the Devices grid does.</summary>
    private void Refresh()
    {
        _stale = false;
        if (_attachedStore?.Current is not { } document)
        {
            _rows.Clear();
            Rows.Clear();
            OnPropertyChanged(nameof(ShownText));
            return;
        }

        foreach (var gone in _rows.Keys.Where(id => !document.Wires.ContainsKey(id)).ToList())
        {
            _rows.Remove(gone);
        }

        var desired = new List<WireRowViewModel>();
        var drawn = document.Sheets.Values.SelectMany(s => s.WireGraphics.Values.Select(g => g.WireId)).ToHashSet();
        foreach (var wire in document.Wires.Values.OrderBy(w => w.Number, NaturalOrder.Instance).ThenBy(w => w.Id))
        {
            if (!_rows.TryGetValue(wire.Id, out var row))
            {
                _rows[wire.Id] = row = new WireRowViewModel(this, wire.Id);
            }

            Load(row, wire, document);
            row.IsDrawn = drawn.Contains(wire.Id);
            if (Matches(row.Number, FilterNumber) && Matches(row.From, FilterFrom) && Matches(row.To, FilterTo) && Matches(row.Csa, FilterCsa)
                && Matches(row.Color, FilterColor) && Matches(row.Type, FilterType) && Matches(row.Signal, FilterSignal)
                && (!OnlyNotDrawn || !row.IsDrawn))
            {
                desired.Add(row);
            }
        }

        var keep = desired.ToHashSet();
        for (var i = Rows.Count - 1; i >= 0; i--)
        {
            if (!keep.Contains(Rows[i]))
            {
                Rows.RemoveAt(i);
            }
        }

        for (var i = 0; i < desired.Count; i++)
        {
            if (i < Rows.Count && ReferenceEquals(Rows[i], desired[i]))
            {
                continue;
            }

            var existing = Rows.IndexOf(desired[i]);
            if (existing < 0)
            {
                Rows.Insert(i, desired[i]);
            }
            else
            {
                Rows.Move(existing, i);
            }
        }

        OnPropertyChanged(nameof(ShownText));
    }

    private static void Load(WireRowViewModel row, Wire wire, ProjectDocument document)
    {
        string Pin(PinRef pin) => document.Devices.TryGetValue(pin.Device, out var device) ? $"{device.Tag}.{pin.Port}.{pin.Pin}" : $"?.{pin.Port}.{pin.Pin}";
        row.LoadFrom(wire.Number, Pin(wire.A), Pin(wire.B), wire.CsaMm2.ToString(CultureInfo.InvariantCulture), wire.Color,
            wire.WireTypePartId?.Value ?? string.Empty, wire.SignalName ?? string.Empty, wire.NumberLocked,
            document.Devices.ContainsKey(wire.A.Device) ? wire.A.Device : null, document.Devices.ContainsKey(wire.B.Device) ? wire.B.Device : null);
    }
}

/// <summary>One row of the Wires table (RP-06): what the cells show; a typed cell goes back to the table as one edit.</summary>
public sealed partial class WireRowViewModel : ObservableObject
{
    private readonly WireListViewModel _owner;
    private bool _loading;

    [ObservableProperty]
    private string _number = string.Empty;

    [ObservableProperty]
    private string _csa = string.Empty;

    [ObservableProperty]
    private string _color = string.Empty;

    [ObservableProperty]
    private string _type = string.Empty;

    [ObservableProperty]
    private string _signal = string.Empty;

    [ObservableProperty]
    private bool _locked;

    [ObservableProperty]
    private string _from = string.Empty;

    [ObservableProperty]
    private string _to = string.Empty;

    /// <summary>Why the last edit of this row was refused; null when it was not.</summary>
    [ObservableProperty]
    private string? _error;

    internal WireRowViewModel(WireListViewModel owner, WireId id)
    {
        _owner = owner;
        Id = id;
    }

    public WireId Id { get; }

    public DeviceId? FromDevice { get; private set; }

    public DeviceId? ToDevice { get; private set; }

    /// <summary>RP-07: a padlock after a locked number.</summary>
    public string LockGlyph => Locked ? "🔒" : string.Empty;

    /// <summary>DP-G3: the wire is drawn on some page (column *Drawn*: ✓ or —).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DrawnGlyph))]
    private bool _isDrawn;

    public string DrawnGlyph => IsDrawn ? "✓" : "—";

    internal void SetError(string? error) => Error = error;

    internal void LoadFrom(string number, string from, string to, string csa, string color, string type, string signal, bool locked, DeviceId? fromDevice, DeviceId? toDevice)
    {
        _loading = true;
        try
        {
            Number = number;
            From = from;
            To = to;
            Csa = csa;
            Color = color;
            Type = type;
            Signal = signal;
            Locked = locked;
            FromDevice = fromDevice;
            ToDevice = toDevice;
        }
        finally
        {
            _loading = false;
        }
    }

    partial void OnNumberChanged(string value) => Commit(WireColumn.Number, value);

    partial void OnCsaChanged(string value) => Commit(WireColumn.Csa, value);

    partial void OnColorChanged(string value) => Commit(WireColumn.Color, value);

    partial void OnTypeChanged(string value) => Commit(WireColumn.Type, value);

    partial void OnSignalChanged(string value) => Commit(WireColumn.Signal, value);

    partial void OnLockedChanged(bool value)
    {
        OnPropertyChanged(nameof(LockGlyph));
        Commit(WireColumn.Locked, value ? "1" : "0");
    }

    private void Commit(WireColumn column, string value)
    {
        if (!_loading)
        {
            _owner.EditFromRow(this, column, value);
        }
    }
}
