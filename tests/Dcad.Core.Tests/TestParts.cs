// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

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
        Category = PartCategory.ConnectorHousing,
        Housing = new ConnectorHousingData
        {
            Cavities = [new CavityDef { Id = "1", CompatibleTerminalIds = [PartId.Parse("te/terminal-1")] }, new CavityDef { Id = "2", CompatibleTerminalIds = [PartId.Parse("te/terminal-1")] }],
        },
    };

    public static Part Relay { get; } = new()
    {
        Id = PartId.Parse("bosch/0332019150"),
        Manufacturer = "Bosch",
        Mpn = "0332019150",
        Category = PartCategory.Relay,
        Ports =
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
        Symbols =
        [
            new SymbolDef
            {
                Id = "coil",
                IsPartial = true,
                PinAnchors = [new SymbolPinAnchor(new("P", "85"), new(0, 0), Direction.Left), new SymbolPinAnchor(new("P", "86"), new(10, 0), Direction.Right)],
            },
            new SymbolDef
            {
                Id = "contact",
                IsPartial = true,
                PinAnchors =
                [
                    new SymbolPinAnchor(new("P", "30"), new(0, 0), Direction.Left),
                    new SymbolPinAnchor(new("P", "87"), new(10, 0), Direction.Right),
                    new SymbolPinAnchor(new("P", "87a"), new(10, -5), Direction.Right),
                ],
            },
        ],
    };

    public static Part Lamp { get; } = new()
    {
        Id = PartId.Parse("hella/lamp-h4"),
        Manufacturer = "Hella",
        Mpn = "lamp-h4",
        Category = PartCategory.Lamp,
        Ports =
        [
            new PortDef
            {
                Id = "X1",
                Kind = PortKind.Connector,
                Pins = [Pin("1"), new PinDef { Id = "2", Function = PinFunction.Ground }],
                MatingPartIds = [Housing2.Id],
            },
        ],
    };

    public static Part Ecu { get; } = new()
    {
        Id = PartId.Parse("acme/bcm-48"),
        Manufacturer = "ACME",
        Mpn = "bcm-48",
        Category = PartCategory.Controller,
        Ports =
        [
            new PortDef
            {
                Id = "X1",
                Kind = PortKind.Connector,
                MatingPartIds = [PartId.Parse("te/48way")],
                Pins =
                [
                    Io("1", IoKind.HighSideOut, 10),
                    Io("2", IoKind.LowSideOut, 2, IoKind.DigitalIn),
                    Io("3", IoKind.AnalogInVoltage, null, IoKind.DigitalIn),
                    Io("4", IoKind.Can),
                    Io("5", IoKind.Can),
                    new PinDef { Id = "6", Function = PinFunction.Power },
                ],
            },
        ],
    };

    public static Part CanCable { get; } = new()
    {
        Id = PartId.Parse("lapp/can-2x0.5"),
        Manufacturer = "Lapp",
        Mpn = "can-2x0.5",
        Category = PartCategory.Cable,
        Cable = new CableData { Cores = [new CableCoreDef("1", "WH", 0.5), new CableCoreDef("2", "BN", 0.5)], Shielded = true, OuterDiaMm = 5.2 },
    };

    public static InMemoryPartCatalog Catalog { get; } = new([Housing2, Relay, Lamp, Ecu, CanCable]);

    private static PinDef Pin(string id) => new() { Id = id };

    private static PinDef Io(string id, IoKind kind, double? maxCurrent = null, params IoKind[] alternatives) =>
        new() { Id = id, Io = new IoChannel { Kind = kind, MaxCurrentA = maxCurrent, AltKinds = [.. alternatives], ChannelName = $"CH{id}" } };
}
