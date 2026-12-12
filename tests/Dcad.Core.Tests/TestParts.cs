// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Library;

namespace Dcad.Core.Tests;

/// <summary>Small, fictional library used by the tests.</summary>
internal static class TestParts
{
    public static Part Housing2 { get; } = new()
    {
        Id = PartId.Parse("te/2way-housing"),
        Manufacturer = "TE",
        Mpn = "2way-housing",
        Group = ProductGroupId.ConnectorHousing,
        Housing = new ConnectorHousingData
        {
            Cavities = [new CavityDef { Id = "1", CompatibleTerminalIds = [PartId.Parse("te/terminal-1")] }, new CavityDef { Id = "2", CompatibleTerminalIds = [PartId.Parse("te/terminal-1")] }],
        },
    };

    /// <summary>The relay's drawings, library symbols since ADR 0020; symbol pins are named after the relay's pins.</summary>
    public static LibrarySymbol RelayCoil { get; } = new()
    {
        Id = SymbolRef.Parse("test/relay-coil"),
        Pins = [new LibrarySymbolPin("85", new(0, 0), Direction.Left), new LibrarySymbolPin("86", new(10, 0), Direction.Right)],
    };

    public static LibrarySymbol RelayContact { get; } = new()
    {
        Id = SymbolRef.Parse("test/relay-contact"),
        Pins =
        [
            new LibrarySymbolPin("30", new(0, 0), Direction.Left),
            new LibrarySymbolPin("87", new(10, 0), Direction.Right),
            new LibrarySymbolPin("87a", new(10, -5), Direction.Right),
        ],
    };

    public static Part Relay { get; } = new()
    {
        Id = PartId.Parse("bosch/0332019150"),
        Manufacturer = "Bosch",
        Mpn = "0332019150",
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
        InternalLinks =
        [
            new InternalLink(new("P", "85"), new("P", "86"), InternalLinkKind.Coil),
            new InternalLink(new("P", "30"), new("P", "87"), InternalLinkKind.ContactNO),
            new InternalLink(new("P", "30"), new("P", "87a"), InternalLinkKind.ContactNC),
        ],
        Functions =
        [
            Map("coil", RelayCoil, "85", "86"),
            Map("contact", RelayContact, "30", "87", "87a"),
        ],
    };

    public static Part Lamp { get; } = new()
    {
        Id = PartId.Parse("hella/lamp-h4"),
        Manufacturer = "Hella",
        Mpn = "lamp-h4",
        Group = ProductGroupId.Lamp,
        ConnectionPoints =
        [
            new PortDef
            {
                Id = "X1",
                Kind = PortKind.Connector,
                Pins = [Pin("1"), new PinDef { Id = "2", Role = PinRole.Ground }],
                MatingPartIds = [Housing2.Id],
            },
        ],
    };

    public static FunctionDefinition HighSide { get; } = Block("io-do-hs", IoKind.HighSideOut, "Q");

    public static FunctionDefinition Pwm { get; } = Block("io-pwm", IoKind.PwmOut, "Q");

    public static FunctionDefinition LowSide { get; } = Block("io-do-ls", IoKind.LowSideOut, "Q");

    public static FunctionDefinition AnalogIn { get; } = Block("io-ai", IoKind.AnalogInVoltage, "I");

    public static FunctionDefinition DigitalIn { get; } = Block("io-di", IoKind.DigitalIn, "I");

    public static FunctionDefinition Can { get; } = Block("io-can", IoKind.Can, "H", "L");

    public static IReadOnlyList<FunctionDefinition> IoBlocks { get; } = [HighSide, Pwm, LowSide, AnalogIn, DigitalIn, Can];

    public static Part Ecu { get; } = new()
    {
        Id = PartId.Parse("acme/bcm-48"),
        Manufacturer = "ACME",
        Mpn = "bcm-48",
        Group = ProductGroupId.Controller,
        ConnectionPoints =
        [
            new PortDef
            {
                Id = "X1",
                Kind = PortKind.Connector,
                MatingPartIds = [PartId.Parse("te/48way")],
                Pins =
                [
                    new PinDef { Id = "1", Name = "Output 1" },
                    new PinDef { Id = "2", Name = "Output 2" },
                    new PinDef { Id = "3", Name = "Input 3" },
                    new PinDef { Id = "4", Name = "CAN high" },
                    new PinDef { Id = "5", Name = "CAN low" },
                    new PinDef { Id = "6", Role = PinRole.Power },
                ],
            },
        ],
        // ADR 0023 §8: an ECU's channels are its functions - kind from the block, name and limits from the function.
        Functions =
        [
            Channel("out1", HighSide, "CH1", ["Q"], ["1"], ("maxCurrent", "10")) with { Alternatives = [Pwm.Id] },
            Channel("out2", LowSide, "CH2", ["Q"], ["2"], ("maxCurrent", "2")),
            Channel("in3", AnalogIn, "CH3", ["I"], ["3"]) with { Alternatives = [DigitalIn.Id] },
            Channel("can", Can, "CAN1", ["H", "L"], ["4", "5"]),
        ],
    };

    public static Part CanCable { get; } = new()
    {
        Id = PartId.Parse("lapp/can-2x0.5"),
        Manufacturer = "Lapp",
        Mpn = "can-2x0.5",
        Group = ProductGroupId.Cable,
        Cable = new CableData { Cores = [new CableCoreDef("1", "WH", 0.5), new CableCoreDef("2", "BN", 0.5)], Shielded = true, OuterDiaMm = 5.2 },
    };

    public static InMemoryPartCatalog Catalog { get; } = new([Housing2, Relay, Lamp, Ecu, CanCable], [RelayCoil, RelayContact], functionTypes: IoBlocks);

    /// <summary>A role drawn by <paramref name="symbol"/>, its pins on port P under the same names.</summary>
    public static PartFunction Map(string role, LibrarySymbol symbol, params string[] pins) => new()
    {
        Id = role,
        Type = FunctionTypes.ForSymbol(symbol),
        Symbol = symbol.Id,
        Points = ValueDictionary.Create(pins.Select(p => new KeyValuePair<string, LocalPinRef>(p, new("P", p)))),
    };

    private static PinDef Pin(string id) => new() { Id = id };

    private static FunctionDefinition Block(string id, IoKind kind, params string[] points) =>
        new() { Id = FunctionTypeId.Parse($"dcad/{id}"), Group = "io", Points = [.. points], Properties = ["maxCurrent", "loadCurrent"], Io = kind };

    private static PartFunction Channel(string id, FunctionDefinition block, string name, string[] points, string[] pins, params (string Key, string Value)[] values) => new()
    {
        Id = id,
        Type = block.Id,
        Name = name,
        Points = ValueDictionary.Create(points.Zip(pins, (point, pin) => new KeyValuePair<string, LocalPinRef>(point, new("X1", pin)))),
        Values = ValueDictionary.Create(values.Select(v => new KeyValuePair<string, string>(v.Key, v.Value))),
    };
}
