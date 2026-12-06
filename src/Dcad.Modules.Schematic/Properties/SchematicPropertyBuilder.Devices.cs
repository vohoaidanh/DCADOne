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

    /// <summary>
    /// MD-03: typing another device's tag on a single selected symbol asks to join it to that device instead of failing
    /// on a duplicate tag. True when the question was asked (the rename does not run).
    /// </summary>
    private bool JoinInstead(ProjectDocument document, DeviceId device, string tag) =>
        _symbols.Count == 1 && SchematicPages.For(_host).AskJoinByTag(document, device, _symbols[0], tag);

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
            .. ValueFields(ids),
            Field(SchematicStrings.DeviceColumnDescription, d => Read(d, x => x.Description), (d, v) => Update(d, x => x with { Description = v })),
            Field(SchematicStrings.DeviceColumnLocation, d => Read(d, x => x.Location ?? string.Empty),
                (d, v) => Update(d, x => x with { Location = v.Length == 0 ? null : v }), locations, hint: SchematicStrings.HintDeviceLocation),
            Field(SchematicStrings.DeviceColumnParent, d => Read(d, x => x.ParentId is { } p && d.Devices.TryGetValue(p, out var parent) ? parent.Tag : string.Empty),
                (d, v) => SetParent(d, ids, v), hint: SchematicStrings.HintDeviceParent, suggestions: d => [.. d.Devices.Values.Select(x => x.Tag).Order(StringComparer.OrdinalIgnoreCase)]),
        ]);
    }

    /// <summary>SF-04: the device's part and the template its value belongs to (<see cref="DeviceValue.Of"/>).</summary>
    private (Part Part, Part Template)? ValueOf(ProjectDocument document, Device device) => DeviceValue.Of(document, _store.Context.Parts, device);

    /// <summary>The Value field (SF-04): shown when some selected device's part takes a value; devices whose part takes none are skipped.</summary>
    private IEnumerable<PropertyField> ValueFields(List<DeviceId> ids)
    {
        var current = _store.Current;
        if (!ids.Any(id => current.Devices.TryGetValue(id, out var device) && ValueOf(current, device) is not null))
        {
            yield break;
        }

        yield return Field(
            SchematicStrings.DeviceColumnValue,
            d => ids.Where(d.Devices.ContainsKey)
                .Select(id => ValueOf(d, d.Devices[id]))
                .OfType<(Part Part, Part Template)>()
                .Select(v => PartTemplates.DisplayValue(v.Part, v.Template, d.Settings))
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
