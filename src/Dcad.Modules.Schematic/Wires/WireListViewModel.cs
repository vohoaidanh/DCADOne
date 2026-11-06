// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.ObjectModel;
using System.Globalization;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Wires;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Schematic.Wires;

/// <summary>One wire in the wire list: number, both ends as TAG.PORT.PIN, CSA, color, signal.</summary>
public sealed record WireRow(WireId Id, string Number, string From, string To, string Csa, string Color, string Signal);

/// <summary>
/// The Wires table (SC-DOC-03): the open project's wires by number, read-only for now - bulk editing CSA/color/harness/
/// number lock is M6-T1; single wires are edited in the Properties panel. Follows the host's open project; one per open
/// tab, released (<see cref="Dispose"/>) when the tab closes.
/// </summary>
public sealed class WireListViewModel : IDisposable, IVisibilityAware
{
    private readonly IUiHost _host;
    private DocumentStore? _attachedStore;
    private bool _isShown = true;
    private bool _stale;

    public WireListViewModel(IUiHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        _host = host;
        _host.StoreChanged += OnStoreChanged;
        Attach(_host.Store);
    }

    public ObservableCollection<WireRow> Rows { get; } = [];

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

        var result = store.Execute(new Transaction($"Delete {commands.Count} wire(s)", commands));
        if (!result.Succeeded)
        {
            _host.Report($"DELETE: {string.Join("; ", result.Errors.Select(e => e.Message))}", MessageSeverity.Error);
        }

        return result.Succeeded;
    }

    private void OnStoreChanged(object? sender, EventArgs e) => Attach(_host.Store);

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

    /// <summary>Rows show wires and their ends' device tags, so only wire and device changes matter; while hidden they
    /// are only noted.</summary>
    private void OnDocumentChanged(object? sender, DocumentChangedEventArgs e)
    {
        if (e.Changes.Wires.IsEmpty && e.Changes.Devices.IsEmpty)
        {
            return;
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

    /// <summary>Reconciles <see cref="Rows"/> in place (unchanged rows keep their instance, so the grid keeps its
    /// selection and scroll position across edits), like the Devices grid does.</summary>
    private void Refresh()
    {
        _stale = false;
        if (_attachedStore?.Current is not { } document)
        {
            Rows.Clear();
            return;
        }

        string Pin(PinRef pin) => document.Devices.TryGetValue(pin.Device, out var device) ? $"{device.Tag}.{pin.Port}.{pin.Pin}" : $"?.{pin.Port}.{pin.Pin}";

        var desired = document.Wires.Values.OrderBy(w => w.Number, NumberOrder.Instance)
            .Select(wire => new WireRow(wire.Id, wire.Number, Pin(wire.A), Pin(wire.B), wire.CsaMm2.ToString(CultureInfo.InvariantCulture), wire.Color, wire.SignalName ?? string.Empty))
            .ToList();
        var keep = desired.Select(r => r.Id).ToHashSet();
        for (var i = Rows.Count - 1; i >= 0; i--)
        {
            if (!keep.Contains(Rows[i].Id))
            {
                Rows.RemoveAt(i);
            }
        }

        for (var i = 0; i < desired.Count; i++)
        {
            var row = desired[i];
            if (i >= Rows.Count || Rows[i].Id != row.Id)
            {
                var existing = IndexOf(row.Id, from: i + 1);
                if (existing < 0)
                {
                    Rows.Insert(i, row);
                    continue;
                }

                Rows.Move(existing, i);
            }

            if (Rows[i] != row)
            {
                Rows[i] = row;
            }
        }
    }

    private int IndexOf(WireId id, int from)
    {
        for (var i = from; i < Rows.Count; i++)
        {
            if (Rows[i].Id == id)
            {
                return i;
            }
        }

        return -1;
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
