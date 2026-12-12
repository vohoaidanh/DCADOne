// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Model;
using Dcad.IO.Project.Dto;

namespace Dcad.IO.Project.Mapping;

/// <summary><c>devices.json</c> ↔ devices with their harness connectors, notes and I/O assignments.</summary>
internal static class DeviceMapper
{
    public static DevicesFileDto ToDto(ProjectDocument doc) => new()
    {
        FormatVersion = ProjectDocument.CurrentFormatVersion,
        Devices = doc.Devices.Values
            .OrderBy(d => d.Tag, StringComparer.Ordinal)
            .ThenBy(d => d.Id)
            .Select(ToDto)
            .ToList(),
    };

    public static ValueDictionary<DeviceId, Device> FromDto(DevicesFileDto dto) =>
        Map.Index(dto.Devices.Select(FromDto), d => d.Id, "device id");

    private static DeviceDto ToDto(Device d) => new()
    {
        Id = d.Id.Value,
        Tag = d.Tag,
        Parts = Map.List(d.Parts, p => new DevicePartDto { Part = p.PartId, Quantity = Map.Value(p.Quantity, 1) }),
        Functions = Map.List(d.Functions, f => new DeviceFunctionDto
        {
            Id = f.Key,
            Type = f.Value.Type,
            Points = Map.List(
                f.Value.Points.OrderBy(e => e.Key, StringComparer.Ordinal),
                e => new FunctionPointDto { Point = e.Key, Port = e.Value.Port, Pin = e.Value.Pin }),
            PartFunction = f.Value.PartFunction,
            Values = Map.Strings(f.Value.Values),
            Signal = Map.Text(f.Value.Signal),
            Load = f.Value.Load?.Value,
            Notes = Map.Text(f.Value.Notes),
        }),
        Values = Map.Strings(d.Values),
        Description = Map.Text(d.Description),
        Location = d.Location,
        Parent = d.ParentId?.Value,
        Variant = d.VariantExpr,
        DynamicPins = Map.Value(d.DynamicPinCount, 0),
        PinNotes = Map.List(d.PinNotes, n => new PinNoteDto { Port = n.Key.Port, Pin = n.Key.Pin, Note = n.Value }),
        HarnessConnectors = Map.List(d.HarnessConnectors, c => new HarnessConnectorDto
        {
            Port = c.Key,
            Tag = c.Value.Tag,
            Housing = c.Value.HousingPartId,
            Harness = c.Value.HarnessId?.Value,
            Node = c.Value.NodeId?.Value,
            Cavities = Map.List(c.Value.Cavities, a => new CavityAssignmentDto
            {
                Pin = a.Key,
                Cavity = a.Value.CavityId,
                Terminal = a.Value.TerminalPartId,
                Seal = a.Value.SealPartId,
            }),
            Ext = Map.Ext(c.Value.Ext),
        }),
        IoAssignments = Map.List(d.IoAssignments, a => new IoAssignmentDto
        {
            Port = a.Key.Port,
            Pin = a.Key.Pin,
            Signal = Map.Text(a.Value.SignalName),
            Kind = a.Value.ConfiguredKind,
            Load = a.Value.LoadDeviceId?.Value,
            LoadCurrentA = a.Value.LoadCurrentA,
            Notes = Map.Text(a.Value.Notes),
        }),
        Ext = Map.Ext(d.Ext),
    };

    private static Device FromDto(DeviceDto d) => new()
    {
        Id = new DeviceId(d.Id),
        Tag = d.Tag,
        Parts = Map.List(d.Parts, p => new DevicePart(p.Part, p.Quantity ?? 1)),
        Functions = Map.Dictionary(
            (d.Functions ?? []).Select(f => new KeyValuePair<string, DeviceFunction>(f.Id, new DeviceFunction
            {
                Type = f.Type,
                Points = Map.Dictionary(
                    (f.Points ?? []).Select(e => new KeyValuePair<string, LocalPinRef>(e.Point, new LocalPinRef(e.Port, e.Pin))),
                    $"function point of device '{d.Tag}'"),
                PartFunction = f.PartFunction,
                Values = Map.Strings(f.Values),
                Signal = f.Signal ?? string.Empty,
                Load = f.Load is { } load ? new DeviceId(load) : null,
                Notes = f.Notes ?? string.Empty,
            })),
            $"function of device '{d.Tag}'"),
        Values = Map.Strings(d.Values),
        Description = d.Description ?? string.Empty,
        Location = d.Location,
        ParentId = d.Parent is { } parent ? new DeviceId(parent) : null,
        VariantExpr = d.Variant,
        DynamicPinCount = d.DynamicPins ?? 0,
        PinNotes = Map.Dictionary(
            (d.PinNotes ?? []).Select(n => new KeyValuePair<LocalPinRef, string>(new LocalPinRef(n.Port, n.Pin), n.Note)),
            $"pin note of device '{d.Tag}'"),
        HarnessConnectors = Map.Index(
            (d.HarnessConnectors ?? []).Select(c => new HarnessConnector
            {
                PortId = c.Port,
                Tag = c.Tag,
                HousingPartId = c.Housing,
                HarnessId = c.Harness is { } h ? new HarnessId(h) : null,
                NodeId = c.Node is { } n ? new NodeId(n) : null,
                Cavities = Map.Dictionary(
                    (c.Cavities ?? []).Select(a => new KeyValuePair<string, CavityAssignment>(
                        a.Pin,
                        new CavityAssignment { CavityId = a.Cavity, TerminalPartId = a.Terminal, SealPartId = a.Seal })),
                    $"cavity assignment of connector '{c.Tag}'"),
                Ext = Map.Ext(c.Ext),
            }),
            c => c.PortId,
            $"harness connector port of device '{d.Tag}'"),
        IoAssignments = Map.Index(
            (d.IoAssignments ?? []).Select(a => new IoAssignment
            {
                Pin = new LocalPinRef(a.Port, a.Pin),
                SignalName = a.Signal ?? string.Empty,
                ConfiguredKind = a.Kind,
                LoadDeviceId = a.Load is { } load ? new DeviceId(load) : null,
                LoadCurrentA = a.LoadCurrentA,
                Notes = a.Notes ?? string.Empty,
            }),
            a => a.Pin,
            $"I/O assignment of device '{d.Tag}'"),
        Ext = Map.Ext(d.Ext),
    };
}
