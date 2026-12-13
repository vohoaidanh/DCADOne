// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Library;

namespace Dcad.Engine.Tests;

/// <summary>Small, fictional library used by the Engine tests.</summary>
internal static class TestParts
{
    /// <summary>ADR 0023 §8: the relay's blocks - a main coil and a changeover - named after the relay's pins.</summary>
    public static FunctionDefinition Coil { get; } = new()
    {
        Id = FunctionTypeId.Parse("test/coil"),
        Group = "coil",
        Points = ["85", "86"],
        Links = [new FunctionLink("85", "86", InternalLinkKind.Coil)],
        Main = true,
    };

    public static FunctionDefinition Changeover { get; } = new()
    {
        Id = FunctionTypeId.Parse("test/changeover"),
        Group = "contact",
        Points = ["30", "87", "87a"],
        Links = [new FunctionLink("30", "87", InternalLinkKind.ContactNO), new FunctionLink("30", "87a", InternalLinkKind.ContactNC)],
    };

    public static FunctionDefinition NormallyOpen { get; } = new()
    {
        Id = FunctionTypeId.Parse("test/no"),
        Group = "contact",
        Points = ["13", "14"],
        Links = [new FunctionLink("13", "14", InternalLinkKind.ContactNO)],
    };

    /// <summary>The relay's drawings, library symbols since ADR 0020; symbol pins are named after the relay's pins.</summary>
    public static LibrarySymbol RelayCoil { get; } = new()
    {
        Id = SymbolRef.Parse("test/relay-coil"),
        Function = Coil.Id,
        Pins = [new LibrarySymbolPin("85", new(0, 0), Direction.Left), new LibrarySymbolPin("86", new(10, 0), Direction.Right)],
    };

    public static LibrarySymbol RelayContact { get; } = new()
    {
        Id = SymbolRef.Parse("test/relay-contact"),
        Function = Changeover.Id,
        Pins =
        [
            new LibrarySymbolPin("30", new(0, 0), Direction.Left),
            new LibrarySymbolPin("87", new(10, 0), Direction.Right),
            new LibrarySymbolPin("87a", new(10, -5), Direction.Right),
        ],
    };

    public static Part Relay { get; } = new()
    {
        Id = PartId.Parse("test/relay"),
        Manufacturer = "Test",
        Mpn = "relay",
        Group = ProductGroupId.Relay,
        ConnectionPoints =
        [
            new PortDef
            {
                Id = "P",
                Kind = PortKind.Blade,
                Pins = [Pin("30"), Pin("85"), Pin("86"), Pin("87"), Pin("87a")],
            },
        ],
        Functions =
        [
            Map("coil", Coil, RelayCoil, "85", "86"),
            Map("contact", Changeover, RelayContact, "30", "87", "87a"),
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
                Pins = [Pin("1"), new PinDef { Id = "2", Role = PinRole.Ground, Name = "GND" }],
            },
        ],
    };

    public static Part Fuse { get; } = new()
    {
        Id = PartId.Parse("test/fuse"),
        Manufacturer = "Test",
        Mpn = "fuse",
        Group = ProductGroupId.Fuse,
        ConnectionPoints =
        [
            new PortDef
            {
                Id = "P",
                Kind = PortKind.Blade,
                Pins = [new PinDef { Id = "1", MaxCurrentA = 10 }, new PinDef { Id = "2", MaxCurrentA = 10 }],
            },
        ],
        InternalLinks = [new InternalLink(new("P", "1"), new("P", "2"), InternalLinkKind.Fuse)],
    };

    public static FunctionDefinition HighSide { get; } = Block("io-do-hs", IoKind.HighSideOut, "Q");

    public static FunctionDefinition Pwm { get; } = Block("io-pwm", IoKind.PwmOut, "Q");

    public static FunctionDefinition LowSide { get; } = Block("io-do-ls", IoKind.LowSideOut, "Q");

    public static FunctionDefinition Can { get; } = Block("io-can", IoKind.Can, "H", "L");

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
            Channel("out1", HighSide, "CH1", ["Q"], ["1"], "10") with { Alternatives = [Pwm.Id] },
            Channel("out2", LowSide, "CH2", ["Q"], ["2"], "2"),
            Channel("can", Can, "CAN1", ["H", "L"], ["3", "4"]),
        ],
    };

    public static InMemoryPartCatalog Catalog { get; } = new([Relay, Lamp, Fuse, Ecu], [RelayCoil, RelayContact], functionTypes: [Coil, Changeover, NormallyOpen, HighSide, Pwm, LowSide, Can]);

    private static PartFunction Map(string role, FunctionDefinition block, LibrarySymbol symbol, params string[] pins) => new()
    {
        Id = role,
        Type = block.Id,
        Symbol = symbol.Id,
        Points = ValueDictionary.Create(pins.Select(p => new KeyValuePair<string, LocalPinRef>(p, new("P", p)))),
    };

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
