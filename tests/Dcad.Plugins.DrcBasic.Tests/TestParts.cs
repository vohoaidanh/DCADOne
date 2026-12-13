// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.Core.Model;

namespace Dcad.Plugins.DrcBasic.Tests;

/// <summary>Small, fictional library used by the DrcBasic rule tests.</summary>
internal static class TestParts
{
    public static Part Relay { get; } = new()
    {
        Id = PartId.Parse("test/relay"),
        Manufacturer = "Test",
        Mpn = "relay",
        Group = ProductGroupId.Relay,
        ConnectionPoints = [new PortDef { Id = "P", Kind = PortKind.Blade, Pins = [Pin("30"), Pin("85"), Pin("86"), Pin("87")] }],
        InternalLinks =
        [
            new InternalLink(new("P", "85"), new("P", "86"), InternalLinkKind.Coil),
            new InternalLink(new("P", "30"), new("P", "87"), InternalLinkKind.ContactNO),
        ],
    };

    public static Part Lamp { get; } = new()
    {
        Id = PartId.Parse("test/lamp"),
        Manufacturer = "Test",
        Mpn = "lamp",
        Group = ProductGroupId.Lamp,
        ConnectionPoints =
        [
            new PortDef
            {
                Id = "X1",
                Kind = PortKind.Connector,
                Pins = [new PinDef { Id = "1", RecommendedCsaMm2 = 1.0 }, new PinDef { Id = "2", Role = PinRole.Ground, Name = "GND" }],
            },
        ],
    };

    public static Part Fuse { get; } = new()
    {
        Id = PartId.Parse("test/fuse"),
        Manufacturer = "Test",
        Mpn = "fuse",
        Group = ProductGroupId.Fuse,
        ConnectionPoints = [new PortDef { Id = "P", Kind = PortKind.Blade, Pins = [new PinDef { Id = "1", MaxCurrentA = 10 }, new PinDef { Id = "2", MaxCurrentA = 10 }] }],
        InternalLinks = [new InternalLink(new("P", "1"), new("P", "2"), InternalLinkKind.Fuse)],
    };

    /// <summary>P7: the fuse block, whose rating is a value of the device's function when the device has no part.</summary>
    public static FunctionDefinition FuseBlock { get; } = new()
    {
        Id = FunctionTypeId.Parse("dcad/fuse"),
        Group = "protection",
        Points = ["1", "2"],
        Links = [new FunctionLink("1", "2", InternalLinkKind.Fuse)],
        Properties = ["rating"],
    };

    /// <summary>A fuse drawn first (ADR 0023 §3): a device with no part and one fuse function on port P, rated <paramref name="rating"/> A.</summary>
    public static Device PartlessFuse(DeviceId id, string tag, string rating) => new()
    {
        Id = id,
        Tag = tag,
        Functions = ValueDictionary.Create([new KeyValuePair<string, DeviceFunction>("fuse", new DeviceFunction
        {
            Type = FuseBlock.Id,
            Points = ValueDictionary.Create([new KeyValuePair<string, LocalPinRef>("1", new("P", "1")), new KeyValuePair<string, LocalPinRef>("2", new("P", "2"))]),
            Values = ValueDictionary.Create([new KeyValuePair<string, string>("rating", rating)]),
        })]),
    };

    public static FunctionDefinition HighSide { get; } = Block("io-do-hs", IoKind.HighSideOut, "Q");

    public static FunctionDefinition LowSide { get; } = Block("io-do-ls", IoKind.LowSideOut, "Q");

    public static FunctionDefinition Can { get; } = Block("io-can", IoKind.Can, "H", "L");

    public static FunctionDefinition CanHigh { get; } = Block("io-can-h", IoKind.Can, "H");

    public static Part Ecu { get; } = new()
    {
        Id = PartId.Parse("test/ecu"),
        Manufacturer = "Test",
        Mpn = "ecu",
        Group = ProductGroupId.Controller,
        ConnectionPoints =
        [
            new PortDef
            {
                Id = "X1",
                Pins =
                [
                    Pin("1"),
                    Pin("2"),
                    Pin("3"),
                    Pin("4"),
                    new PinDef { Id = "5", Role = PinRole.Power },
                    new PinDef { Id = "6", Role = PinRole.Ground },
                ],
            },
        ],
        // ADR 0023 §8: the channels are functions - kind from the block, name and limit from the function.
        Functions =
        [
            Channel("out1", HighSide, "CH1", ["Q"], ["1"], "10"),
            Channel("out2", LowSide, "CH2", ["Q"], ["2"], "2"),
            Channel("can", Can, "CAN1", ["H", "L"], ["3", "4"]),
        ],
    };

    public static Part NewerLibraryPart(PartId id, int revision) => new()
    {
        Id = id,
        Manufacturer = "Test",
        Mpn = id.Mpn,
        Group = ProductGroupId.Generic,
        Revision = revision,
    };

    public static Part Battery { get; } = new()
    {
        Id = PartId.Parse("test/battery"),
        Manufacturer = "Test",
        Mpn = "battery",
        Group = ProductGroupId.Battery,
        ConnectionPoints = [new PortDef { Id = "POS", Pins = [new PinDef { Id = "1", Role = PinRole.Power, Direction = PinDirection.Out }] }],
    };

    public static InMemoryPartCatalog Catalog { get; } = new([Relay, Lamp, Fuse, Ecu, Battery], functionTypes: [FuseBlock, HighSide, LowSide, Can, CanHigh]);

    private static PinDef Pin(string id) => new() { Id = id };

    private static FunctionDefinition Block(string id, IoKind kind, params string[] points) =>
        new() { Id = FunctionTypeId.Parse($"dcad/{id}"), Group = "io", Points = [.. points], Properties = ["maxCurrent", "loadCurrent"], Io = kind };

    public static PartFunction Channel(string id, FunctionDefinition block, string name, string[] points, string[] pins, string? maxCurrent = null) => new()
    {
        Id = id,
        Type = block.Id,
        Name = name,
        Points = ValueDictionary.Create(points.Zip(pins, (point, pin) => new KeyValuePair<string, LocalPinRef>(point, new("X1", pin)))),
        Values = maxCurrent is null ? ValueDictionary<string, string>.Empty : ValueDictionary.Create([new KeyValuePair<string, string>("maxCurrent", maxCurrent)]),
    };
}
