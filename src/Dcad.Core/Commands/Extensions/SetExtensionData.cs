// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text.Json;
using System.Text.Json.Nodes;
using Dcad.Core.Collections;
using Dcad.Core.Model;

namespace Dcad.Core.Commands.Extensions;

/// <summary>Sets (or removes, with null) plugin data on a device, wire, cable, harness, sheet, placed symbol or network. JSON is stored compact.</summary>
public sealed record SetExtensionData(EntityRef Target, string Key, string? Json) : DocumentCommand
{
    public override string Description => $"Set extension data {Key}";

    public override IReadOnlyList<string> DescriptionArguments => [$"{Key}"];

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!ExtensionKeys.IsValid(Key))
        {
            return CommandResult.Failure("EXT_KEY_INVALID", $"'{Key}' is not a valid extension key (pluginId.type).", Target.ToString());
        }

        string? normalized = null;
        if (Json is not null)
        {
            try
            {
                normalized = JsonNode.Parse(Json)?.ToJsonString() ?? "null";
            }
            catch (JsonException ex)
            {
                return CommandResult.Failure("EXT_JSON_INVALID", $"Invalid JSON: {ex.Message}", Target.ToString());
            }
        }

        ValueDictionary<string, string> Apply(ValueDictionary<string, string> ext) =>
            normalized is null ? ext.Remove(Key) : ext.SetItem(Key, normalized);

        return Target.Kind switch
        {
            _ when Target.Sub is not null => CommandResult.Failure("ENTITY_NOT_FOUND", $"{Target} is a part of an entity and holds no extension data.", Target.ToString()),
            EntityKind.Device when document.Devices.TryGetValue(new DeviceId(Target.Id), out var d) =>
                CommandResult.Success(document with { Devices = document.Devices.SetItem(d.Id, d with { Ext = Apply(d.Ext) }) }),
            EntityKind.Wire when document.Wires.TryGetValue(new WireId(Target.Id), out var w) =>
                CommandResult.Success(document with { Wires = document.Wires.SetItem(w.Id, w with { Ext = Apply(w.Ext) }) }),
            EntityKind.Cable when document.Cables.TryGetValue(new CableId(Target.Id), out var c) =>
                CommandResult.Success(document with { Cables = document.Cables.SetItem(c.Id, c with { Ext = Apply(c.Ext) }) }),
            EntityKind.Harness when document.Harnesses.TryGetValue(new HarnessId(Target.Id), out var h) =>
                CommandResult.Success(document with { Harnesses = document.Harnesses.SetItem(h.Id, h with { Ext = Apply(h.Ext) }) }),
            EntityKind.Sheet when document.Sheets.TryGetValue(new SheetId(Target.Id), out var s) =>
                CommandResult.Success(document with { Sheets = document.Sheets.SetItem(s.Id, s with { Ext = Apply(s.Ext) }) }),
            EntityKind.Network when document.Networks.TryGetValue(new NetworkId(Target.Id), out var n) =>
                CommandResult.Success(document with { Networks = document.Networks.SetItem(n.Id, n with { Ext = Apply(n.Ext) }) }),
            EntityKind.Symbol when document.Sheets.Values.FirstOrDefault(s => s.Symbols.ContainsKey(new SymbolInstanceId(Target.Id))) is { } s =>
                CommandResult.Success(document with
                {
                    Sheets = document.Sheets.SetItem(s.Id, s with { Symbols = s.Symbols.Update(new SymbolInstanceId(Target.Id), y => y with { Ext = Apply(y.Ext) }) }),
                }),
            EntityKind.Label when document.Sheets.Values.FirstOrDefault(s => s.Labels.ContainsKey(new SignalLabelId(Target.Id))) is { } s =>
                CommandResult.Success(document with
                {
                    Sheets = document.Sheets.SetItem(s.Id, s with { Labels = s.Labels.Update(new SignalLabelId(Target.Id), l => l with { Ext = Apply(l.Ext) }) }),
                }),
            EntityKind.WireGraphic when document.Sheets.Values.FirstOrDefault(s => s.WireGraphics.ContainsKey(new WireGraphicId(Target.Id))) is { } s =>
                CommandResult.Success(document with
                {
                    Sheets = document.Sheets.SetItem(s.Id, s with { WireGraphics = s.WireGraphics.Update(new WireGraphicId(Target.Id), g => g with { Ext = Apply(g.Ext) }) }),
                }),
            _ => CommandResult.Failure("ENTITY_NOT_FOUND", $"{Target} does not exist.", Target.ToString()),
        };
    }
}
