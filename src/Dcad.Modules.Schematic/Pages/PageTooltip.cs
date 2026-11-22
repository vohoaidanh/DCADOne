// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Canvas.Rendering;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Engine.CrossReferences;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>What the page says about the thing under the pointer after a moment (docs/ui CV-11).</summary>
public static class PageTooltip
{
    public static string OfPin(ProjectDocument document, CommandContext context, DeviceId deviceId, LocalPinRef pin)
    {
        var device = document.Devices.GetValueOrDefault(deviceId);
        var definition = device is not null && PartResolver.TryResolve(document, context.Parts, device.PartId, out var part)
            ? part.FindPort(pin.Port)?.Pins.FirstOrDefault(p => p.Id == pin.Pin)
            : null;
        var name = string.IsNullOrEmpty(definition?.Name) ? pin.Pin : definition.Name;
        var function = definition is null ? name : $"{name} ({DirectionText(definition.Direction)})";
        var reference = new PinRef(deviceId, pin.Port, pin.Pin);
        var wires = document.Wires.Values.Where(w => w.A == reference || w.B == reference).Select(w => w.Number).Order(StringComparer.Ordinal).ToList();
        var connected = wires.Count == 0 ? SchematicStrings.TooltipNoWires : $"{SchematicStrings.TooltipWires} {string.Join(", ", wires)}";
        return $"{device?.Tag}.{pin.Port}.{pin.Pin} — \"{function}\" — {connected}";
    }

    public static string? OfSymbol(ProjectDocument document, CommandContext context, Sheet sheet, SymbolInstanceId symbol)
    {
        if (!sheet.Symbols.TryGetValue(symbol, out var instance) || document.Devices.GetValueOrDefault(instance.DeviceId) is not { } device)
        {
            return null;
        }

        var part = PartResolver.TryResolve(document, context.Parts, device.PartId, out var resolved) ? resolved.Mpn : device.PartId.Value;
        var desc = string.IsNullOrEmpty(device.Description) ? string.Empty : $" · {device.Description}";
        var zoneText = string.Empty;
        if (document.SheetTemplates.TryGetValue(sheet.TemplateId, out var template) || SheetTemplateDefaults.Shipped.TryGetValue(sheet.TemplateId, out template))
        {
            var zone = CrossReferenceBuilder.ComputeZone(template, instance.Position);
            zoneText = $" · page {sheet.Number} · zone {zone}";
        }

        return $"{device.Tag} · {part}{desc}{zoneText}";
    }

    public static string? OfWire(ProjectDocument document, WireId id)
    {
        if (document.Wires.GetValueOrDefault(id) is not { } wire)
        {
            return null;
        }

        var csa = WireSizes.Format(wire.CsaMm2, document.Settings.WireSizeDisplay);
        var signal = string.IsNullOrEmpty(wire.SignalName) ? string.Empty : $" · {wire.SignalName}";
        return $"{SchematicStrings.TooltipWire} {wire.Number}: {PinText(document, wire.A)} → {PinText(document, wire.B)} · {csa} · {wire.Color}{signal}";
    }

    /// <summary>An off-sheet arrow: where its wire goes on, then the wire (XR-04).</summary>
    public static string? OfWireDrawing(ProjectDocument document, Sheet sheet, Scene scene, WireGraphicId id)
    {
        if (!sheet.WireGraphics.TryGetValue(id, out var graphic))
        {
            return null;
        }

        var xref = scene.ItemsOf(EntityRef.Of(id)).OfType<CrossReferenceRenderItem>().FirstOrDefault();
        var wire = OfWire(document, graphic.WireId);
        if (xref is not null && (xref.IsUnresolved || xref.Text == "?"))
        {
            var wireNumber = document.Wires.TryGetValue(graphic.WireId, out var w) ? w.Number : "?";
            return SchematicStrings.Format(SchematicStrings.TooltipWireNotElsewhere, wireNumber) + Environment.NewLine + wire;
        }

        return xref?.Text is null ? wire : $"→ {xref.Text}{Environment.NewLine}{wire}";
    }

    private static string DirectionText(PinDirection direction) => direction switch
    {
        PinDirection.In => SchematicStrings.TooltipPinIn,
        PinDirection.Out => SchematicStrings.TooltipPinOut,
        PinDirection.Bidir => SchematicStrings.TooltipPinBidir,
        _ => SchematicStrings.TooltipPinPassive,
    };

    private static string PinText(ProjectDocument document, PinRef pin) =>
        $"{document.Devices.GetValueOrDefault(pin.Device)?.Tag}.{pin.Port}.{pin.Pin}";
}
