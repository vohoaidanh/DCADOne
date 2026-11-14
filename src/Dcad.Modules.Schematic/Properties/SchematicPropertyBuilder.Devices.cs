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
            Field(SchematicStrings.DeviceColumnPart, d => Read(d, x => x.PartId.Value),
                (d, v) => PartId.TryParse(v.Trim(), out var part)
                    ? Update(d, x => x with { PartId = part })
                    : PropertyEdit.Invalid(SchematicStrings.Format(SchematicStrings.PropInvalidPartId, v))),
            .. ValueFields(ids),
            Field(SchematicStrings.DeviceColumnDescription, d => Read(d, x => x.Description), (d, v) => Update(d, x => x with { Description = v })),
            Field(SchematicStrings.DeviceColumnLocation, d => Read(d, x => x.Location ?? string.Empty),
                (d, v) => Update(d, x => x with { Location = v.Length == 0 ? null : v }), locations),
            Field(SchematicStrings.DeviceColumnParent, d => Read(d, x => x.ParentId is { } p && d.Devices.TryGetValue(p, out var parent) ? parent.Tag : string.Empty),
                (d, v) => SetParent(d, ids, v)),
        ]);
    }

    /// <summary>
    /// SF-04: the device's part and the template its value belongs to - the part itself when it is a template with a value
    /// attribute (the value is empty), or the template a derived part came from. Null: the device's part takes no value.
    /// </summary>
    private (Part Part, Part Template)? ValueOf(ProjectDocument document, Device device)
    {
        if (!PartResolver.TryResolve(document, _store.Context.Parts, device.PartId, out var part))
        {
            return null;
        }

        if (part.Template?.ValueAttribute is not null)
        {
            return (part, part);
        }

        return part.DerivedFrom is { } from
               && PartResolver.TryResolve(document, _store.Context.Parts, from, out var template)
               && template.Template?.ValueAttribute is not null
            ? (part, template)
            : null;
    }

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
                .Select(v => PartTemplates.DisplayValue(v.Part, v.Template))
                .ToList(),
            (d, text) => UpdateValue(d, ids, text));
    }

    private PropertyEdit UpdateValue(ProjectDocument document, List<DeviceId> ids, string text)
    {
        var commands = new List<IDocumentCommand>();
        var added = new HashSet<PartId>();
        foreach (var id in ids)
        {
            if (!document.Devices.TryGetValue(id, out var device) || ValueOf(document, device) is not var (part, template))
            {
                continue;
            }

            if (!PartTemplates.TryNormalizeValue(template, text, out var value, out var error))
            {
                return PropertyEdit.Invalid(error.StartsWith('\'') ? SchematicStrings.Format(SchematicStrings.ValueInvalid, text.Trim()) : error);
            }

            var target = value.Length == 0 ? template : PartTemplates.Derive(template, value);
            if (target.Id == part.Id)
            {
                continue;
            }

            if (!document.LocalParts.ContainsKey(target.Id) && !_store.Context.Parts.TryGetPart(target.Id, out _) && added.Add(target.Id))
            {
                commands.Add(new AddLocalPart(target));
            }

            var identity = ValueDictionary.Create(part.Ports.Where(p => !p.IsDynamic).SelectMany(p => p.Pins.Select(pin => new LocalPinRef(p.Id, pin.Id)))
                .Select(pin => new KeyValuePair<LocalPinRef, LocalPinRef>(pin, pin)));
            commands.Add(new ChangeDevicePart(id, target.Id, identity));
        }

        return PropertyEdit.Of(commands);
    }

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
