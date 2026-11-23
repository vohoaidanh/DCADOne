// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Dcad.Core;
using Dcad.Core.Model;
using Dcad.Engine.Electrical;
using Dcad.Engine.Reports;
using Dcad.Sdk.Reports;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Schematic.Electrical;

/// <summary>A controller in the pinout's list: its tag, what it is and how many of its pins are wired.</summary>
public sealed record PinoutControllerViewModel(DeviceId Id, string Tag, string Description, int Wired, int Pins)
{
    public string Usage => SchematicStrings.Format(SchematicStrings.PinoutUsage, Wired, Pins);
}

/// <summary>One pin in the pinout grid (read-only: the channel's settings are the I/O list's).</summary>
public sealed class PinoutRowViewModel(PinoutRow row, string connector)
{
    public PinoutRow Row { get; } = row;

    /// <summary>The connector (port) the pin is on: the rows are grouped by it.</summary>
    public string Connector { get; } = connector;

    public string Pin => Row.Pin.Pin;

    public string Name => Row.Name;

    public string Channel => Row.ChannelName;

    public string Kind => Row.Kind is { } kind ? ReportText.KindName(kind, CultureInfo.CurrentUICulture) : string.Empty;

    public string Signal => Row.Signal;

    public string Wires => Row.Wires;

    public string GoesTo => Row.GoesTo;

    public string Csa => Row.CsaMm2 is { } csa ? csa.ToString("0.##", CultureInfo.InvariantCulture) : string.Empty;

    public string Colour => Row.Colour;

    public string Pages => Row.Pages;

    public bool IsWired => Row.IsWired;
}

/// <summary>
/// CR-31: the ECU pinout (SR-DEV-10) - the controllers on the left, every pin of the selected one on the right grouped by
/// connector, with its channel, signal, wires and where they go. Chips All / Wired / Free and a search narrow the pins; a
/// double click shows the pin on its page. The selected controller is kept across edits.
/// </summary>
public sealed partial class PinoutViewModel : ProjectTableViewModel
{
    [ObservableProperty]
    private PinoutControllerViewModel? _selectedController;

    [ObservableProperty]
    private RowFilter _filter = RowFilter.All;

    [ObservableProperty]
    private string _search = string.Empty;

    [ObservableProperty]
    private bool _hasControllers;

    private bool _refreshing;

    public PinoutViewModel(IUiHost host)
        : base(host) => Start();

    public ObservableCollection<PinoutControllerViewModel> Controllers { get; } = [];

    public ObservableCollection<PinoutRowViewModel> Rows { get; } = [];

    /// <summary>Raised when the rows to show change.</summary>
    public event EventHandler? FilterChanged;

    public bool ShowAll
    {
        get => Filter == RowFilter.All;
        set => SetFilter(value, RowFilter.All);
    }

    /// <summary>The Wired chip (<see cref="RowFilter.Used"/>).</summary>
    public bool ShowWired
    {
        get => Filter == RowFilter.Used;
        set => SetFilter(value, RowFilter.Used);
    }

    /// <summary>The Free chip (<see cref="RowFilter.Problems"/> stands for "not wired" here).</summary>
    public bool ShowFree
    {
        get => Filter == RowFilter.Problems;
        set => SetFilter(value, RowFilter.Problems);
    }

    public bool Matches(PinoutRowViewModel row)
    {
        ArgumentNullException.ThrowIfNull(row);
        if ((Filter == RowFilter.Used && !row.IsWired) || (Filter == RowFilter.Problems && row.IsWired))
        {
            return false;
        }

        var text = Search.Trim();
        return text.Length == 0
            || new[] { row.Connector, row.Pin, row.Name, row.Channel, row.Kind, row.Signal, row.Wires, row.GoesTo }
                .Any(v => v.Contains(text, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Cross-probing: the controller and the pin's wires become the selection.</summary>
    public void Select(PinoutRowViewModel row)
    {
        ArgumentNullException.ThrowIfNull(row);
        var pin = new PinRef(row.Row.Device, row.Row.Pin.Port, row.Row.Pin.Pin);
        var wires = Store?.Current.Wires.Values.Where(w => w.A == pin || w.B == pin).Select(w => w.Id).ToHashSet() ?? [];
        Host.Selection.SelectEntities(new SelectionTarget { Devices = new HashSet<DeviceId> { row.Row.Device }, Wires = wires }, this);
    }

    public void Reveal(PinoutRowViewModel row)
    {
        Select(row);
        Host.RevealSelection();
    }

    public void Export() => Host.RunCommand($"EXPORTTABLES {ReportIds.Pinout}");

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
        OnPropertyChanged(nameof(ShowWired));
        OnPropertyChanged(nameof(ShowFree));
        FilterChanged?.Invoke(this, EventArgs.Empty);
    }

    partial void OnSearchChanged(string value) => FilterChanged?.Invoke(this, EventArgs.Empty);

    partial void OnSelectedControllerChanged(PinoutControllerViewModel? value)
    {
        if (!_refreshing)
        {
            Refresh();
        }
    }

    protected override void Refresh(ProjectDocument? document)
    {
        _refreshing = true;
        try
        {
            Build(document);
        }
        finally
        {
            _refreshing = false;
        }

        FilterChanged?.Invoke(this, EventArgs.Empty);
    }

    private void Build(ProjectDocument? document)
    {
        Rows.Clear();
        if (document is null || Store is null)
        {
            Controllers.Clear();
            HasControllers = false;
            return;
        }

        var parts = Store.Context.Parts;
        var keep = SelectedController?.Id;
        var pinsOf = IoList.Controllers(document, parts).ToDictionary(d => d.Id, d => Pinout.Build(document, parts, d.Id));
        var controllers = IoList.Controllers(document, parts)
            .Select(d => new PinoutControllerViewModel(d.Id, d.Tag, d.Description, pinsOf[d.Id].Count(p => p.IsWired), pinsOf[d.Id].Count))
            .ToList();
        if (!controllers.SequenceEqual(Controllers))
        {
            Controllers.Clear();
            foreach (var controller in controllers)
            {
                Controllers.Add(controller);
            }
        }

        HasControllers = Controllers.Count > 0;
        SelectedController = Controllers.FirstOrDefault(c => c.Id == keep) ?? Controllers.FirstOrDefault();
        if (SelectedController is { } selected)
        {
            foreach (var row in pinsOf[selected.Id])
            {
                Rows.Add(new PinoutRowViewModel(row, SchematicStrings.Format(SchematicStrings.PinoutConnector, selected.Tag, row.Pin.Port)));
            }
        }
    }
}
