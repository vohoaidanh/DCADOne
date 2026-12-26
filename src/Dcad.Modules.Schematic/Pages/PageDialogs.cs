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

/// <summary>The dialogs over a page: the properties of what is selected and of the page, plot frames, locations, colours, choosing a pin or a device. A part of <see cref="SchematicPages"/>.</summary>
public sealed class PageDialogs
{
    private readonly SchematicPages _pages;
    private readonly IUiHost _host;

    internal PageDialogs(SchematicPages pages)
    {
        _pages = pages;
        _host = pages.Host;
    }

    /// <summary>DL-01, SR-DEV-01: Shows the device properties dialog.</summary>
    public async Task ShowDevicePropertiesAsync(DeviceId? deviceId = null)
    {
        if (_host.Store is not { } store)
        {
            return;
        }

        var targetId = deviceId;
        if (targetId is null)
        {
            if (_host.Selection.Devices.Count == 1)
            {
                targetId = _host.Selection.Devices.First();
            }
            else if (_pages.Active is { } active && active.SelectedSymbols.Count == 1 && active.Sheet is { } sheet && sheet.Symbols.TryGetValue(active.SelectedSymbols[0], out var sym))
            {
                targetId = sym.DeviceId;
            }
        }

        if (targetId is null || !store.Current.Devices.ContainsKey(targetId.Value))
        {
            _host.Report(SchematicStrings.Said("DEVICEPROPERTIES", SchematicStrings.MsgSelectDeviceOrSymbol), MessageSeverity.Warning);
            return;
        }

        // D-109: the shell's Properties dialog - the device, and the symbol it was opened from (its texts, its place).
        var items = new List<EntityRef> { EntityRef.Of(targetId.Value) };
        if (deviceId is null && _pages.Active is { } shown && shown.SelectedSymbols.Count == 1)
        {
            items.Add(EntityRef.Of(shown.SelectedSymbols[0]));
        }

        await _host.ShowPropertiesAsync(items).ConfigureAwait(true);
    }

    /// <summary>DL-03, SC-CTX-03: Shows the wire properties dialog.</summary>
    public async Task ShowWirePropertiesAsync(WireId? wireId = null)
    {
        if (_host.Store is not { } store)
        {
            return;
        }

        var targetId = wireId;
        if (targetId is null && _pages.Active is { } active && active.SelectedWires.Count == 1)
        {
            targetId = active.SelectedWires[0];
        }

        if (targetId is null || !store.Current.Wires.ContainsKey(targetId.Value))
        {
            _host.Report(SchematicStrings.Said("WIREPROPERTIES", SchematicStrings.MsgSelectOneWireFirst), MessageSeverity.Warning);
            return;
        }

        await _host.ShowPropertiesAsync([EntityRef.Of(targetId.Value)]).ConfigureAwait(true); // D-109
    }

    /// <summary>PG-04, SR-PAGE-08: Shows the page properties dialog for the active or given page.</summary>
    public async Task ShowPagePropertiesAsync(SheetId? sheetId = null)
    {
        if (_host.Store is not { } store)
        {
            return;
        }

        var targetId = sheetId ?? _pages.Active?.SheetId;
        if (targetId is null || !store.Current.Sheets.ContainsKey(targetId.Value))
        {
            _host.Report(SchematicStrings.Format(SchematicStrings.OpenPageFirst, "PAGEPROPERTIES"), MessageSeverity.Warning);
            return;
        }

        var viewModel = new PagePropertiesViewModel(store, targetId.Value, _host.Library.PlotFrames);
        var frameBefore = store.Current.Sheets[targetId.Value].PlotFrameId;
        await _host.ShowDialogAsync(new PagePropertiesDialog { DataContext = viewModel }).ConfigureAwait(true);
        if (_pages.Active is { } page && page.SheetId == targetId && store.Current.Sheets.TryGetValue(targetId.Value, out var after) && after.PlotFrameId != frameBefore)
        {
            page.ZoomToPage(); // the new paper is shown whole
        }
    }

    /// <summary>CR-46: *Apply to pages…* for the page selected (its properties are shown), else the active one.</summary>
    public async Task ShowApplyPageValuesAsync()
    {
        if (_host.Store is not { } store)
        {
            return;
        }

        if ((_host.Selection.Sheet ?? _pages.Active?.SheetId) is not { } page || !store.Current.Sheets.ContainsKey(page))
        {
            _host.Report(SchematicStrings.Format(SchematicStrings.OpenPageFirst, "PAGEVALUES"), MessageSeverity.Warning);
            return;
        }

        await _host.ShowDialogAsync(new ApplyPageValuesDialog { DataContext = new ApplyPageValuesViewModel(store, page) }).ConfigureAwait(true);
    }

    /// <summary>CR-36 a: the *Plot frame* dialog for the active page (or, with no page open, for all pages); <paramref name="chosen"/> is
    /// the frame it starts on. An id nobody holds is reported.</summary>
    public async Task ShowPlotFrameDialogAsync(string? chosen = null)
    {
        if (_host.Store is not { } store)
        {
            return;
        }

        var library = _host.Library.PlotFrames;
        if (!string.IsNullOrWhiteSpace(chosen) && PagePlotFrames.Find(chosen.Trim(), store.Current, library) is null)
        {
            _host.Report(SchematicStrings.Said("PLOTFRAME", SchematicStrings.PlotFrameUnknownId, chosen.Trim()), MessageSeverity.Warning);
            return;
        }

        var page = _pages.Active?.SheetId;
        var sources = _host.Library.Sources.ToDictionary(s => s.Id, s => s.Name, StringComparer.Ordinal);
        var viewModel = new PlotFrameDialogViewModel(store, library, sources, page, chosen: string.IsNullOrWhiteSpace(chosen) ? null : chosen.Trim(), titleBlocks: _host.Library.TitleBlocks);
        var frameBefore = page is { } id ? store.Current.Sheets[id].PlotFrameId : null;
        await _host.ShowDialogAsync(new PlotFrameDialog { DataContext = viewModel }).ConfigureAwait(true);
        if (_pages.Active is { } active && active.SheetId == page && store.Current.Sheets.TryGetValue(active.SheetId, out var after) && after.PlotFrameId != frameBefore)
        {
            active.ZoomToPage(); // the new paper is shown whole
        }
    }

    /// <summary>PG-01, SR-PAGE-01: Shows the New page dialog.</summary>
    public async Task ShowNewPageDialogAsync()
    {
        if (_host.Store is not { } store)
        {
            return;
        }

        var viewModel = new NewPageViewModel(store, _pages.Active?.SheetId, _host.Library.PlotFrames);
        viewModel.PageCreated += (sheetId, _) => _pages.Open(sheetId);
        await _host.ShowDialogAsync(new NewPageDialog { DataContext = viewModel }).ConfigureAwait(true);
    }

    /// <summary>PR-02, SR-DEV-15: Shows the Project properties dialog on <paramref name="page"/>.</summary>
    public async Task ShowProjectPropertiesAsync(int page = 0)
    {
        if (_host.Store is not { } store)
        {
            return;
        }

        var viewModel = new ProjectPropertiesViewModel(store) { Page = page };
        await _host.ShowDialogAsync(new ProjectPropertiesDialog { DataContext = viewModel }).ConfigureAwait(true);
    }

    /// <summary>PR-04, SR-DEV-13: Shows the Locations manager dialog.</summary>
    public async Task ShowLocationsDialogAsync()
    {
        if (_host.Store is not { } store)
        {
            return;
        }

        var viewModel = new LocationsViewModel(store, _host);
        await _host.ShowDialogAsync(new LocationsDialog { DataContext = viewModel }).ConfigureAwait(true);
    }

    /// <summary>CR-23: the location the last device made with New device took; the next one is offered it.</summary>
    public string? LastLocation { get; set; }

    /// <summary>PR-05, SR-DEV-14: Shows the Wire colours editor dialog.</summary>
    public async Task ShowWireColoursDialogAsync()
    {
        if (_host.Store is not { } store)
        {
            return;
        }

        var viewModel = new WireColoursViewModel(store);
        await _host.ShowDialogAsync(new WireColoursDialog { DataContext = viewModel }).ConfigureAwait(true);
    }

    /// <summary>OFFSHEET + L: the pin list for the wire being drawn on <paramref name="target"/> (a dialog over the main
    /// window), which then ends at the chosen pin. Nothing happens when the dialog is cancelled, or when the page is no
    /// longer open in the same project once it closes - the command that asked has already ended, so the dialog must
    /// not commit onto a closed page or into another project.</summary>
    public async Task PickPinAsync(SheetEditorViewModel target)
    {
        ArgumentNullException.ThrowIfNull(target);
        if (_host.Store is not { } store)
        {
            return;
        }

        var viewModel = new PinPickerViewModel(store.Current, store.Context.Parts, target.RoutingStartPin);
        await _host.ShowDialogAsync(new PinPickerDialog { DataContext = viewModel }).ConfigureAwait(true);
        if (viewModel.Result is { } pin && ReferenceEquals(_host.Store, store) && _pages.IsOpen(target))
        {
            target.FinishWireOffSheet(pin);
        }
    }

    /// <summary>CR-20: Place device picks its device in a list (<see cref="Devices.DevicePickerDialog"/>); the chosen one goes
    /// in hand on <paramref name="target"/>, as PD &lt;tag&gt; does. False when nothing was chosen.</summary>
    public async Task<bool> PickDeviceAsync(SheetEditorViewModel target)
    {
        ArgumentNullException.ThrowIfNull(target);
        if (_host.Store is not { } store)
        {
            return false;
        }

        var viewModel = new Devices.DevicePickerViewModel(store.Current, store.Context.Parts);
        await _host.ShowDialogAsync(new Devices.DevicePickerDialog { DataContext = viewModel }).ConfigureAwait(true);
        if (viewModel.Result is not { } device || !ReferenceEquals(_host.Store, store) || !_pages.IsOpen(target) || !store.Current.Devices.TryGetValue(device, out var chosen))
        {
            return false;
        }

        _host.RepeatWith("PLACEDEVICE " + chosen.Tag); // DP-02: Enter takes the same device again
        if (_pages.Placing.PlaceOn(target, device, null))
        {
            _host.Report(SchematicStrings.Said("PLACEDEVICE", SchematicStrings.MsgClickToPlace, chosen.Tag));
        }

        return true;
    }
}
