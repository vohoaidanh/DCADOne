// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Library;
using Dcad.Core.Model;

namespace Dcad.Modules.Schematic.Devices;

/// <summary>
/// SF-04: a device's value - read and changed the same way from Properties and from Edit in place (DP-03). The value is
/// its function's value field (<see cref="DeviceProperties.ValueOf"/>, a fuse's rating); changing it sets the function's own
/// value (ADR 0023 §3), over its part's when it has one; an empty value clears the own value.
/// </summary>
internal static class DeviceValue
{
    /// <summary>The function the device's value lives on and its field; null when the device has no value.</summary>
    public static (string Function, AttributeDef Field)? Of(ProjectDocument document, IPartCatalog catalog, Device device) =>
        DeviceProperties.ValueOf(document, catalog, device);

    /// <summary>The value as shown, or null when the device has none.</summary>
    public static string? Display(ProjectDocument document, IPartCatalog catalog, Device device) =>
        Of(document, catalog, device) is null ? null : DeviceProperties.Display(document, catalog, device);

    /// <summary>
    /// The steps that give <paramref name="devices"/> the value <paramref name="text"/> (empty: the part's again, or none);
    /// devices with no value are skipped. Null with <paramref name="error"/> when the text is not a value.
    /// </summary>
    public static List<IDocumentCommand>? Change(ProjectDocument document, IPartCatalog catalog, IEnumerable<DeviceId> devices, string text, out string? error)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(devices);
        error = null;
        var commands = new List<IDocumentCommand>();
        foreach (var id in devices)
        {
            if (!document.Devices.TryGetValue(id, out var device) || Of(document, catalog, device) is not var (function, field))
            {
                continue;
            }

            if (!DeviceProperties.TryRead(field, text, out var value, out _))
            {
                error = SchematicStrings.Format(SchematicStrings.ValueInvalid, text.Trim());
                return null;
            }

            var own = device.Functions[function];
            var values = value.Length == 0 ? own.Values.Remove(field.Key) : own.Values.SetItem(field.Key, value);
            if (!values.Equals(own.Values))
            {
                commands.Add(new SetFunction(id, function, own with { Values = values }));
            }
        }

        return commands;
    }
}
