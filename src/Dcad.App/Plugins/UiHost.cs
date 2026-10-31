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
/// the shared <see cref="SelectionModel"/>, the command line (feedback, questions, the command waiting for input), and
/// the shell for opening views.
/// </summary>
public sealed class UiHost : IUiHost, IUiSelection
{
    private readonly ProjectSessionViewModel _session;
    private readonly SelectionModel _selection;
    private readonly CommandLineViewModel _commandLine;
    private readonly Action<string, string?> _openView;

    public UiHost(ProjectSessionViewModel session, SelectionModel selection, CommandLineViewModel commandLine, Action<string, string?> openView)
    {
        _session = session;
        _selection = selection;
        _commandLine = commandLine;
        _openView = openView;
        session.PropertyChanged += OnSessionPropertyChanged;
        commandLine.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(CommandLineViewModel.ActiveCommandName))
            {
                ActiveCommandChanged?.Invoke(this, EventArgs.Empty);
            }
        };
        selection.Changed += (_, e) =>
        {
            ChangeOrigin = e.Origin;
            if (Changed is not { } changed)
            {
                return;
            }

            // One subscriber at a time: a nested change made by an earlier subscriber must not relabel the origin the
            // later subscribers of this change read.
            foreach (var handler in changed.GetInvocationList().Cast<EventHandler>())
            {
                ChangeOrigin = e.Origin;
                handler(this, EventArgs.Empty);
            }
        };
    }

    public event EventHandler? StoreChanged;

    public event EventHandler? Changed;

    public event EventHandler? ActiveCommandChanged;

    public object? ChangeOrigin { get; private set; }

    public DocumentStore? Store => _session.Store;

    public IUiSelection Selection => this;

    public IReadOnlySet<DeviceId> Devices => _selection.Current.Devices;

    public IReadOnlySet<WireId> Wires => _selection.Current.Wires;

    public IReadOnlySet<SymbolInstanceId> Symbols => _selection.Current.Symbols;

    public SheetId? Sheet => _selection.Current.Sheet;

    public string? ActiveCommand => _commandLine.ActiveCommandName;

    public void Report(string message) => _commandLine.Report(message);

    public void Ask(string commandName, string prompt, Func<string, string?> answer) => _commandLine.Ask(commandName, prompt, answer);

    public void OpenView(string viewId, string? key = null) => _openView(viewId, key);

    /// <summary>A pick without a named origin counts as the host's (still never null, so the App's own views, which
    /// ignore only their own changes, mirror it).</summary>
    public void SelectEntities(IEnumerable<DeviceId> devices, IEnumerable<WireId> wires, object? origin)
    {
        ArgumentNullException.ThrowIfNull(devices);
        ArgumentNullException.ThrowIfNull(wires);
        _selection.Select(new SelectionSet { Devices = devices.ToImmutableHashSet(), Wires = wires.ToImmutableHashSet() }, origin ?? this);
    }

    private void OnSessionPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ProjectSessionViewModel.Store))
        {
            StoreChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}
