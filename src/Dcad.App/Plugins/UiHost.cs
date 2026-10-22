// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.Immutable;
using System.ComponentModel;
using Dcad.App.Selection;
using Dcad.App.ViewModels;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Sdk.Ui;

namespace Dcad.App.Plugins;

/// <summary>
/// The desktop app as seen by UI contributions (M5-T13): the open project of <see cref="ProjectSessionViewModel"/>,
/// the shared <see cref="SelectionModel"/>, the command line for feedback, and the shell for opening views.
/// </summary>
internal sealed class UiHost : IUiHost, IUiSelection
{
    private readonly ProjectSessionViewModel _session;
    private readonly SelectionModel _selection;
    private readonly Action<string> _report;
    private readonly Action<string, string?> _openView;

    public UiHost(ProjectSessionViewModel session, SelectionModel selection, Action<string> report, Action<string, string?> openView)
    {
        _session = session;
        _selection = selection;
        _report = report;
        _openView = openView;
        session.PropertyChanged += OnSessionPropertyChanged;
        selection.Changed += (_, _) => Changed?.Invoke(this, EventArgs.Empty);
    }

    public event EventHandler? StoreChanged;

    public event EventHandler? Changed;

    public DocumentStore? Store => _session.Store;

    public IUiSelection Selection => this;

    public IReadOnlySet<DeviceId> Devices => _selection.Current.Devices;

    public IReadOnlySet<WireId> Wires => _selection.Current.Wires;

    public IReadOnlySet<SymbolInstanceId> Symbols => _selection.Current.Symbols;

    public SheetId? Sheet => _selection.Current.Sheet;

    public void Report(string message) => _report(message);

    public void OpenView(string viewId, string? key = null) => _openView(viewId, key);

    public void SelectEntities(IEnumerable<DeviceId> devices, IEnumerable<WireId> wires)
    {
        ArgumentNullException.ThrowIfNull(devices);
        ArgumentNullException.ThrowIfNull(wires);
        _selection.Select(new SelectionSet { Devices = devices.ToImmutableHashSet(), Wires = wires.ToImmutableHashSet() }, origin: this);
    }

    private void OnSessionPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ProjectSessionViewModel.Store))
        {
            StoreChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}
