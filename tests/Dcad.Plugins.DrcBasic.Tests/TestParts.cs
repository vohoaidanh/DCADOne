// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Library;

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
                Pins = [new PinDef { Id = "1", RecommendedCsaMm2 = 1.0 }, new PinDef { Id = "2", Function = PinFunction.Ground, Name = "GND" }],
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
                    Io("1", IoKind.HighSideOut, 10),
                    Io("2", IoKind.LowSideOut, 2),
                    Io("3", IoKind.Can),
                    Io("4", IoKind.Can),
                    new PinDef { Id = "5", Function = PinFunction.Power },
                    new PinDef { Id = "6", Function = PinFunction.Ground },
                ],
            },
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
        ConnectionPoints = [new PortDef { Id = "POS", Pins = [new PinDef { Id = "1", Function = PinFunction.Power, Direction = PinDirection.Out }] }],
    };

    public static InMemoryPartCatalog Catalog { get; } = new([Relay, Lamp, Fuse, Ecu, Battery]);

    private static PinDef Pin(string id) => new() { Id = id };

    private static PinDef Io(string id, IoKind kind, double? maxCurrent = null) =>
        new() { Id = id, Io = new IoChannel { Kind = kind, MaxCurrentA = maxCurrent, ChannelName = $"CH{id}" } };
}
