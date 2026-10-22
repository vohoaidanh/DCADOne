// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Model;

namespace Dcad.App.ViewModels;

/// <summary>One wire in the wire list: number, both ends as TAG.PORT.PIN, CSA, color, signal.</summary>
public sealed record WireRow(WireId Id, string Number, string From, string To, string Csa, string Color, string Signal);

/// <summary>
/// The Wires view (M5-T13 registers it as a view): the open project's wires by number, read-only for now - bulk
/// editing CSA/color/harness/number lock is M6-T1; single wires are edited in the Properties panel.
/// </summary>
public sealed class WireListViewModel
{
    private readonly ProjectSessionViewModel _session;
    private DocumentStore? _attachedStore;

    public WireListViewModel(ProjectSessionViewModel session)
    {
        ArgumentNullException.ThrowIfNull(session);
        _session = session;
        _session.PropertyChanged += OnSessionPropertyChanged;
        Attach(_session.Store);
    }

    public ObservableCollection<WireRow> Rows { get; } = [];

    private void OnSessionPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ProjectSessionViewModel.Store))
        {
            Attach(_session.Store);
        }
    }

    private void Attach(DocumentStore? store)
    {
        if (_attachedStore is { } previous)
        {
            previous.DocumentChanged -= OnDocumentChanged;
        }

        _attachedStore = store;
        if (store is not null)
        {
            store.DocumentChanged += OnDocumentChanged;
        }

        Refresh();
    }

    private void OnDocumentChanged(object? sender, DocumentChangedEventArgs e) => Refresh();

    private void Refresh()
    {
        Rows.Clear();
        if (_attachedStore?.Current is not { } document)
        {
            return;
        }

        string Pin(PinRef pin) => document.Devices.TryGetValue(pin.Device, out var device) ? $"{device.Tag}.{pin.Port}.{pin.Pin}" : $"?.{pin.Port}.{pin.Pin}";

        foreach (var wire in document.Wires.Values.OrderBy(w => w.Number, NumberOrder.Instance))
        {
            Rows.Add(new WireRow(wire.Id, wire.Number, Pin(wire.A), Pin(wire.B), wire.CsaMm2.ToString(CultureInfo.InvariantCulture), wire.Color, wire.SignalName ?? string.Empty));
        }
    }

    /// <summary>Numeric wire numbers in numeric order ("2" before "10"), others after them by text.</summary>
    private sealed class NumberOrder : IComparer<string>
    {
        public static NumberOrder Instance { get; } = new();

        public int Compare(string? x, string? y)
        {
            var xNumber = long.TryParse(x, NumberStyles.None, CultureInfo.InvariantCulture, out var a);
            var yNumber = long.TryParse(y, NumberStyles.None, CultureInfo.InvariantCulture, out var b);
            return (xNumber, yNumber) switch
            {
                (true, true) => a.CompareTo(b),
                (true, false) => -1,
                (false, true) => 1,
                _ => string.CompareOrdinal(x, y),
            };
        }
    }
}
