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

/// <summary>Going to a place on a page and back again (XR-05, XR-06): the history, the related symbols, the other end of a wire, what is selected. A part of <see cref="SchematicPages"/>.</summary>
public sealed class PageNavigation
{
    private readonly SchematicPages _pages;
    private readonly IUiHost _host;

    internal PageNavigation(SchematicPages pages)
    {
        _pages = pages;
        _host = pages.Host;
    }

    private readonly Stack<NavigationLocation> _backStack = [];

    private readonly Stack<NavigationLocation> _forwardStack = [];

    /// <summary>Another project: its places are not this one's.</summary>
    internal void Forget()
    {
        _backStack.Clear();
        _forwardStack.Clear();
    }

    /// <summary>PG-10: Navigates to a page by number, zone reference, or description.</summary>
    public bool GoToPage(string target)
    {
        if (_host.Store is not { } store || string.IsNullOrWhiteSpace(target))
        {
            return false;
        }

        var query = target.Trim();
        // 1. Match by exact page number
        if (int.TryParse(query, System.Globalization.CultureInfo.InvariantCulture, out var number))
        {
            if (store.Current.Sheets.Values.FirstOrDefault(s => s.Number == number) is { } matchNum)
            {
                return _pages.Open(matchNum.Id) is not null;
            }
        }

        // 2. Match by page.zone (e.g. "2.3B" or "2/3B")
        var dotIdx = query.IndexOfAny(['.', '/']);
        if (dotIdx > 0 && int.TryParse(query.AsSpan(0, dotIdx), System.Globalization.CultureInfo.InvariantCulture, out var pNum))
        {
            if (store.Current.Sheets.Values.FirstOrDefault(s => s.Number == pNum) is { } matchP)
            {
                return _pages.Open(matchP.Id) is not null;
            }
        }

        // 3. Match by description/title
        var matchTitle = store.Current.Sheets.Values.FirstOrDefault(s => s.Title.Contains(query, StringComparison.OrdinalIgnoreCase));
        if (matchTitle is not null)
        {
            return _pages.Open(matchTitle.Id) is not null;
        }

        return false;
    }

    /// <summary>XR-06: Whether there is a previous location in navigation history.</summary>
    public bool CanNavigateBack => _backStack.Count > 0;

    /// <summary>XR-06: Whether there is a forward location in navigation history.</summary>
    public bool CanNavigateForward => _forwardStack.Count > 0;

    /// <summary>XR-06: Records the active page, center, zoom, and selected entity into back history.</summary>
    public void RecordCurrentLocation()
    {
        if (_pages.Active is { } active)
        {
            var entity = active.State.Selected.Count == 1 ? (EntityRef?)active.State.Selected.First() : null;
            _backStack.Push(new NavigationLocation(active.SheetId, active.State.Viewport.Center, active.State.Viewport.Zoom, entity));
            _forwardStack.Clear();
        }
    }

    /// <summary>XR-05, XR-06: Navigates to a sheet, centering at targetPosition and selecting targetEntity.</summary>
    public bool NavigateTo(SheetId sheetId, Point2? targetPosition = null, EntityRef? targetEntity = null, bool recordHistory = true)
    {
        if (_host.Store is not { } store || !store.Current.Sheets.ContainsKey(sheetId))
        {
            return false;
        }

        // A double click's second press has started a press on the select tool already: ended here, or the view moving
        // under the still-held button reads as a drag and carries the selection to where the jump lands.
        _pages.Active?.PointerCaptureLost();
        if (recordHistory)
        {
            RecordCurrentLocation();
        }

        var editor = _pages.Open(sheetId);
        if (editor is null)
        {
            return false;
        }

        if (targetPosition is { } pos)
        {
            editor.CenterAt(pos);
        }

        if (targetEntity is { } entity)
        {
            editor.Select(entity);
        }

        return true;
    }

    /// <summary>XR-06: Navigates back to the previous location in history.</summary>
    public bool NavigateBack()
    {
        while (_backStack.Count > 0)
        {
            var target = _backStack.Pop();
            if (_host.Store?.Current.Sheets.ContainsKey(target.SheetId) == true)
            {
                if (_pages.Active is { } current)
                {
                    var entity = current.State.Selected.Count == 1 ? (EntityRef?)current.State.Selected.First() : null;
                    _forwardStack.Push(new NavigationLocation(current.SheetId, current.State.Viewport.Center, current.State.Viewport.Zoom, entity));
                }

                var editor = _pages.Open(target.SheetId);
                if (editor is not null)
                {
                    editor.CenterAt(target.Center, target.Zoom);
                    if (target.SelectedEntity is { } e)
                    {
                        editor.Select(e);
                    }

                    return true;
                }
            }
        }

        _host.Report(SchematicStrings.Said("BACK", SchematicStrings.MsgNoBack), MessageSeverity.Info);
        return false;
    }

    /// <summary>XR-06: Navigates forward to the next location in history.</summary>
    public bool NavigateForward()
    {
        while (_forwardStack.Count > 0)
        {
            var target = _forwardStack.Pop();
            if (_host.Store?.Current.Sheets.ContainsKey(target.SheetId) == true)
            {
                if (_pages.Active is { } current)
                {
                    var entity = current.State.Selected.Count == 1 ? (EntityRef?)current.State.Selected.First() : null;
                    _backStack.Push(new NavigationLocation(current.SheetId, current.State.Viewport.Center, current.State.Viewport.Zoom, entity));
                }

                var editor = _pages.Open(target.SheetId);
                if (editor is not null)
                {
                    editor.CenterAt(target.Center, target.Zoom);
                    if (target.SelectedEntity is { } e)
                    {
                        editor.Select(e);
                    }

                    return true;
                }
            }
        }

        _host.Report(SchematicStrings.Said("FORWARD", SchematicStrings.MsgNoForward), MessageSeverity.Info);
        return false;
    }

    /// <summary>SR-DEV-06: Reveal the device in the Design tab.</summary>
    public bool ShowInDesign(DeviceId? deviceId = null)
    {
        if (_host.Store is not { } store)
        {
            return false;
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
            _host.Report(SchematicStrings.Said("SHOWINDESIGN", SchematicStrings.MsgSelectDeviceOrSymbol), MessageSeverity.Warning);
            return false;
        }

        _host.ShowNavigationTab(Dcad.Modules.Schematic.Navigation.DesignTab.TabId);
        _host.Selection.SelectEntities(new SelectionTarget { Devices = ImmutableHashSet.Create(targetId.Value) });
        return true;
    }

    /// <summary>XR-05, SR-DEV-07: From a coil to its contacts and back, or cycling through a device's symbols.</summary>
    public bool GoToRelated()
    {
        if (_host.Store is not { } store)
        {
            return false;
        }

        if (_pages.Active is { } active)
        {
            if (active.SelectedSymbols.Count == 1 && active.Sheet is { } sheet && sheet.Symbols.TryGetValue(active.SelectedSymbols[0], out var currentSymbol))
            {
                var allSymbols = store.Current.Sheets.Values
                    .SelectMany(s => s.Symbols.Values.Select(sym => (Sheet: s, Symbol: sym)))
                    .Where(p => p.Symbol.DeviceId == currentSymbol.DeviceId)
                    .OrderBy(p => p.Sheet.Number)
                    .ThenBy(p => p.Symbol.Position.X)
                    .ToList();

                if (allSymbols.Count <= 1)
                {
                    _host.Report(SchematicStrings.Said("GOTORELATED", SchematicStrings.MsgNoOtherSymbols), MessageSeverity.Info);
                    return false;
                }

                var currentIndex = allSymbols.FindIndex(p => p.Symbol.Id == currentSymbol.Id);
                var next = allSymbols[(currentIndex + 1) % allSymbols.Count];
                return NavigateTo(next.Sheet.Id, next.Symbol.Position, EntityRef.Of(next.Symbol.Id));
            }

            if (active.SelectedWires.Count == 1)
            {
                return GoToOtherEnd();
            }
        }

        _host.Report(SchematicStrings.Said("GOTORELATED", SchematicStrings.MsgSelectSymbolOrWire), MessageSeverity.Warning);
        return false;
    }

    /// <summary>XR-05, SR-WT-09: Jumps to the other off-sheet end of the selected wire.</summary>
    public bool GoToOtherEnd()
    {
        if (_host.Store is not { } store || _pages.Active is not { } active || active.Sheet is not { } activeSheet)
        {
            _host.Report(SchematicStrings.Said("GOTOOTHEREND", SchematicStrings.MsgSelectOffSheetWire), MessageSeverity.Warning);
            return false;
        }

        WireGraphic? activeGraphic = null;
        WireId? wireId = null;
        if (active.SelectedWireGraphics.Count == 1 && activeSheet.WireGraphics.TryGetValue(active.SelectedWireGraphics[0], out var gDirect))
        {
            activeGraphic = gDirect;
            wireId = gDirect.WireId;
        }
        else if (active.SelectedWires.Count == 1)
        {
            wireId = active.SelectedWires[0];
            activeGraphic = activeSheet.WireGraphics.Values.FirstOrDefault(g => g.WireId == wireId);
        }

        if (wireId is null || activeGraphic is null || (activeGraphic.Start is not OffSheetAnchor && activeGraphic.End is not OffSheetAnchor))
        {
            _host.Report(SchematicStrings.Said("GOTOOTHEREND", SchematicStrings.MsgSelectOffSheetWire), MessageSeverity.Warning);
            return false;
        }

        foreach (var s in store.Current.Sheets.Values.OrderBy(s => s.Number))
        {
            foreach (var g in s.WireGraphics.Values)
            {
                if (g.WireId == wireId && (s.Id != activeSheet.Id || g.Id != activeGraphic.Id) && (g.Start is OffSheetAnchor || g.End is OffSheetAnchor))
                {
                    var targetPos = g.Start is OffSheetAnchor sOff ? sOff.Position : ((OffSheetAnchor)g.End).Position;
                    return NavigateTo(s.Id, targetPos, EntityRef.Of(g.Id));
                }
            }
        }

        _host.Report(SchematicStrings.Said("GOTOOTHEREND", SchematicStrings.MsgNoCounterpart), MessageSeverity.Info);
        return false;
    }

    /// <summary>XR-07, SR-DEV-05: Shows all symbol locations for a device across sheets and jumps on selection.</summary>
    public async Task ShowAllLocationsAsync(DeviceId? deviceId = null)
    {
        if (_host.Store is not { } store)
        {
            return;
        }

        var devId = deviceId
            ?? (_pages.Active?.SelectedSymbols.Count == 1 && _pages.Active.Sheet is { } activeSheet && activeSheet.Symbols.TryGetValue(_pages.Active.SelectedSymbols[0], out var sym) ? sym.DeviceId : (DeviceId?)null)
            ?? (_host.Selection.Devices.Count == 1 ? _host.Selection.Devices.First() : (DeviceId?)null);

        if (devId is null)
        {
            _host.Report(SchematicStrings.Said("SHOWLOCATIONS", SchematicStrings.MsgSelectDeviceOrSymbol), MessageSeverity.Warning);
            return;
        }

        var viewModel = new DeviceLocationsViewModel(store, devId.Value, _pages.Active?.SheetId, _pages.Active?.SelectedSymbols.Count == 1 ? _pages.Active.SelectedSymbols[0] : null);
        var dialog = new DeviceLocationsDialog { DataContext = viewModel };
        viewModel.JumpRequested += (_, loc) =>
        {
            dialog.Close(true);
            NavigateTo(loc.SheetId, loc.Position, EntityRef.Of(loc.SymbolId));
        };

        await _host.ShowDialogAsync(dialog).ConfigureAwait(true);
    }

    /// <summary>
    /// Shows the shared selection on a page (M5-T10, "click to zoom to entity"): the page the selection names if it
    /// draws any of it, else the active page if it does, else the lowest-numbered page that does, opened and zoomed to
    /// the selection; a selection that is only a page opens it. False when no page draws any of it.
    /// </summary>
    public bool Reveal()
    {
        if (_host.Store is not { } store)
        {
            return false;
        }

        var selection = _host.Selection;
        bool Shows(Sheet sheet) =>
            sheet.Symbols.Values.Any(s => selection.Devices.Contains(s.DeviceId) || selection.Symbols.Contains(s.Id))
            || sheet.WireGraphics.Values.Any(g => selection.Wires.Contains(g.WireId))
            || selection.Entities.Any(e => (e.Kind == EntityKind.Label && sheet.Labels.ContainsKey(new SignalLabelId(e.Id)))
                || (e.Kind == EntityKind.Text && sheet.Texts.ContainsKey(new TextNoteId(e.Id)))); // DP-G3: a found label or text

        var document = store.Current;
        var named = selection.Sheet is { } namedId && document.Sheets.TryGetValue(namedId, out var namedPage) ? namedPage : null;
        var target = named is not null && Shows(named)
            ? named.Id
            : _pages.Active is { Sheet: { } active } && Shows(active)
                ? active.Id
                : document.Sheets.Values.OrderBy(s => s.Number).FirstOrDefault(Shows)?.Id;
        if (target is null)
        {
            var onlyAPage = named is not null && selection.Devices.Count == 0 && selection.Wires.Count == 0 && selection.Symbols.Count == 0;
            return onlyAPage && _pages.Open(named!.Id) is not null;
        }

        _pages.Open(target.Value)?.ZoomToSelection();
        return true;
    }
}
