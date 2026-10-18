// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Model;
using Dcad.IO.Project.Dto;

namespace Dcad.IO.Project.Mapping;

/// <summary><c>wires.json</c>, <c>cables.json</c> and <c>networks.json</c>.</summary>
internal static class WireMapper
{
    private static readonly BusNetwork DefaultNetwork = new() { Id = default, Name = string.Empty };

    public static WiresFileDto ToDto(ProjectDocument doc) => new()
    {
        FormatVersion = ProjectDocument.CurrentFormatVersion,
        Wires = doc.Wires.Values
            .OrderBy(w => w.Number, StringComparer.Ordinal)
            .ThenBy(w => w.Id)
            .Select(w => new WireDto
            {
                Id = w.Id.Value,
                Number = w.Number,
                NumberLocked = Map.Flag(w.NumberLocked),
                A = Map.Pin(w.A),
                B = Map.Pin(w.B),
                CsaMm2 = w.CsaMm2,
                Color = w.Color,
                WireType = w.WireTypePartId,
                Signal = w.SignalName,
                Harness = w.HarnessId?.Value,
                TwistGroup = w.TwistGroup,
                ShieldGroup = w.ShieldGroup,
                Cable = w.CableId?.Value,
                Core = w.CoreId,
                Route = Map.List(w.RouteViaSegments, s => s.Value),
                LengthOverrideMm = w.LengthOverrideMm,
                Marker = w.MarkerText,
                Variant = w.VariantExpr,
                Ext = Map.Ext(w.Ext),
            })
            .ToList(),
    };

    public static ValueDictionary<WireId, Wire> FromDto(WiresFileDto dto) =>
        Map.Index(
            dto.Wires.Select(w => new Wire
            {
                Id = new WireId(w.Id),
                Number = w.Number,
                NumberLocked = w.NumberLocked ?? false,
                A = Map.Pin(w.A),
                B = Map.Pin(w.B),
                CsaMm2 = w.CsaMm2,
                Color = w.Color,
                WireTypePartId = w.WireType,
                SignalName = w.Signal,
                HarnessId = w.Harness is { } h ? new HarnessId(h) : null,
                TwistGroup = w.TwistGroup,
                ShieldGroup = w.ShieldGroup,
                CableId = w.Cable is { } c ? new CableId(c) : null,
                CoreId = w.Core,
                RouteViaSegments = Map.List(w.Route, s => new SegmentId(s)),
                LengthOverrideMm = w.LengthOverrideMm,
                MarkerText = w.Marker,
                VariantExpr = w.Variant,
                Ext = Map.Ext(w.Ext),
            }),
            w => w.Id,
            "wire id");

    public static CablesFileDto CablesToDto(ProjectDocument doc) => new()
    {
        FormatVersion = ProjectDocument.CurrentFormatVersion,
        Cables = doc.Cables.Values
            .OrderBy(c => c.Tag, StringComparer.Ordinal)
            .ThenBy(c => c.Id)
            .Select(c => new CableDto
            {
                Id = c.Id.Value,
                Tag = c.Tag,
                Part = c.CablePartId,
                Cores = Map.List(c.Cores, core => new CableCoreDto { Core = core.Key, Wire = core.Value.Value }),
                ShieldA = c.ShieldA is { } a ? Map.Pin(a) : null,
                ShieldB = c.ShieldB is { } b ? Map.Pin(b) : null,
                Harness = c.HarnessId?.Value,
                Variant = c.VariantExpr,
                Ext = Map.Ext(c.Ext),
            })
            .ToList(),
    };

    public static ValueDictionary<CableId, Cable> CablesFromDto(CablesFileDto dto) =>
        Map.Index(
            dto.Cables.Select(c => new Cable
            {
                Id = new CableId(c.Id),
                Tag = c.Tag,
                CablePartId = c.Part,
                Cores = Map.Dictionary(
                    (c.Cores ?? []).Select(core => new KeyValuePair<string, WireId>(core.Core, new WireId(core.Wire))),
                    $"core of cable '{c.Tag}'"),
                ShieldA = c.ShieldA is { } a ? Map.Pin(a) : null,
                ShieldB = c.ShieldB is { } b ? Map.Pin(b) : null,
                HarnessId = c.Harness is { } h ? new HarnessId(h) : null,
                VariantExpr = c.Variant,
                Ext = Map.Ext(c.Ext),
            }),
            c => c.Id,
            "cable id");

    public static NetworksFileDto NetworksToDto(ProjectDocument doc) => new()
    {
        FormatVersion = ProjectDocument.CurrentFormatVersion,
        Networks = doc.Networks.Values
            .OrderBy(n => n.Name, StringComparer.Ordinal)
            .ThenBy(n => n.Id)
            .Select(n => new NetworkDto
            {
                Id = n.Id.Value,
                Name = n.Name,
                Kind = n.Kind,
                BitrateKbps = Map.Value(n.BitrateKbps, DefaultNetwork.BitrateKbps),
                DataBitrateKbps = n.DataBitrateKbps,
                Members = Map.List(n.Members, m => new BusMemberDto
                {
                    Device = m.Device.Value,
                    High = Map.Pin(m.High),
                    Low = m.Low is { } low ? Map.Pin(low) : null,
                }),
                Terminations = Map.List(n.Terminations, t => new BusTerminationDto { Device = t.Device?.Value, ResistanceOhm = t.ResistanceOhm }),
                MaxStubLengthMm = n.MaxStubLengthMm,
                Ext = Map.Ext(n.Ext),
            })
            .ToList(),
    };

    public static ValueDictionary<NetworkId, BusNetwork> NetworksFromDto(NetworksFileDto dto) =>
        Map.Index(
            dto.Networks.Select(n => new BusNetwork
            {
                Id = new NetworkId(n.Id),
                Name = n.Name,
                Kind = n.Kind,
                BitrateKbps = n.BitrateKbps ?? DefaultNetwork.BitrateKbps,
                DataBitrateKbps = n.DataBitrateKbps,
                Members = Map.List(n.Members, m => new BusMember(new DeviceId(m.Device), Map.Pin(m.High), m.Low is { } low ? Map.Pin(low) : null)),
                Terminations = Map.List(n.Terminations, t => new BusTermination(t.Device is { } d ? new DeviceId(d) : null, t.ResistanceOhm)),
                MaxStubLengthMm = n.MaxStubLengthMm,
                Ext = Map.Ext(n.Ext),
            }),
            n => n.Id,
            "network id");
}
