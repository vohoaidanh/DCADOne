// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using Dcad.Canvas.Rendering;
using Dcad.Canvas.Tools;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Project;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Modules.Schematic.Devices;
using Dcad.Modules.Schematic.Navigation;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>Tags and wire numbers given again, and kept from it. A part of <see cref="SchematicPages"/>.</summary>
public sealed class NumberingActions
{
    private readonly SchematicPages _pages;
    private readonly IUiHost _host;

    internal NumberingActions(SchematicPages pages)
    {
        _pages = pages;
        _host = pages.Host;
    }

    /// <summary>RP-07 RENUMBER (SR-WIRE-17): the Renumber wires dialog over the selected wires and the page shown.</summary>
    /// <summary>DP-08 RETAG (SR-DEV-18): the Renumber tags dialog over the selected devices, the active page or the project.</summary>
    public async Task RetagAsync()
    {
        if (_host.Store is not { } store)
        {
            return;
        }

        var viewModel = new Devices.RetagViewModel(store, _host.Selection.Devices, _pages.Active?.SheetId, _host.Report);
        await _host.ShowDialogAsync(new Devices.RetagDialog { DataContext = viewModel }).ConfigureAwait(true);
    }

    public async Task RenumberWiresAsync()
    {
        if (_host.Store is not { } store)
        {
            return;
        }

        var viewModel = new Wires.RenumberViewModel(store, _host.Library.Catalog, _host.Selection.Wires, _pages.Active?.SheetId, _host.Report);
        await _host.ShowDialogAsync(new Wires.RenumberDialog { DataContext = viewModel }).ConfigureAwait(true);
    }

    /// <summary>RP-07 LOCKNUMBERS (SR-WIRE-18): locks the numbers of the selected wires - or unlocks them when all are
    /// locked already - as one step; with none selected, asks whether to lock every wire's number.</summary>
    public void LockNumbers()
    {
        if (_host.Store is not { } store)
        {
            return;
        }

        var document = store.Current;
        if (document.Wires.Count == 0)
        {
            _host.Report(SchematicStrings.LockNoWires, MessageSeverity.Warning);
            return;
        }

        var selected = _host.Selection.Wires.Where(document.Wires.ContainsKey).ToList();
        if (selected.Count > 0)
        {
            SetNumberLocks(store, selected, selected.Any(id => !document.Wires[id].NumberLocked));
            return;
        }

        _host.Ask("LOCKNUMBERS", SchematicStrings.Format(SchematicStrings.LockAllQuestion, document.Wires.Count), "YN", answer =>
        {
            if (answer.Trim().StartsWith('Y') || answer.Trim().StartsWith('y'))
            {
                SetNumberLocks(store, [.. store.Current.Wires.Keys], locked: true);
            }

            return null;
        });
    }

    private void SetNumberLocks(DocumentStore store, IReadOnlyList<WireId> wires, bool locked)
    {
        var commands = wires.Select(id => store.Current.Wires[id]).Where(w => w.NumberLocked != locked)
            .Select(IDocumentCommand (w) => new Core.Commands.Wires.UpdateWire(w with { NumberLocked = locked })).ToList();
        if (commands.Count > 0)
        {
            var result = store.Execute(new Transaction(locked ? $"Lock {commands.Count} wire number(s)" : $"Unlock {commands.Count} wire number(s)", commands));
            if (!result.Succeeded)
            {
                _host.Report(SchematicStrings.Said("LOCKNUMBERS", string.Join("; ", result.Errors.Select(e => e.Message))), MessageSeverity.Error);
                return;
            }
        }

        _host.Report(SchematicStrings.Format(locked ? SchematicStrings.LockDone : SchematicStrings.UnlockDone, commands.Count), MessageSeverity.Success);
    }
}
