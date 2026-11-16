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

/// <summary>Symbol-first placing (S2b, SF-03, SF-04, SF-06): a library symbol in hand makes a device of its template part.</summary>
public sealed partial class SheetEditorViewModel
{
    private SymbolSession? _symbolSession;
    private DeviceId _lastSymbolDevice;

    /// <summary>What placing symbols remembers between them; the pages of one host share it.</summary>
    public SymbolDefaults SymbolDefaults { get; init; } = new();

    /// <summary>
    /// PLACESYM: takes <paramref name="symbolRef"/> in hand; each click makes a device of the symbol's template part (with
    /// <paramref name="value"/> or the last one placed, its derived part) until Esc. False when the project and the library
    /// have no such symbol; a value that is not one is reported and the template is placed.
    /// </summary>
    public bool UsePlaceSymbol(SymbolRef symbolRef, string? value = null)
    {
        var document = _store.Current;
        var catalog = _store.Context.Parts;
        if (!SymbolPlacement.TryCreate(document, catalog, symbolRef, null, out var bare, out _))
        {
            return false;
        }

        var text = value ?? (SymbolDefaults.LastValues.TryGetValue(bare.Template.Id, out var last) ? last : string.Empty);
        var placement = bare;
        if (text.Length > 0)
        {
            if (SymbolPlacement.TryCreate(document, catalog, symbolRef, text, out var valued, out var error))
            {
                placement = valued;
            }
            else
            {
                Message?.Invoke(this, new EditorMessage(ValueProblem(bare.Template, text, error), MessageSeverity.Warning));
                text = string.Empty;
            }
        }

        var session = new SymbolSession { Symbol = symbolRef, Placement = placement, ValueText = text };
        var initial = Choices(session).FirstOrDefault(c => !c.IsNew && c.Device == _lastSymbolDevice);
        if (initial is not null)
        {
            session.Target = initial.Device;
            session.TargetRole = initial.Role;
        }

        ArmSymbolTool(session);
        return true;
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
        if (session.Target is { } bindTo && session.Binds && LibrarySymbolOf(session.Symbol) is { } library)
        {
            tool = new PlaceSymbolTool(bindTo, SymbolInstanceId.New, null)
            {
                Drawing = _ => BoundDrawing(bindTo, library, session.Channel),
                Placing = (sheet, symbol) =>
                {
                    _deviceFromPart = bindTo;
                    session.NoteClick(bindTo, null);
                    var binding = PartMatch.BindFree(_store.Current, _store.Context.Parts, bindTo, library, session.Channel);
                    if (binding is null)
                    {
                        Message?.Invoke(this, new EditorMessage(SchematicStrings.Format(SchematicStrings.NoFreeChannel, DeviceTag(bindTo)), MessageSeverity.Warning));
                    }

                    return new PlaceSymbol(sheet, symbol with { SymbolId = null, Library = library.Id, Binding = binding ?? ValueDictionary<string, LocalPinRef>.Empty });
                },
            };
            deviceText = () => DeviceTag(bindTo);
        }
        else if (session.Target is { } target)
        {
            var roles = session.Following ? [.. session.Remaining] : new List<string> { session.TargetRole ?? session.Placement.Role };
            tool = new PlaceSymbolTool(target, SymbolInstanceId.New, roles[0])
            {
                Variants = roles,
                Drawing = role => DrawingOf(target, role),
                Placing = (sheet, symbol) =>
                {
                    _deviceFromPart = target;
                    session.NoteClick(target, symbol.SymbolId);
                    return new PlaceSymbol(sheet, symbol);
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
            selected = choices.FirstOrDefault(c => c.Device == session.Target && (c.IsNew || (c.Binds ? session.Binds : !session.Binds && c.Role == session.TargetRole))) ?? choices[0];
        }

        var placement = session.Placement;
        var partChoices = PartChoicesOf(session);
        var channels = selected.Binds && selected.Device is { } bound ? ChannelChoicesOf(session, bound) : [];
        return new PlaceSymbolOptionsViewModel(
            SymbolDefaults,
            placement.TakesValue,
            placement.Unit,
            placement.Presets,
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
                session.TargetRole = choice.IsNew || choice.Binds ? null : choice.Role;
                session.Binds = choice.Binds;
                session.Channel = null;
                session.Following = false;
                session.Remaining.Clear();
                ArmSymbolTool(session);
            },
            choice => ChooseSymbolPart(session, choice),
            ClaimPlacementKeys,
            channels,
            channels.FirstOrDefault(c => c.Pin == session.Channel) ?? channels.FirstOrDefault(),
            channel =>
            {
                session.Channel = channel.Pin;
                ArmSymbolTool(session);
            });
    }

    /// <summary>The Part combo (SF-07): the generic part, then each part of the project or the library that draws the symbol, by MPN.</summary>
    private List<PartChoice> PartChoicesOf(SymbolSession session)
    {
        var document = _store.Current;
        var catalog = _store.Context.Parts;
        var generic = SymbolPlacement.TryCreate(document, catalog, session.Symbol, null, out var bare, out _) ? bare.Template : session.Placement.Template;
        var choices = new List<PartChoice> { new(null, SchematicStrings.Format(SchematicStrings.ToolOptionGenericPart, generic.Description)) };
        choices.AddRange(document.LocalParts.Values.Concat(catalog.Parts)
            .DistinctBy(p => p.Id)
            .Where(p => p.Id != generic.Id && p.DerivedFrom is null && !PartTemplates.IsGeneric(p with { Template = null }) && p.SymbolMaps.Any(m => m.Symbol == session.Symbol))
            .OrderBy(p => p.Mpn, StringComparer.OrdinalIgnoreCase)
            .Select(p => new PartChoice(p.Id, $"{p.Mpn} · {p.Manufacturer}")));
        return choices;
    }

    /// <summary>A real part (or the generic one again) is put in hand in place of the template; the Tool tab is rebuilt for it.</summary>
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

    /// <summary>The Device combo (SF-06): a new device, then each device that lacks a role this symbol draws.</summary>
    private List<DeviceChoice> Choices(SymbolSession session)
    {
        var document = _store.Current;
        var catalog = _store.Context.Parts;
        var choices = new List<DeviceChoice> { new(null, session.Placement.Role, SchematicStrings.Format(SchematicStrings.ToolOptionNewDevice, NextSymbolTag(session))) };
        var placed = document.Sheets.Values.SelectMany(s => s.Symbols.Values).GroupBy(s => s.DeviceId).ToDictionary(g => g.Key, g => g.Select(s => s.SymbolId).ToHashSet());
        foreach (var device in document.Devices.Values.OrderBy(d => d.Tag, StringComparer.OrdinalIgnoreCase))
        {
            if (!PartResolver.TryResolve(document, catalog, device.PartId, out var part))
            {
                continue;
            }

            var done = placed.GetValueOrDefault(device.Id) ?? [];
            foreach (var map in SymbolResolver.Maps(document, catalog, part).Where(m => m.Symbol == session.Symbol && !done.Contains(m.Role)))
            {
                choices.Add(new DeviceChoice(device.Id, map.Role, $"{device.Tag} · {map.Role}"));
            }
        }

        // MD-14: a symbol whose first required pin takes an I/O kind binds to any device with a free channel of that kind.
        if (LibrarySymbolOf(session.Symbol) is { } library && library.IoKind is { } kind)
        {
            foreach (var device in document.Devices.Values.OrderBy(d => d.Tag, StringComparer.OrdinalIgnoreCase))
            {
                if (PartMatch.FreeChannels(document, catalog, device.Id, kind).Count is var free and > 0)
                {
                    choices.Add(new DeviceChoice(device.Id, string.Empty, SchematicStrings.Format(SchematicStrings.ToolOptionFreeChannels, device.Tag, SchematicStrings.IoKindName(kind), free.ToString(CultureInfo.InvariantCulture)), Binds: true));
                }
            }
        }

        return choices;
    }

    /// <summary>MD-14: the device's free channels of the kind the symbol's first required pin takes.</summary>
    private List<ChannelChoice> ChannelChoicesOf(SymbolSession session, DeviceId device)
    {
        if (LibrarySymbolOf(session.Symbol)?.IoKind is not { } kind)
        {
            return [];
        }

        return PartMatch.FreeChannels(_store.Current, _store.Context.Parts, device, kind)
            .Select(p => new ChannelChoice(p.Pins[0], p.Channel.Length > 0 ? $"{p.Pins[0]}  {p.Channel}" : p.Pins[0].ToString()))
            .ToList();
    }

    private LibrarySymbol? LibrarySymbolOf(SymbolRef symbol) =>
        SymbolResolver.TryResolveLibrary(_store.Current, _store.Context.Parts, symbol, out var found) ? found : null;

    private string DeviceTag(DeviceId device) => _store.Current.Devices.TryGetValue(device, out var shown) ? shown.Tag : string.Empty;

    /// <summary>The ghost of a bound symbol: as it would be bound now; none when nothing is free.</summary>
    /// <summary>
    /// The ghost of a bound I/O symbol. It is asked on every pointer move, so it is worked out once per document
    /// snapshot, device, symbol and start channel.
    /// </summary>
    private SymbolDef? BoundDrawing(DeviceId device, LibrarySymbol library, LocalPinRef? from)
    {
        var document = _store.Current;
        var key = (device, library.Id, from);

        // The snapshot is compared by reference: a document's own equality walks the whole model.
        if (_boundGhost is { } cached && ReferenceEquals(cached.Document, document) && cached.Key == key)
        {
            return cached.Drawing;
        }

        var catalog = _store.Context.Parts;
        var drawing = document.Devices.TryGetValue(device, out var target) && PartResolver.TryResolve(document, catalog, target.PartId, out var part)
            && PartMatch.BindFree(document, catalog, device, library, from) is { } binding
            ? SymbolResolver.ForInstance(document, catalog, part, new SymbolInstance { Id = default, DeviceId = device, Library = library.Id, Binding = binding })
            : null;
        _boundGhost = (document, key, drawing);
        return drawing;
    }

    private (ProjectDocument Document, (DeviceId Device, SymbolRef Symbol, LocalPinRef? From) Key, SymbolDef? Drawing)? _boundGhost;

    /// <summary>MD-14: takes an I/O symbol in hand already bound to <paramref name="device"/>, from <paramref name="channel"/> on.</summary>
    public bool UsePlaceSymbolOn(SymbolRef symbol, DeviceId device, LocalPinRef? channel)
    {
        if (!UsePlaceSymbol(symbol) || _symbolSession is not { } session)
        {
            return false;
        }

        session.Target = device;
        session.TargetRole = null;
        session.Binds = true;
        session.Channel = channel;
        ArmSymbolTool(session);
        return true;
    }

    private string NextSymbolTag(SymbolSession session) =>
        DeviceTagSuggester.Suggest(session.Placement.Part, _store.Current.Devices.Values.Select(d => d.Tag));

    private Transaction PlaceNewDevice(SymbolSession session, SheetId sheet, SymbolInstance symbol)
    {
        var placement = session.Placement;
        var tag = NextSymbolTag(session);
        var device = new Device { Id = DeviceId.New(), Tag = tag, PartId = placement.Part.Id, Description = placement.Part.Description };
        _deviceFromPart = device.Id;
        session.NoteClick(device.Id, symbol.SymbolId);
        List<IDocumentCommand> commands = [.. placement.SetupCommands(_store.Current, _store.Context.Parts), new AddDevice(device), new PlaceSymbol(sheet, symbol with { DeviceId = device.Id })];
        return new Transaction(SchematicStrings.Format(SchematicStrings.UndoPlace, tag), commands);
    }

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

        if (session.Target is { } target && session.Binds)
        {
            // MD-14: stay on the device; the next click binds the next free channel of the kind (HS_03, HS_04, ...).
            if (PartMatch.BindFree(_store.Current, _store.Context.Parts, target, LibrarySymbolOf(session.Symbol)!, session.Channel) is null)
            {
                session.EndDevice();
            }

            ArmSymbolTool(session);
            return;
        }

        if (session.Target is not null)
        {
            session.EndDevice();
            ArmSymbolTool(session);
            return;
        }

        if (placement.TakesValue)
        {
            SymbolDefaults.LastValues[placement.Template.Id] = session.ValueText;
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

        return ValueProblem(session.Placement.Template, text, error);
    }

    private static string ValueProblem(Part template, string text, string error) =>
        PartTemplates.TryNormalizeValue(template, text, out _, out _)
            ? error
            : SchematicStrings.Format(SchematicStrings.ValueInvalid, text.Trim());

    /// <summary>What a role draws, kept while the document and the part stay: the tool asks on every pointer move.</summary>
    private SymbolDef? SymbolDrawing(SymbolSession session, string? role)
    {
        var document = _store.Current;
        var part = session.Placement.Part.Id;
        if (session.Cached is { } known && ReferenceEquals(known.Document, document) && known.Part == part && known.Role == role)
        {
            return known.Drawing;
        }

        var drawing = session.Placement.Drawing(document, _store.Context.Parts, role);
        session.Cached = (document, part, role, drawing);
        return drawing;
    }

    private sealed class SymbolSession
    {
        public required SymbolRef Symbol { get; init; }

        public required SymbolPlacement Placement { get; set; }

        /// <summary>A real part chosen in the Tool tab's Part combo; null = the generic part of the symbol (SF-07).</summary>
        public PartId? ChosenPart { get; set; }

        /// <summary>The value as typed and applied; empty = none.</summary>
        public string ValueText { get; set; } = string.Empty;

        /// <summary>An existing device the next click adds a symbol to; null = a new device.</summary>
        public DeviceId? Target { get; set; }

        public string? TargetRole { get; set; }

        /// <summary>MD-14: the symbol is bound to free channels of <see cref="Target"/>, from <see cref="Channel"/> on.</summary>
        public bool Binds { get; set; }

        public LocalPinRef? Channel { get; set; }

        /// <summary>A kit under way: <see cref="Target"/> is the device just made and <see cref="Remaining"/> its roles still to place.</summary>
        public bool Following { get; set; }

        public List<string> Remaining { get; } = [];

        public bool Clicked { get; set; }

        public DeviceId LastDevice { get; private set; }

        public string? LastRole { get; private set; }

        public (ProjectDocument Document, PartId Part, string? Role, SymbolDef? Drawing)? Cached { get; set; }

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
            Binds = false;
            Channel = null;
            Following = false;
            Remaining.Clear();
        }
    }
}
