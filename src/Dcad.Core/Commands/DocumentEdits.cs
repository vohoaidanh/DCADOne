// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Library;
using Dcad.Core.Model;

namespace Dcad.Core.Commands;

/// <summary>Cascading edits shared by several commands.</summary>
internal static class DocumentEdits
{
    /// <summary>Removes wires with their drawings, detaches labels and frees cable cores.</summary>
    public static ProjectDocument RemoveWires(ProjectDocument document, IReadOnlySet<WireId> wires)
    {
        if (wires.Count == 0)
        {
            return document;
        }

        return document with
        {
            Wires = document.Wires.RemoveRange(wires),
            Sheets = document.Sheets.UpdateAll(sheet => sheet with
            {
                WireGraphics = sheet.WireGraphics.RemoveWhere(g => wires.Contains(g.Value.WireId)),
                Labels = sheet.Labels.UpdateAll(l => l.AttachedWireId is { } w && wires.Contains(w) ? l with { AttachedWireId = null } : l),
            }),
            Cables = document.Cables.UpdateAll(c => c with { Cores = c.Cores.RemoveWhere(core => wires.Contains(core.Value)) }),
        };
    }

    /// <summary>Removes symbols and every wire drawing anchored to them.</summary>
    public static Sheet RemoveSymbols(Sheet sheet, IReadOnlySet<SymbolInstanceId> symbols) =>
        sheet with
        {
            Symbols = sheet.Symbols.RemoveRange(symbols),
            WireGraphics = sheet.WireGraphics.RemoveWhere(g => Anchors(g.Value).Any(a => symbols.Contains(a.Symbol))),
        };

    /// <summary>Removes the drawings of <paramref name="wire"/> that are anchored to <paramref name="pin"/>.</summary>
    public static ProjectDocument RemoveGraphicsAtPin(ProjectDocument document, WireId wire, PinRef pin) =>
        document with
        {
            Sheets = document.Sheets.UpdateAll(sheet => sheet with
            {
                WireGraphics = sheet.WireGraphics.RemoveWhere(g =>
                    g.Value.WireId == wire
                    && Anchors(g.Value).Any(a =>
                        sheet.Symbols.TryGetValue(a.Symbol, out var symbol)
                        && symbol.DeviceId == pin.Device
                        && a.Pin == pin.Local)),
            }),
        };

    /// <summary>Removes segments and their use in forced wire routes.</summary>
    public static ProjectDocument RemoveSegmentsFromRoutes(ProjectDocument document, IReadOnlySet<SegmentId> segments) =>
        segments.Count == 0
            ? document
            : document with
            {
                Wires = document.Wires.UpdateAll(w => w with { RouteViaSegments = w.RouteViaSegments.RemoveAll(segments.Contains) }),
            };

    public static ProjectDocument UpdateConnectors(ProjectDocument document, Func<HarnessConnector, HarnessConnector> update) =>
        document with
        {
            Devices = document.Devices.UpdateAll(d => d with { HarnessConnectors = d.HarnessConnectors.UpdateAll(update) }),
        };

    /// <summary>Ensures one harness connector per port of <paramref name="part"/> and none for missing ports.</summary>
    public static Device SyncHarnessConnectors(Device device, Part part)
    {
        var connectors = device.HarnessConnectors.RemoveWhere(c => part.FindPort(c.Key) is null);
        foreach (var port in part.Ports.Where(p => !connectors.ContainsKey(p.Id)))
        {
            connectors = connectors.Add(port.Id, new HarnessConnector
            {
                PortId = port.Id,
                Tag = HarnessConnector.DefaultTag(device.Tag, port.Id),
                HousingPartId = port.MatingPartIds.Count > 0 ? port.MatingPartIds[0] : null,
            });
        }

        return device with { HarnessConnectors = connectors };
    }

    /// <summary>Renames connector tags that still follow the default pattern of <paramref name="oldTag"/>.</summary>
    public static Device RetagConnectors(Device device, string oldTag) =>
        device with
        {
            HarnessConnectors = device.HarnessConnectors.UpdateAll(c =>
                c.Tag == HarnessConnector.DefaultTag(oldTag, c.PortId) ? c with { Tag = HarnessConnector.DefaultTag(device.Tag, c.PortId) } : c),
        };

    public static IEnumerable<PinGraphicAnchor> Anchors(WireGraphic graphic) =>
        new[] { graphic.Start, graphic.End }.OfType<PinGraphicAnchor>();
}
