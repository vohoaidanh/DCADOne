// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Canvas.Tools;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Engine.Devices;
using Dcad.Modules.Schematic.Devices;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>Symbol-first placing (SF-03, SF-04, SF-06, ADR 0023 §3): a library symbol in hand makes a device with no part and one
/// function of the symbol's block, or a device of the part chosen in the Tool tab.</summary>
public sealed partial class SheetEditorViewModel
{
    private SymbolSession? _symbolSession;
    private DeviceId _lastSymbolDevice;

    /// <summary>What placing symbols remembers between them; the pages of one host share it.</summary>
    public SymbolDefaults SymbolDefaults { get; init; } = new();

    /// <summary>
    /// PLACESYM: takes <paramref name="symbolRef"/> in hand; each click makes a device with no part and one function of the
    /// symbol's block (with <paramref name="value"/> or the last one placed for the block) until Esc. False when the project and
    /// the library have no such symbol; a value that is not one is reported and the device is placed without it.
    /// </summary>
    public bool UsePlaceSymbol(SymbolRef symbolRef, string? value = null)
    {
        var document = _store.Current;
        var catalog = _store.Context.Parts;
        if (!SymbolPlacement.TryCreate(document, catalog, symbolRef, null, out var bare, out _))
        {
            return false;
        }

        var text = value ?? (SymbolDefaults.LastValues.TryGetValue(bare.Block, out var last) ? last : string.Empty);
        var placement = bare;
        if (text.Length > 0)
        {
            if (SymbolPlacement.TryCreate(document, catalog, symbolRef, text, out var valued, out var error))
            {
                placement = valued;
            }
            else
            {
                Message?.Invoke(this, new EditorMessage(error, MessageSeverity.Warning));
                text = string.Empty;
            }
        }

        var session = new SymbolSession { Symbol = symbolRef, Placement = placement, ValueText = text };
        AimAtItsDevice(session);

        ArmSymbolTool(session);
        TakenInHand(Dcad.Sdk.Library.CatalogItemKey.Of(symbolRef));
        return true;
    }

    /// <summary>
    /// The device the next click is for, when there is one to expect: the kit begun last; and for a contact the relay whose coil has none
    /// yet (CR-55) - a contact drawn after its coil is that relay's, its tag shows on the ghost and in the Tool tab, where another is chosen.
    /// </summary>
    private void AimAtItsDevice(SymbolSession session)
    {
        var choices = Choices(session);
        if ((choices.FirstOrDefault(c => !c.IsNew && !c.Adds && c.Device == _lastSymbolDevice) ?? CoilWithoutContact(session, choices)) is { } expected)
        {
            session.Target = expected.Device;
            session.TargetRole = expected.Role;
            session.TargetAdds = expected.Adds;
        }
    }

    private static readonly FunctionTypeId Coil = FunctionTypeId.Parse("dcad/coil");

    private DeviceChoice? CoilWithoutContact(SymbolSession session, IReadOnlyList<DeviceChoice> choices)
    {
        var document = _store.Current;
        var catalog = _store.Context.Parts;
        FunctionKind Kind(FunctionTypeId type) => FunctionTypes.TryFind(document, catalog, type, out var block) ? FunctionKinds.Of(block) : FunctionKind.Other;
        // A contact by its links and by its letter: a push-button closes a contact too, and is an S.
        if (Kind(session.Placement.Block) is FunctionKind.Other or FunctionKind.Coil
            || TagPrefixes.For(catalog, session.Placement.Block) != TagPrefixes.For(catalog, Coil))
        {
            return null;
        }

        var drawn = document.Sheets.Values.SelectMany(s => s.Symbols.Values).GroupBy(s => s.DeviceId).ToDictionary(g => g.Key, g => g.SelectMany(s => s.Functions).ToHashSet());
        bool Draws(Device device, bool coil) =>
            drawn.TryGetValue(device.Id, out var ids) && DeviceParts.TryBody(document, catalog, device, out var body)
            && PartFunctions.Of(document, catalog, body).Any(f => ids.Contains(f.Id) && Kind(f.Type) is var kind && kind != FunctionKind.Other && kind == FunctionKind.Coil == coil);
        return choices.Where(c => c.Device is { } id && Draws(document.Devices[id], coil: true) && !Draws(document.Devices[id], coil: false))
            .OrderByDescending(c => c.Device!.Value.Value) // the coil drawn last
            .FirstOrDefault();
    }

    /// <summary>V: the Tool tab's value box takes the focus; false when the symbol in hand takes no value.</summary>
    public bool PlacementFocusValue()
    {
        if (_activeTool is PlaceSymbolTool && PlacementOptions?.Symbol is { HasValue: true } options)
        {
            options.RequestFocusValue();
            return true;
        }

        return false;
    }

    /// <summary>Esc with a device chosen or a kit under way: back to a new device of the symbol, the tool stays (SF-06).</summary>
    private bool LeaveSymbolDevice()
    {
        if (_activeTool is not PlaceSymbolTool || _symbolSession is not { } session || (!session.Following && session.Target is null))
        {
            return false;
        }

        session.EndDevice();
        ArmSymbolTool(session);
        return true;
    }

    private void ArmSymbolTool(SymbolSession session)
    {
        PlaceSymbolTool tool;
        Func<string> deviceText;
        if (session.Target is { } adding && session.TargetAdds)
        {
            tool = new PlaceSymbolTool(adding, SymbolInstanceId.New, session.Placement.Role)
            {
                Drawing = role => SymbolDrawing(session, role),
                Card = (role, by, mirror) => session.Placement.Card(_store.Current, _store.Context.Parts, role, by, mirror),
                Placing = (sheet, symbol) =>
                {
                    var device = _store.Current.Devices[adding];
                    var (function, made) = session.Placement.FunctionFor(_store.Current, _store.Context.Parts, device);
                    _deviceFromPart = adding;
                    session.NoteClick(adding, function);
                    return new PlaceFunction(sheet, Drawing(symbol, function, session.Placement.Symbol), made);
                },
            };
            deviceText = () => _store.Current.Devices.TryGetValue(adding, out var shown) ? shown.Tag : string.Empty;
        }
        else if (session.Target is { } target)
        {
            var roles = session.Following ? [.. session.Remaining] : new List<string> { session.TargetRole ?? session.Placement.Role };
            tool = new PlaceSymbolTool(target, SymbolInstanceId.New, roles[0])
            {
                Variants = roles,
                Drawing = role => DrawingOf(target, role),
                Card = (role, by, mirror) => CardOf(target, role, by, mirror),
                Placing = (sheet, symbol) =>
                {
                    _deviceFromPart = target;
                    session.NoteClick(target, symbol.Only);
                    var partless = _store.Current.Devices.TryGetValue(target, out var device) && device.Parts.Count == 0;
                    return new PlaceSymbol(sheet, partless && !symbol.IsBox ? symbol with { Symbol = session.Symbol } : symbol);
                },
            };
            deviceText = () => _store.Current.Devices.TryGetValue(target, out var shown) ? shown.Tag : string.Empty;
        }
        else
        {
            tool = new PlaceSymbolTool(default, SymbolInstanceId.New, session.Placement.Role)
            {
                Variants = session.Placement.Roles,
                Drawing = role => SymbolDrawing(session, role),
                Card = (role, by, mirror) => session.Placement.Card(_store.Current, _store.Context.Parts, role, by, mirror),
                Placing = (sheet, symbol) => PlaceNewDevice(session, sheet, symbol),
            };
            deviceText = () => SchematicStrings.Format(SchematicStrings.ToolOptionNewDevice, NextSymbolTag(session));
        }

        UseTool(tool, "PLACESYM", singleShot: false);
        _symbolSession = session;
        var options = new PlaceToolOptionsViewModel(this, tool, deviceText, repeats: true) { Symbol = SymbolOptions(session, deviceText) };
        PlacementOptions = options;
        ClaimPlacementKeys();
    }

    private PlaceSymbolOptionsViewModel SymbolOptions(SymbolSession session, Func<string> deviceText)
    {
        List<DeviceChoice> choices;
        DeviceChoice selected;
        if (session.Following && session.Target is { } kit)
        {
            selected = new DeviceChoice(kit, session.Remaining[0], deviceText());
            choices = [selected];
        }
        else
        {
            choices = Choices(session);
            selected = choices.FirstOrDefault(c => c.Device == session.Target && c.Adds == session.TargetAdds && (c.IsNew || c.Role == session.TargetRole)) ?? choices[0];
        }

        var placement = session.Placement;
        var partChoices = PartChoicesOf(session);
        return new PlaceSymbolOptionsViewModel(
            SymbolDefaults,
            placement.TakesValue,
            placement.Unit,
            [],
            session.ValueText,
            choices,
            selected,
            hasKit: placement.Roles.Count > 1,
            partChoices,
            partChoices.FirstOrDefault(c => c.Part == session.ChosenPart) ?? partChoices[0],
            text => SetSymbolValue(session, text),
            choice =>
            {
                session.Target = choice.Device;
                session.TargetRole = choice.IsNew ? null : choice.Role;
                session.TargetAdds = choice.Adds;
                session.Following = false;
                session.Remaining.Clear();
                ArmSymbolTool(session);
            },
            choice => ChooseSymbolPart(session, choice),
            ClaimPlacementKeys);
    }

    /// <summary>The Part combo (SF-07): no part yet, then each part of the project or the library that draws the symbol, by MPN.</summary>
    private List<PartChoice> PartChoicesOf(SymbolSession session)
    {
        var document = _store.Current;
        var catalog = _store.Context.Parts;
        var choices = new List<PartChoice> { new(null, SchematicStrings.ToolOptionNoPart) };
        choices.AddRange(document.LocalParts.Values.Concat(catalog.Parts)
            .DistinctBy(p => p.Id)
            .Where(p => PartFunctions.Of(document, catalog, p).Any(m => SymbolResolver.SymbolOf(document, catalog, m) == session.Symbol))
            .OrderBy(p => p.Mpn, StringComparer.OrdinalIgnoreCase)
            .Select(p => new PartChoice(p.Id, $"{p.Mpn} · {p.Manufacturer}")));
        return choices;
    }

    /// <summary>A real part (or no part again) is put in hand; the Tool tab is rebuilt for it.</summary>
    private void ChooseSymbolPart(SymbolSession session, PartChoice choice)
    {
        var document = _store.Current;
        var catalog = _store.Context.Parts;
        SymbolPlacement? placement;
        if (choice.Part is { } id && PartResolver.TryResolve(document, catalog, id, out var part))
        {
            placement = SymbolPlacement.ForPart(document, catalog, session.Symbol, part);
            session.ChosenPart = placement is null ? null : id;
        }
        else
        {
            placement = SymbolPlacement.TryCreate(document, catalog, session.Symbol, session.ValueText, out var generic, out _) ? generic : null;
            session.ChosenPart = null;
        }

        if (placement is null)
        {
            return;
        }

        session.Placement = placement;
        session.EndDevice();
        ArmSymbolTool(session);
    }

    /// <summary>
    /// The Device combo (SF-06): a new device, then each device that lacks a role this symbol draws; with no part in hand, each
    /// device with no part can take one more function of the symbol's block (ADR 0023 §3: same tag, same device).
    /// </summary>
    private List<DeviceChoice> Choices(SymbolSession session)
    {
        var document = _store.Current;
        var catalog = _store.Context.Parts;
        var choices = new List<DeviceChoice> { new(null, session.Placement.Role, SchematicStrings.Format(SchematicStrings.ToolOptionNewDevice, NextSymbolTag(session))) };
        var placed = document.Sheets.Values.SelectMany(s => s.Symbols.Values).GroupBy(s => s.DeviceId).ToDictionary(g => g.Key, g => g.SelectMany(s => s.Functions).ToHashSet());
        foreach (var device in document.Devices.Values.OrderBy(d => d.Tag, StringComparer.OrdinalIgnoreCase))
        {
            if (!DeviceParts.TryBody(document, catalog, device, out var part))
            {
                continue;
            }

            // A device with no part takes the symbol for a function of its block; a part's function names its own symbol.
            var partless = device.Parts.Count == 0;
            var done = placed.GetValueOrDefault(device.Id) ?? [];
            foreach (var map in SymbolResolver.Maps(document, catalog, part).Where(m => !done.Contains(m.Id)
                         && (partless ? m.Type == session.Placement.Block : SymbolResolver.SymbolOf(document, catalog, m) == session.Symbol)))
            {
                choices.Add(new DeviceChoice(device.Id, map.Id, $"{device.Tag} · {map.Id}"));
            }

            if (partless && session.Placement.Part is null && DeviceParts.LacksPart(device))
            {
                var name = session.Placement.LibrarySymbol.DisplayName(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName);
                choices.Add(new DeviceChoice(device.Id, SymbolFirst.NextId(device, session.Placement.Block), SchematicStrings.Format(SchematicStrings.ToolOptionAddFunction, device.Tag, name)) { Adds = true });
            }
        }

        return choices;
    }

    private string NextSymbolTag(SymbolSession session) =>
        session.Placement.SuggestTag(_store.Context.Parts, _store.Current.Devices.Values.Select(d => d.Tag));

    private Transaction PlaceNewDevice(SymbolSession session, SheetId sheet, SymbolInstance symbol)
    {
        var placement = session.Placement;
        var tag = NextSymbolTag(session);
        var (device, function, made) = placement.NewDevice(_store.Current, _store.Context.Parts, DeviceId.New(), tag);
        _deviceFromPart = device.Id;
        session.NoteClick(device.Id, function);
        var placed = Drawing(symbol with { DeviceId = device.Id }, function, made is null ? null : placement.Symbol);
        IDocumentCommand drawing = made is null ? new PlaceSymbol(sheet, placed) : new PlaceFunction(sheet, placed, made);
        return new Transaction(SchematicStrings.Format(SchematicStrings.UndoPlace, tag), [new AddDevice(device), drawing]);
    }

    /// <summary>The symbol of a click, drawing <paramref name="function"/> - alone by <paramref name="chosen"/>, or on its card (CR-51).</summary>
    private static SymbolInstance Drawing(SymbolInstance symbol, string function, SymbolRef? chosen) =>
        symbol.IsBox ? symbol.WithOnly(function) : symbol with { Function = function, Symbol = chosen };

    /// <summary>A click placed a symbol: what is in hand next (the rest of a kit, or back to a new device) is decided here.</summary>
    private void AfterSymbolClick()
    {
        if (_symbolSession is not { Clicked: true } session)
        {
            return;
        }

        session.Clicked = false;
        _lastSymbolDevice = session.LastDevice;
        var placement = session.Placement;
        if (session.Following)
        {
            session.Remaining.Remove(session.LastRole ?? string.Empty);
            if (session.Remaining.Count == 0 || !SymbolDefaults.PlaceRemaining)
            {
                session.EndDevice();
            }

            ArmSymbolTool(session);
            return;
        }

        if (session.Target is not null)
        {
            session.EndDevice();
            AimAtItsDevice(session); // the next coil still without a contact, else a new device
            ArmSymbolTool(session);
            return;
        }

        if (placement.TakesValue)
        {
            SymbolDefaults.LastValues[placement.Block] = session.ValueText;
        }

        if (SymbolDefaults.PlaceRemaining && placement.Roles.Count > 1)
        {
            session.Following = true;
            session.Target = session.LastDevice;
            session.Remaining.AddRange(placement.Roles.Where(r => r != session.LastRole));
            ArmSymbolTool(session);
        }
    }

    /// <summary>The value typed in the Tool tab; null = applied, else the message to show.</summary>
    private string? SetSymbolValue(SymbolSession session, string text)
    {
        if (SymbolPlacement.TryCreate(_store.Current, _store.Context.Parts, session.Symbol, text, out var placement, out var error))
        {
            session.Placement = placement;
            session.ValueText = text.Trim();
            return null;
        }

        return error;
    }

    /// <summary>What a role draws, kept while the document and the part stay: the tool asks on every pointer move.</summary>
    private SymbolDef? SymbolDrawing(SymbolSession session, string? role)
    {
        var document = _store.Current;
        var placement = session.Placement;
        if (session.Cached is { } known && ReferenceEquals(known.Document, document) && ReferenceEquals(known.Placement, placement) && known.Role == role)
        {
            return known.Drawing;
        }

        var drawing = placement.Drawing(document, _store.Context.Parts, role);
        session.Cached = (document, placement, role, drawing);
        return drawing;
    }

    private sealed class SymbolSession
    {
        public required SymbolRef Symbol { get; init; }

        public required SymbolPlacement Placement { get; set; }

        /// <summary>A real part chosen in the Tool tab's Part combo; null = no part yet (SF-07).</summary>
        public PartId? ChosenPart { get; set; }

        /// <summary>The value as typed and applied; empty = none.</summary>
        public string ValueText { get; set; } = string.Empty;

        /// <summary>An existing device the next click adds a symbol to; null = a new device.</summary>
        public DeviceId? Target { get; set; }

        public string? TargetRole { get; set; }

        /// <summary>The click adds a function to <see cref="Target"/> (a device with no part) instead of drawing one it has.</summary>
        public bool TargetAdds { get; set; }

        /// <summary>A kit under way: <see cref="Target"/> is the device just made and <see cref="Remaining"/> its roles still to place.</summary>
        public bool Following { get; set; }

        public List<string> Remaining { get; } = [];

        public bool Clicked { get; set; }

        public DeviceId LastDevice { get; private set; }

        public string? LastRole { get; private set; }

        public (ProjectDocument Document, SymbolPlacement Placement, string? Role, SymbolDef? Drawing)? Cached { get; set; }

        public void NoteClick(DeviceId device, string? role)
        {
            Clicked = true;
            LastDevice = device;
            LastRole = role;
        }

        public void EndDevice()
        {
            Target = null;
            TargetRole = null;
            TargetAdds = false;
            Following = false;
            Remaining.Clear();
        }
    }
}
