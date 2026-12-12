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
        if (session.Target is { } target)
        {
            var roles = session.Following ? [.. session.Remaining] : new List<string> { session.TargetRole ?? session.Placement.Role };
            tool = new PlaceSymbolTool(target, SymbolInstanceId.New, roles[0])
            {
                Variants = roles,
                Drawing = role => DrawingOf(target, role),
                Placing = (sheet, symbol) =>
                {
                    _deviceFromPart = target;
                    session.NoteClick(target, symbol.Function);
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
            selected = choices.FirstOrDefault(c => c.Device == session.Target && (c.IsNew || c.Role == session.TargetRole)) ?? choices[0];
        }

        var placement = session.Placement;
        var partChoices = PartChoicesOf(session);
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
                session.TargetRole = choice.IsNew ? null : choice.Role;
                session.Following = false;
                session.Remaining.Clear();
                ArmSymbolTool(session);
            },
            choice => ChooseSymbolPart(session, choice),
            ClaimPlacementKeys);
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
            .Where(p => p.Id != generic.Id && p.DerivedFrom is null && !PartTemplates.IsGeneric(p with { Template = null }) && PartFunctions.Of(document, catalog, p).Any(m => SymbolResolver.SymbolOf(document, catalog, m) == session.Symbol))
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
        var placed = document.Sheets.Values.SelectMany(s => s.Symbols.Values).GroupBy(s => s.DeviceId).ToDictionary(g => g.Key, g => g.Select(s => s.Function).ToHashSet());
        foreach (var device in document.Devices.Values.OrderBy(d => d.Tag, StringComparer.OrdinalIgnoreCase))
        {
            if (!DeviceParts.TryMain(document, catalog, device, out var part))
            {
                continue;
            }

            var done = placed.GetValueOrDefault(device.Id) ?? [];
            foreach (var map in SymbolResolver.Maps(document, catalog, part).Where(m => SymbolResolver.SymbolOf(document, catalog, m) == session.Symbol && !done.Contains(m.Id)))
            {
                choices.Add(new DeviceChoice(device.Id, map.Id, $"{device.Tag} · {map.Id}"));
            }
        }

        return choices;
    }

    private string NextSymbolTag(SymbolSession session) =>
        DeviceTagSuggester.Suggest(session.Placement.Part, _store.Current.Devices.Values.Select(d => d.Tag));

    private Transaction PlaceNewDevice(SymbolSession session, SheetId sheet, SymbolInstance symbol)
    {
        var placement = session.Placement;
        var tag = NextSymbolTag(session);
        var device = new Device { Id = DeviceId.New(), Tag = tag, Parts = DeviceParts.Only(placement.Part.Id), Description = placement.Part.Description };
        _deviceFromPart = device.Id;
        session.NoteClick(device.Id, symbol.Function);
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
            Following = false;
            Remaining.Clear();
        }
    }
}
