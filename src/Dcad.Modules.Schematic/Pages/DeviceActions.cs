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

/// <summary>What is done to devices as devices: a copy, one symbol joined to another device, their parts. A part of <see cref="SchematicPages"/>.</summary>
public sealed class DeviceActions
{
    private readonly SchematicPages _pages;
    private readonly IUiHost _host;

    internal DeviceActions(SchematicPages pages)
    {
        _pages = pages;
        _host = pages.Host;
    }

    /// <summary>SR-DEV-04: Duplicates the selected device (same part, not placed).</summary>
    public bool DuplicateDevice(DeviceId? deviceId = null)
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

        if (targetId is null || !store.Current.Devices.TryGetValue(targetId.Value, out var source))
        {
            _host.Report(SchematicStrings.Said("DUPLICATEDEVICE", SchematicStrings.MsgSelectDeviceOrSymbol), MessageSeverity.Warning);
            return false;
        }

        var doc = store.Current;
        var catalog = store.Context.Parts;
        var existingTags = doc.Devices.Values.Select(d => d.Tag);
        var nextTag = DeviceParts.TryBody(doc, catalog, source, out var part)
            ? DeviceTagSuggester.Suggest(catalog, part, existingTags)
            : DeviceTagSuggester.Suggest(catalog, ProductGroupId.Generic, existingTags);
        var newDev = DeviceParts.NewLike(source, DeviceId.New(), nextTag);

        if (store.Execute(new AddDevice(newDev)) is { Succeeded: false } rejected)
        {
            _host.Report(string.Join("; ", rejected.Errors.Select(e => e.Message)), MessageSeverity.Error);
            return false;
        }

        _host.Selection.SelectEntities(new SelectionTarget { Devices = ImmutableHashSet.Create(newDev.Id) });
        _host.Report(SchematicStrings.Format(SchematicStrings.DuplicateDeviceDone, nextTag), MessageSeverity.Info);
        return true;
    }

    /// <summary>
    /// MD-03: joins a placed symbol to <paramref name="target"/>'s free matching piece (one step); says why when it cannot.
    /// </summary>
    public bool JoinSymbol(SheetId sheet, SymbolInstanceId symbol, DeviceId target)
    {
        if (_host.Store is not { } store || !store.Current.Devices.TryGetValue(target, out var device))
        {
            return false;
        }

        if (JoinCommand(store.Current, store.Context.Parts, sheet, symbol, device) is not { } command)
        {
            _host.Report(SchematicStrings.Format(SchematicStrings.JoinNoFree, device.Tag), MessageSeverity.Warning);
            return false;
        }

        var result = store.Execute(command);
        if (!result.Succeeded)
        {
            _host.Report(SchematicStrings.Format(SchematicStrings.JoinFailed, string.Join(" ", result.Errors.Select(e => e.Message))), MessageSeverity.Warning);
        }

        return result.Succeeded;
    }

    /// <summary>
    /// MD-03: typing another device's tag for a symbol of <paramref name="device"/> asks to join the symbol to that device
    /// instead of failing on a duplicate tag. True when the question was asked (the rename then does not run).
    /// </summary>
    public bool AskJoinByTag(ProjectDocument document, DeviceId device, SymbolInstanceId symbol, string tag)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (document.Devices.Values.FirstOrDefault(d => d.Id != device && string.Equals(d.Tag, tag, StringComparison.Ordinal)) is not { } target
            || document.Sheets.Values.FirstOrDefault(s => s.Symbols.TryGetValue(symbol, out var x) && x.DeviceId == device) is not { } sheet)
        {
            return false;
        }

        // ADR 0023 (same tag = same device): a symbol drawn first takes the tag of another device with no part at once - a
        // contact given a coil's tag is that relay's contact (EPLAN); one undo takes it back. A part asks first (MD-03).
        if (BothLackParts(document, sheet.Id, symbol, target))
        {
            JoinSymbol(sheet.Id, symbol, target.Id);
        }
        else
        {
            AskJoin(sheet.Id, symbol, target.Id);
        }

        return true;
    }

    /// <summary>
    /// MD-03: the step that joins a placed symbol to <paramref name="target"/>: into a free matching piece, else - with no
    /// part on either side - with its function (same tag = same device, ADR 0023); null when it cannot join.
    /// </summary>
    internal static IDocumentCommand? JoinCommand(ProjectDocument document, IPartCatalog catalog, SheetId sheet, SymbolInstanceId symbol, Device target)
    {
        if (Engine.Devices.PartMatch.ForJoin(document, catalog, sheet, symbol, target.Id) is { } match)
        {
            return new JoinSymbolToDevice(sheet, symbol, target.Id, match.Role, match.PinMap);
        }

        return BothLackParts(document, sheet, symbol, target) ? new JoinFunctionToDevice(sheet, symbol, target.Id) : null;
    }

    private static bool BothLackParts(ProjectDocument document, SheetId sheet, SymbolInstanceId symbol, Device target) =>
        DeviceParts.LacksPart(target)
        && document.Sheets.TryGetValue(sheet, out var page) && page.Symbols.TryGetValue(symbol, out var placed)
        && document.Devices.TryGetValue(placed.DeviceId, out var source) && DeviceParts.LacksPart(source);

    /// <summary>MD-03: the question asked when a symbol's device is renamed to the tag of another device.</summary>
    public void AskJoin(SheetId sheet, SymbolInstanceId symbol, DeviceId target)
    {
        if (_host.Store?.Current.Devices.TryGetValue(target, out var device) != true)
        {
            return;
        }

        var keys = SchematicStrings.JoinChoiceKeys;
        _host.Ask("JOIN", SchematicStrings.Format(SchematicStrings.JoinQuestion, device!.Tag), keys, answer =>
        {
            if (answer.Trim().StartsWith(keys[0].ToString(), StringComparison.OrdinalIgnoreCase))
            {
                JoinSymbol(sheet, symbol, target);
            }

            return null;
        });
    }

    /// <summary>SR-DEV-03: Change part for the one selected device.</summary>
    public async Task ChangePartAsync()
    {
        if (_host.Store is not { } store)
        {
            return;
        }

        if (_host.Selection.Devices.Count != 1)
        {
            _host.Report(SchematicStrings.Said("CHANGEPART", SchematicStrings.MsgSelectOneDevice), MessageSeverity.Warning);
            return;
        }

        // The command discards this task, so what goes wrong here must be said here.
        var deviceId = _host.Selection.Devices.First();
        if (!store.Current.Devices.TryGetValue(deviceId, out var device) || !DeviceParts.TryBody(store.Current, store.Context.Parts, device, out _))
        {
            _host.Report(SchematicStrings.Said("CHANGEPART", SchematicStrings.MsgPartUnknown), MessageSeverity.Warning);
            return;
        }

        // LB-11 (D-66): the part is chosen in the Part selection dialog, narrowed to the parts this device fits (SF-07,
        // MD-07); the Change part dialog then pairs the pieces and pins, and can go back for another part.
        var mapping = new ChangePartViewModel(store, deviceId, []) { ShowsList = false, CompatibleOnly = false };
        while (true)
        {
            var current = store.Current;
            var selection = new CatalogSelectionViewModel(
                SchematicStrings.Format(SchematicStrings.ChangePartChooseTitle, device.Tag),
                SchematicStrings.PartsSearch,
                SchematicStrings.ChangePartChooseNote,
                OtherParts(store),
                _host.Settings,
                _changeChoice)
            {
                NarrowLabel = SchematicStrings.PartsCompatibleOnly,
                Narrow = row => row.Key is PartId id && PartResolver.TryResolve(current, store.Context.Parts, id, out var part) && mapping.IsCompatible(part),
            };
            await _pages.Placing.ShowSelectionAsync(selection, OtherParts).ConfigureAwait(true);
            if (selection.Chosen is not PartId chosen || !PartResolver.TryResolve(store.Current, store.Context.Parts, chosen, out var newPart))
            {
                return;
            }

            mapping.SelectedPart = newPart;
            if (mapping.IsPlain)
            {
                mapping.ApplyCommand.Execute(null);
                if (mapping.Error is null)
                {
                    _host.Report(SchematicStrings.Format(SchematicStrings.PartAssigned, device.Tag, $"{newPart.Manufacturer} {newPart.Mpn}".Trim()), MessageSeverity.Success);
                    return;
                }
            }

            await _host.ShowDialogAsync(new ChangePartDialog { DataContext = mapping }).ConfigureAwait(true);
            if (!mapping.WantsAnotherPart)
            {
                return;
            }
        }

        IReadOnlyList<CatalogRow> OtherParts(DocumentStore s) =>
            [.. CatalogRows.Parts(s.Current, s.Context.Parts, _host.Library).Where(r => !(r.Key is PartId id && DeviceParts.Uses(device, id)))];
    }

    /// <summary>
    /// CR-37 b: *Assign part…* from the Devices tab. One device: Change part (its pieces and pins paired in the dialog). Several: one part
    /// chosen for all (parts of the first one's category first), each matched as Change part would, as one step; a device that would lose
    /// a drawn piece or a wired pin keeps its part and is named.
    /// </summary>
    public async Task AssignPartAsync(IReadOnlyList<DeviceId> devices)
    {
        ArgumentNullException.ThrowIfNull(devices);
        if (_host.Store is not { } store || devices.Count == 0)
        {
            return;
        }

        if (devices.Count == 1)
        {
            _host.Selection.SelectEntities(new SelectionTarget { Devices = ImmutableHashSet.Create(devices[0]) });
            await ChangePartAsync().ConfigureAwait(true);
            return;
        }

        var first = store.Current.Devices.TryGetValue(devices[0], out var device)
            && DeviceParts.TryBody(store.Current, store.Context.Parts, device, out var part) ? part.Group : (ProductGroupId?)null;
        var selection = new CatalogSelectionViewModel(
            SchematicStrings.Format(SchematicStrings.AssignPartTitle, devices.Count),
            SchematicStrings.PartsSearch,
            SchematicStrings.AssignPartNote,
            CatalogRows.Parts(store.Current, store.Context.Parts, _host.Library),
            _host.Settings,
            _changeChoice)
        {
            AcceptLabel = SchematicStrings.CatalogChoose,
            NarrowLabel = SchematicStrings.AssignPartSameKind,
            Narrow = first is not { } group ? null : row => row.Category == group.Value,
        };
        await _pages.Placing.ShowSelectionAsync(selection, s => CatalogRows.Parts(s.Current, s.Context.Parts, _host.Library)).ConfigureAwait(true);
        if (selection.Chosen is not PartId chosen || !PartResolver.TryResolve(store.Current, store.Context.Parts, chosen, out var newPart))
        {
            return;
        }

        var plan = PartAssignment.Plan(store.Current, store.Context.Parts, devices, newPart);
        if (PartAssignment.Apply(store, plan, SchematicStrings.Format(SchematicStrings.UndoAssignPart, newPart.Id)) is { } failed)
        {
            _host.Report(SchematicStrings.Said("ASSIGNPART", failed), MessageSeverity.Error);
            return;
        }

        if (plan.Changes.Count == 0 && plan.NeedChangePart.Count == 0)
        {
            _host.Report(SchematicStrings.Format(SchematicStrings.AssignPartNothing, newPart.Id), MessageSeverity.Info);
        }

        if (plan.Changes.Count > 0)
        {
            _host.Report(SchematicStrings.Format(SchematicStrings.AssignPartDone, plan.Changes.Count, newPart.Id), MessageSeverity.Success);
        }

        if (plan.NeedChangePart.Count > 0)
        {
            _host.Report(SchematicStrings.Format(SchematicStrings.AssignPartLeft, string.Join(", ", plan.NeedChangePart)), MessageSeverity.Warning);
        }
    }

    private readonly CatalogMemory _changeChoice = new();
}
