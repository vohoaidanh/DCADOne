// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Parts;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Modules.Schematic.Devices;
using Dcad.Modules.Schematic.Pages;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Schematic.Properties;

/// <summary>The Device section (SC-PROPS, SF-04): tag, part, value, description, location, parent.</summary>
internal sealed partial class SchematicPropertyBuilder
{
    // Devices

    /// <summary>A technical section with more fields than this starts folded.</summary>
    private const int MostOpenFields = 20;

    /// <summary>
    /// MD-03: typing another device's tag on a single selected symbol asks to join it to that device instead of failing
    /// on a duplicate tag. True when the question was asked (the rename does not run).
    /// </summary>
    private bool JoinInstead(ProjectDocument document, DeviceId device, string tag) =>
        _symbols.Count == 1 && SchematicPages.For(_host).Devices.AskJoinByTag(document, device, _symbols[0], tag);

    private PropertySection DeviceSection(List<DeviceId> ids)
    {
        IReadOnlyList<string> Read(ProjectDocument d, Func<Device, string> value) =>
            ids.Where(d.Devices.ContainsKey).Select(id => value(d.Devices[id])).ToList();

        PropertyEdit Update(ProjectDocument d, Func<Device, Device> change) =>
            PropertyEdit.Of(ids.Where(d.Devices.ContainsKey).Select(id => d.Devices[id]).Select(old => (Old: old, New: change(old)))
                .Where(p => p.New != p.Old).Select(p => (IDocumentCommand)new UpdateDevice(p.New)));

        var locations = _store.Current.Locations.Keys.Order(StringComparer.Ordinal).Prepend(string.Empty).ToList();
        return new PropertySection(Title(SchematicStrings.PropertiesDevice, ids.Count),
        [
            Field(SchematicStrings.DeviceColumnTag, d => Read(d, x => x.Tag),
                ids.Count == 1
                    ? (d, v) => !d.Devices.TryGetValue(ids[0], out var device) || v.Trim() == device.Tag ? PropertyEdit.None
                        : JoinInstead(d, ids[0], v.Trim()) ? PropertyEdit.None
                        : PropertyEdit.Of([new RenameDeviceTag(ids[0], v)])
                    : null),
            Field(SchematicStrings.DeviceColumnPart, d => Read(d, DeviceParts.MainText),
                (d, v) => PartId.TryParse(v.Trim(), out var part)
                    ? Update(d, x => x with { Parts = DeviceParts.Only(part) })
                    : PropertyEdit.Invalid(SchematicStrings.Format(SchematicStrings.PropInvalidPartId, v))),
            .. PartsFields(ids),
            .. ValueFields(ids),
            Field(SchematicStrings.DeviceColumnDescription, d => Read(d, x => x.Description), (d, v) => Update(d, x => x with { Description = v })),
            Field(SchematicStrings.DeviceColumnLocation, d => Read(d, x => x.Location ?? string.Empty),
                (d, v) => Update(d, x => x with { Location = v.Length == 0 ? null : v }), locations, hint: SchematicStrings.HintDeviceLocation),
        ]);
    }

    /// <summary>CR-55: what few devices need - the device it belongs to, what its wires land on - folded under the rest.</summary>
    private PropertySection DeviceMoreSection(List<DeviceId> ids)
    {
        IReadOnlyList<string> Read(ProjectDocument d, Func<Device, string> value) =>
            ids.Where(d.Devices.ContainsKey).Select(id => value(d.Devices[id])).ToList();

        return new PropertySection(SchematicStrings.PropertiesDeviceMore,
        [
            Field(SchematicStrings.DeviceColumnParent, d => Read(d, x => x.ParentId is { } p && d.Devices.TryGetValue(p, out var parent) ? parent.Tag : string.Empty),
                (d, v) => SetParent(d, ids, v), hint: SchematicStrings.HintDeviceParent, suggestions: d => [.. d.Devices.Values.Select(x => x.Tag).Order(StringComparer.OrdinalIgnoreCase)]),
            .. ConnectionFields(ids),
        ])
        { StartsFolded = true };
    }

    /// <summary>
    /// P8 (ADR 0023 §8): the technical data of one device - every field of each function's block, by function, its own value
    /// else its part function's (said by the unit as "from part"); an edit sets the function's own value, an empty one gives
    /// the part's back. Null when the device's blocks have no fields.
    /// </summary>
    internal PropertySection? TechnicalSection(DeviceId id)
    {
        var current = _store.Current;
        var catalog = _store.Context.Parts;
        if (!current.Devices.TryGetValue(id, out var device))
        {
            return null;
        }

        var language = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        var fields = new List<PropertyField>();
        var isSaid = false; // some field beside the device's own value (the Value line) holds something
        var blocks = device.Functions.Values.Select(f => FunctionTypes.TryFind(current, catalog, f.Type, out var b) ? b : null).OfType<FunctionDefinition>().ToList();
        var repeated = blocks.SelectMany(b => b.Properties).CountBy(k => k, StringComparer.Ordinal).Where(k => k.Value > 1).Select(k => k.Key).ToHashSet(StringComparer.Ordinal);
        foreach (var (function, own) in device.Functions.OrderBy(f => f.Key, StringComparer.Ordinal))
        {
            if (!FunctionTypes.TryFind(current, catalog, own.Type, out var block))
            {
                continue;
            }

            foreach (var definition in block.Properties.Select(key => DeviceProperties.Definition(catalog, key)).OfType<AttributeDef>())
            {
                var key = definition.Key;
                isSaid |= DeviceProperties.Stored(current, catalog, device, function, key) is not null;
                fields.Add(new PropertyField(
                    repeated.Contains(key) ? $"{definition.NameIn(language)} · {function}" : definition.NameIn(language), // CR-55: the piece is named only when two have the field
                    d => d.Devices.TryGetValue(id, out var now) && DeviceProperties.Stored(d, catalog, now, function, key) is { } stored
                        ? [definition.FormatValue(stored)]
                        : [string.Empty],
                    (d, text) => SetTechnical(d, id, function, definition, text))
                {
                    Unit = d => d.Devices.TryGetValue(id, out var now) && now.Functions.TryGetValue(function, out var held)
                        && !held.Values.ContainsKey(key) && DeviceProperties.Stored(d, catalog, now, function, key) is not null
                        ? SchematicStrings.PropertiesFromPart
                        : null,
                });
            }
        }

        // A controller has fields for every channel: they stay folded, so picking it does not lay them all out. So do fields with
        // nothing in them (CR-55).
        return fields.Count == 0 ? null
            : fields.Count <= MostOpenFields && isSaid ? new PropertySection(SchematicStrings.PropertiesTechnical, fields)
            : new PropertySection($"{SchematicStrings.PropertiesTechnical} ({fields.Count})", fields) { StartsFolded = true };
    }

    private static PropertyEdit SetTechnical(ProjectDocument document, DeviceId id, string function, AttributeDef definition, string text)
    {
        if (!document.Devices.TryGetValue(id, out var device) || !device.Functions.TryGetValue(function, out var own))
        {
            return PropertyEdit.None;
        }

        if (!DeviceProperties.TryRead(definition, text, out var value, out _))
        {
            return PropertyEdit.Invalid(SchematicStrings.Format(SchematicStrings.ValueInvalid, text.Trim()));
        }

        var changed = DeviceProperties.WithValue(own, definition.Key, value);
        return changed == own ? PropertyEdit.None : PropertyEdit.Of([new SetFunction(id, function, changed)]);
    }

    /// <summary>P8 (ADR 0023 §3): every part with its quantity, read only - shown when a selected device has more than its main part.</summary>
    private IEnumerable<PropertyField> PartsFields(List<DeviceId> ids)
    {
        var current = _store.Current;
        if (!ids.Any(id => current.Devices.TryGetValue(id, out var device) && DeviceParts.Quantities(device).Sum(p => p.Quantity) > 1))
        {
            yield break;
        }

        yield return Field(SchematicStrings.DeviceColumnParts, d => [.. ids.Where(d.Devices.ContainsKey).Select(id => DeviceParts.ListText(d.Devices[id]))]);
    }

    /// <summary>CR-54: what wires land on, for devices with no part (a part's ports say it). Choosing what the kind of device says
    /// anyway stores nothing, so the device follows its kind.</summary>
    private IEnumerable<PropertyField> ConnectionFields(List<DeviceId> ids)
    {
        var current = _store.Current;
        var catalog = _store.Context.Parts;
        if (!ids.All(id => current.Devices.TryGetValue(id, out var device) && DeviceParts.LacksPart(device)))
        {
            yield break;
        }

        var names = Enum.GetValues<PortKind>().ToDictionary(ConnectionName, StringComparer.Ordinal);
        yield return Field(SchematicStrings.DeviceConnection,
            d => [.. ids.Where(d.Devices.ContainsKey).Select(id => DeviceParts.ConnectionOf(d, catalog, d.Devices[id]) is { } kind ? ConnectionName(kind) : string.Empty)],
            (d, v) => !names.TryGetValue(v, out var kind) ? PropertyEdit.None
                : PropertyEdit.Of(ids.Where(d.Devices.ContainsKey).Select(id => d.Devices[id])
                    .Select(old => (Old: old, New: old with { Connection = DeviceParts.ConnectionOf(d, catalog, old with { Connection = null }) == kind ? null : kind }))
                    .Where(p => p.New != p.Old).Select(p => (IDocumentCommand)new UpdateDevice(p.New))),
            [.. names.Keys], hint: SchematicStrings.HintDeviceConnection);
    }

    private static string ConnectionName(PortKind kind) => kind switch
    {
        PortKind.Stud => SchematicStrings.ConnectionStud,
        PortKind.Blade => SchematicStrings.ConnectionBlade,
        PortKind.Solder => SchematicStrings.ConnectionSolder,
        PortKind.FlyingLead => SchematicStrings.ConnectionFlyingLead,
        _ => SchematicStrings.ConnectionConnector,
    };

    /// <summary>The Value field (SF-04): shown when some selected device has a value (its function's value field); devices with
    /// none are skipped.</summary>
    private IEnumerable<PropertyField> ValueFields(List<DeviceId> ids)
    {
        var current = _store.Current;
        var catalog = _store.Context.Parts;
        if (!ids.Any(id => current.Devices.TryGetValue(id, out var device) && DeviceValue.Of(current, catalog, device) is not null))
        {
            yield break;
        }

        yield return Field(
            SchematicStrings.DeviceColumnValue,
            d => ids.Where(d.Devices.ContainsKey)
                .Select(id => DeviceValue.Display(d, catalog, d.Devices[id]))
                .OfType<string>()
                .ToList(),
            (d, text) => UpdateValue(d, ids, text));
    }

    private PropertyEdit UpdateValue(ProjectDocument document, List<DeviceId> ids, string text) =>
        DeviceValue.Change(document, _store.Context.Parts, ids, text, out var error) is { } commands ? PropertyEdit.Of(commands) : PropertyEdit.Invalid(error!);

    private static PropertyEdit SetParent(ProjectDocument document, List<DeviceId> ids, string tagText)
    {
        DeviceId? parent = null;
        if (!string.IsNullOrWhiteSpace(tagText))
        {
            var trimmed = tagText.Trim();
            if (document.Devices.Values.FirstOrDefault(d => string.Equals(d.Tag, trimmed, StringComparison.OrdinalIgnoreCase)) is not { } found)
            {
                return PropertyEdit.Invalid(SchematicStrings.Format(SchematicStrings.PropNoDeviceWithTag, trimmed));
            }

            if (ids.Contains(found.Id))
            {
                return PropertyEdit.Invalid(SchematicStrings.PropOwnParent);
            }

            parent = found.Id;
        }

        return PropertyEdit.Of(ids.Where(document.Devices.ContainsKey).Select(id => document.Devices[id])
            .Where(d => d.ParentId != parent).Select(d => (IDocumentCommand)new UpdateDevice(d with { ParentId = parent })));
    }
}
