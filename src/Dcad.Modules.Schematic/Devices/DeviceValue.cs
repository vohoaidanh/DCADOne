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

namespace Dcad.Modules.Schematic.Devices;

/// <summary>
/// SF-04: a device's value - read and changed the same way from Properties and from Edit in place (DP-03). A value is
/// the part derived from a template with that value; changing it swaps the device to that part, pins kept by name.
/// </summary>
internal static class DeviceValue
{
    /// <summary>
    /// The device's part and the template its value belongs to - the part itself when it is a template with a value
    /// attribute (the value is empty), or the template a derived part came from. Null: the device's part takes no value.
    /// </summary>
    public static (Part Part, Part Template)? Of(ProjectDocument document, IPartCatalog catalog, Device device)
    {
        ArgumentNullException.ThrowIfNull(device);
        if (!PartResolver.TryResolve(document, catalog, device.PartId, out var part))
        {
            return null;
        }

        if (part.Template?.ValueAttribute is not null)
        {
            return (part, part);
        }

        return part.DerivedFrom is { } from
               && PartResolver.TryResolve(document, catalog, from, out var template)
               && template.Template?.ValueAttribute is not null
            ? (part, template)
            : null;
    }

    /// <summary>The value as shown, or null when the device's part takes none.</summary>
    public static string? Display(ProjectDocument document, IPartCatalog catalog, Device device) =>
        Of(document, catalog, device) is var (part, template) ? PartTemplates.DisplayValue(part, template, document.Settings) : null;

    /// <summary>
    /// The steps that give <paramref name="devices"/> the value <paramref name="text"/> (empty: back to the template);
    /// devices whose part takes no value are skipped. Null with <paramref name="error"/> when the text is not a value.
    /// </summary>
    public static List<IDocumentCommand>? Change(ProjectDocument document, IPartCatalog catalog, IEnumerable<DeviceId> devices, string text, out string? error)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(devices);
        error = null;
        var commands = new List<IDocumentCommand>();
        var added = new HashSet<PartId>();
        foreach (var id in devices)
        {
            if (!document.Devices.TryGetValue(id, out var device) || Of(document, catalog, device) is not var (part, template))
            {
                continue;
            }

            if (!PartTemplates.TryNormalizeValue(template, text, out var value, out var reason))
            {
                error = reason.StartsWith('\'') ? SchematicStrings.Format(SchematicStrings.ValueInvalid, text.Trim()) : reason;
                return null;
            }

            var target = value.Length == 0 ? template : PartTemplates.Derive(template, value);
            if (target.Id == part.Id)
            {
                continue;
            }

            if (!document.LocalParts.ContainsKey(target.Id) && !catalog.TryGetPart(target.Id, out _) && added.Add(target.Id))
            {
                commands.Add(new AddLocalPart(target));
            }

            var identity = ValueDictionary.Create(part.Ports.Where(p => !p.IsDynamic).SelectMany(p => p.Pins.Select(pin => new LocalPinRef(p.Id, pin.Id)))
                .Select(pin => new KeyValuePair<LocalPinRef, LocalPinRef>(pin, pin)));
            commands.Add(new ChangeDevicePart(id, target.Id, identity));
        }

        return commands;
    }
}
