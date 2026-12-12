// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Dcad.Core;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Engine.Electrical;
using Dcad.Engine.Reports;
using Dcad.Sdk.Reports;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Schematic.Electrical;

/// <summary>A kind a channel can be set to, named in the UI's language.</summary>
public sealed record IoKindOption(IoKind Kind, string Name)
{
    public override string ToString() => Name;
}

/// <summary>The rows a table filter chip keeps.</summary>
public enum RowFilter
{
    All,
    Used,
    Problems,
}

/// <summary>A cell of the I/O list that can be edited.</summary>
public enum IoField
{
    Kind,
    Signal,
    Load,
    LoadCurrent,
    Notes,
}

/// <summary>
/// CR-31: one channel in the I/O list. Kind, Signal, Load, Load (A) and Notes are edited in place - each edit is one
/// <see cref="SetFunction"/> on the channel's function (ADR 0023 §8) through its list.
/// </summary>
public sealed partial class IoRowViewModel : ObservableObject
{
    private readonly IoListViewModel _owner;
    private bool _updating;

    [ObservableProperty]
    private IoKindOption? _kind;

    [ObservableProperty]
    private string _signal = string.Empty;

    [ObservableProperty]
    private string _load = string.Empty;

    [ObservableProperty]
    private string _loadCurrent = string.Empty;

    [ObservableProperty]
    private string _notes = string.Empty;

    internal IoRowViewModel(IoListViewModel owner, IoRow row)
    {
        _owner = owner;
        Update(row);
    }

    public IoRow Row { get; private set; } = null!;

    /// <summary>The controller's tag and description (the rows are grouped by it).</summary>
    public string Controller { get; private set; } = string.Empty;

    public string Pin => Row.PinText;

    public string PinName => Row.PinName;

    public string Channel => Row.Channel.Name;

    public IReadOnlyList<IoKindOption> KindOptions { get; private set; } = [];

    /// <summary>The load was found from the wiring, not set (shown fainter, with a tooltip).</summary>
    public bool LoadIsFound => Row.LoadFromWiring;

    /// <summary>The current comes from the load's part, not set.</summary>
    public bool CurrentIsFound => Row.LoadCurrentA is not null && !Row.LoadCurrentGiven;

    public string Rating => Row.RatingA is { } rating ? Amps(rating) : string.Empty;

    public IoStatus Status => Row.Status;

    public string StatusName => ReportText.StatusName(Row.Status, CultureInfo.CurrentUICulture);

    public bool IsOk => Row.Status == IoStatus.Ok;

    public bool IsOver => Row.Status == IoStatus.OverRating;

    public bool IsFree => Row.Status == IoStatus.Free;

    /// <summary>What the status means, for its tooltip.</summary>
    public string StatusTip => Row.Status switch
    {
        IoStatus.OverRating => SchematicStrings.Format(SchematicStrings.IoTipOver, Amps(Row.LoadCurrentA ?? 0), Amps(Row.RatingA ?? 0)),
        IoStatus.Free => SchematicStrings.IoTipFree,
        _ => Row.LoadCurrentA is null && Row.Load is not null ? SchematicStrings.IoTipNoCurrent : SchematicStrings.IoTipOk,
    };

    public bool IsProblem => Row.Status == IoStatus.OverRating;

    internal static string Amps(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);

    internal void Update(IoRow row)
    {
        _updating = true;
        try
        {
            Row = row;
            Controller = _owner.TitleOf(row.Device);
            var culture = CultureInfo.CurrentUICulture;
            KindOptions = [.. row.Channel.Choices.Select(c => c.Kind).Append(row.Kind).Distinct()
                .Select(k => new IoKindOption(k, ReportText.KindName(k, culture)))];
            Kind = KindOptions.First(o => o.Kind == row.Kind);
            Signal = row.Signal;
            Load = row.LoadTag;
            LoadCurrent = row.LoadCurrentA is { } amps ? Amps(amps) : string.Empty;
            Notes = row.Notes;
            OnPropertyChanged(string.Empty);
        }
        finally
        {
            _updating = false;
        }
    }

    partial void OnKindChanged(IoKindOption? value) => Edit(IoField.Kind, value?.Kind.ToString());

    partial void OnSignalChanged(string value) => Edit(IoField.Signal, value);

    partial void OnLoadChanged(string value) => Edit(IoField.Load, value);

    partial void OnLoadCurrentChanged(string value) => Edit(IoField.LoadCurrent, value);

    partial void OnNotesChanged(string value) => Edit(IoField.Notes, value);

    private void Edit(IoField field, string? value)
    {
        if (!_updating && value is not null)
        {
            _owner.Edit(this, field, value);
        }
    }
}

/// <summary>
/// CR-31: the I/O list (SR-DEV-11) - every channel of every controller, its configured kind, signal, load and current
/// against the channel's rating, with a status that reads the same as DRC (<see cref="IoList"/>). Rows are kept in place
/// across edits (selection and scroll stay); the view filters them by <see cref="Filter"/> and <see cref="Search"/>.
/// </summary>
public sealed partial class IoListViewModel : ProjectTableViewModel
{
    [ObservableProperty]
    private RowFilter _filter = RowFilter.All;

    [ObservableProperty]
    private string _search = string.Empty;

    [ObservableProperty]
    private string _countText = string.Empty;

    [ObservableProperty]
    private bool _hasControllers;

    public IoListViewModel(IUiHost host)
        : base(host) => Start();

    public ObservableCollection<IoRowViewModel> Rows { get; } = [];

    // The group title of each controller: "A1 · Machine controller".
    private readonly Dictionary<DeviceId, string> _titles = [];

    internal string TitleOf(DeviceId device) => _titles.TryGetValue(device, out var title) ? title : string.Empty;

    /// <summary>The device tags offered for a load.</summary>
    public IReadOnlyList<string> DeviceTags { get; private set; } = [];

    /// <summary>Raised when the rows to show change (filter, search, or the rows themselves).</summary>
    public event EventHandler? FilterChanged;

    public bool ShowAll
    {
        get => Filter == RowFilter.All;
        set => SetFilter(value, RowFilter.All);
    }

    public bool ShowUsed
    {
        get => Filter == RowFilter.Used;
        set => SetFilter(value, RowFilter.Used);
    }

    public bool ShowProblems
    {
        get => Filter == RowFilter.Problems;
        set => SetFilter(value, RowFilter.Problems);
    }

    /// <summary>Whether <paramref name="row"/> passes the chip and the search (tag, pin, channel, signal, load, notes).</summary>
    public bool Matches(IoRowViewModel row)
    {
        ArgumentNullException.ThrowIfNull(row);
        if ((Filter == RowFilter.Used && row.Status == IoStatus.Free) || (Filter == RowFilter.Problems && !row.IsProblem))
        {
            return false;
        }

        var text = Search.Trim();
        return text.Length == 0
            || new[] { row.Controller, row.Pin, row.PinName, row.Channel, row.Signal, row.Load, row.Notes, row.Kind?.Name ?? string.Empty }
                .Any(v => v.Contains(text, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Cross-probing: the controller and the wires of <paramref name="row"/> become the selection.</summary>
    public void Select(IoRowViewModel row)
    {
        ArgumentNullException.ThrowIfNull(row);
        Host.Selection.SelectEntities(new SelectionTarget { Devices = new HashSet<DeviceId> { row.Row.Device }, Wires = row.Row.Wires.ToHashSet() }, this);
    }

    /// <summary>A double click: the row's pin shown on a page that draws it.</summary>
    public void Reveal(IoRowViewModel row)
    {
        Select(row);
        Host.RevealSelection();
    }

    /// <summary>Export… = the shell's Export tables, this table ticked.</summary>
    public void Export() => Host.RunCommand($"EXPORTTABLES {ReportIds.IoList}");

    private void SetFilter(bool on, RowFilter filter)
    {
        if (on)
        {
            Filter = filter;
        }
    }

    partial void OnFilterChanged(RowFilter value)
    {
        OnPropertyChanged(nameof(ShowAll));
        OnPropertyChanged(nameof(ShowUsed));
        OnPropertyChanged(nameof(ShowProblems));
        FilterChanged?.Invoke(this, EventArgs.Empty);
    }

    partial void OnSearchChanged(string value) => FilterChanged?.Invoke(this, EventArgs.Empty);

    /// <summary>One edited cell: the channel's function with that field changed, as one <see cref="SetFunction"/>.</summary>
    internal void Edit(IoRowViewModel row, IoField field, string value)
    {
        if (Store?.Current is not { } document || !document.Devices.TryGetValue(row.Row.Device, out var device)
            || !device.Functions.TryGetValue(row.Row.Function, out var current))
        {
            return;
        }

        if (Changed(document, row, current, field, value.Trim()) is not { } next)
        {
            row.Update(row.Row); // refused (said in LastError): the cell shows the document again
            return;
        }

        if (next != current && !Execute(new SetFunction(device.Id, row.Row.Function, next)))
        {
            row.Update(row.Row);
        }
    }

    // The function with one field set from the typed text; null when the text is refused.
    private DeviceFunction? Changed(ProjectDocument document, IoRowViewModel row, DeviceFunction current, IoField field, string text)
    {
        switch (field)
        {
            case IoField.Kind:
                return Enum.TryParse<IoKind>(text, out var kind) && row.Row.Channel.TypeFor(kind) is { } type ? current with { Type = type } : null;
            case IoField.Signal:
                // The net's own name left as it is: not a signal of the channel's own.
                return current with { Signal = text == row.Row.Signal && current.Signal.Length == 0 ? string.Empty : text };
            case IoField.Notes:
                return current with { Notes = text };
            case IoField.Load:
                if (text.Length == 0 || (text == row.Row.LoadTag && row.Row.LoadFromWiring))
                {
                    return current with { Load = null };
                }

                var load = document.Devices.Values.FirstOrDefault(d => string.Equals(d.Tag, text, StringComparison.OrdinalIgnoreCase));
                if (load is null)
                {
                    LastError = SchematicStrings.Format(SchematicStrings.IoUnknownLoad, text);
                    return null;
                }

                return current with { Load = load.Id };
            case IoField.LoadCurrent:
                if (text.Length == 0)
                {
                    return current with { Values = current.Values.Remove(DeviceIo.LoadCurrent) };
                }

                if (!QuantityValue.TryParse(Quantities.Current, text, out var canonical)
                    || !double.TryParse(canonical.Split('/')[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var amps) || amps < 0)
                {
                    LastError = SchematicStrings.Format(SchematicStrings.IoInvalidCurrent, text);
                    return null;
                }

                // The part's own value typed back is not a value of the channel's own.
                return !row.Row.LoadCurrentGiven && row.Row.LoadCurrentA == amps
                    ? current
                    : current with { Values = current.Values.SetItem(DeviceIo.LoadCurrent, amps.ToString(CultureInfo.InvariantCulture)) };
            default:
                return null;
        }
    }

    protected override void Refresh(ProjectDocument? document)
    {
        if (document is null || Store is null)
        {
            Rows.Clear();
            HasControllers = false;
            CountText = string.Empty;
            FilterChanged?.Invoke(this, EventArgs.Empty);
            return;
        }

        var rows = IoList.Build(document, Store.Context.Parts);
        _titles.Clear();
        foreach (var device in rows.Select(r => document.Devices[r.Device]).Distinct())
        {
            _titles[device.Id] = string.IsNullOrWhiteSpace(device.Description) ? device.Tag : $"{device.Tag} · {device.Description}";
        }

        DeviceTags = [.. document.Devices.Values.Select(d => d.Tag).Order(NaturalOrder.Instance)];
        OnPropertyChanged(nameof(DeviceTags));
        if (rows.Select(r => (r.Device, r.Function)).SequenceEqual(Rows.Select(r => (r.Row.Device, r.Row.Function))))
        {
            for (var i = 0; i < rows.Count; i++)
            {
                Rows[i].Update(rows[i]); // in place: the grid keeps its selection, scroll and grouping
            }
        }
        else
        {
            Rows.Clear();
            foreach (var row in rows)
            {
                Rows.Add(new IoRowViewModel(this, row));
            }
        }

        HasControllers = rows.Count > 0;
        CountText = SchematicStrings.Format(SchematicStrings.IoCount, rows.Count, rows.Count(r => r.Status != IoStatus.Free),
            rows.Count(r => r.Status == IoStatus.OverRating));
        FilterChanged?.Invoke(this, EventArgs.Empty);
    }
}
