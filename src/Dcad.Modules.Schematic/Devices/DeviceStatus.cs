// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Library;
using Dcad.Core.Model;

namespace Dcad.Modules.Schematic.Devices;

/// <summary>
/// SY-21: whether a device is placed and fully connected, derived from the document. A pin marked not connected in its
/// part never counts as open.
/// </summary>
public sealed record DeviceStatus(string Glyph, string? Detail)
{
    private const string PlacedGlyph = "✓";
    private const string OpenGlyph = "⚠";
    private const string NotPlacedGlyph = "○";

    /// <summary>The status of every device, in one pass over the wires and symbols.</summary>
    public static Dictionary<DeviceId, DeviceStatus> Of(ProjectDocument document, IPartCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(catalog);
        var wired = document.Wires.Values.SelectMany(w => new[] { w.A, w.B }).ToHashSet();
        var placed = document.Sheets.Values.SelectMany(s => s.Symbols.Values).Select(s => s.DeviceId).ToHashSet();
        var result = new Dictionary<DeviceId, DeviceStatus>(document.Devices.Count);
        foreach (var device in document.Devices.Values)
        {
            result[device.Id] = Of(document, catalog, device, placed.Contains(device.Id), wired);
        }

        return result;
    }

    /// <summary>Whether an edit can change a status: which pins are wired, which devices are placed, or a device's pins.
    /// Moving a symbol or restyling a wire cannot.</summary>
    public static bool MayChange(DocumentChangedEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        var (before, after, changes) = (e.Before, e.After, e.Changes);
        return changes.Wires.Added.Count > 0 || changes.Wires.Removed.Count > 0
            || changes.Wires.Modified.Any(id => before.Wires[id].A != after.Wires[id].A || before.Wires[id].B != after.Wires[id].B)
            || changes.Sheets.Added.Count > 0 || changes.Sheets.Removed.Count > 0
            || changes.Sheets.Modified.Any(id => !PlacedOn(before.Sheets[id]).SetEquals(PlacedOn(after.Sheets[id])))
            || changes.Devices.Added.Count > 0 || changes.Devices.Removed.Count > 0
            || changes.Devices.Modified.Any(id => before.Devices[id].PartId != after.Devices[id].PartId || before.Devices[id].DynamicPinCount != after.Devices[id].DynamicPinCount)
            || !changes.LocalParts.IsEmpty;
    }

    private static HashSet<DeviceId> PlacedOn(Sheet sheet) => sheet.Symbols.Values.Select(s => s.DeviceId).ToHashSet();

    private static DeviceStatus Of(ProjectDocument document, IPartCatalog catalog, Device device, bool placed, HashSet<PinRef> wired)
    {
        if (!placed)
        {
            return new DeviceStatus(NotPlacedGlyph, SchematicStrings.DeviceNotPlaced);
        }

        if (!PartResolver.TryResolve(document, catalog, device.PartId, out var part))
        {
            return new DeviceStatus(OpenGlyph, SchematicStrings.DevicePartUnknown);
        }

        // A pin id is unique only within its port.
        var open = PartPins.Enumerate(part, device.DynamicPinCount)
            .Where(p => PartPins.FindPinDef(part, p)?.Function != PinFunction.NotConnected && !wired.Contains(new PinRef(device.Id, p.Port, p.Pin)))
            .Select(p => part.Ports.Count > 1 ? p.ToString() : p.Pin)
            .ToList();
        return open.Count == 0
            ? new DeviceStatus(PlacedGlyph, null)
            : new DeviceStatus(OpenGlyph, SchematicStrings.DeviceOpenPins.Replace("{0}", string.Join(", ", open), StringComparison.Ordinal));
    }
}
