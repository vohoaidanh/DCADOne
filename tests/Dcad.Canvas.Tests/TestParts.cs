// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Library;

namespace Dcad.Canvas.Tests;

/// <summary>Small, fictional library used by the Canvas tests.</summary>
internal static class TestParts
{
    public static Part Lamp { get; } = new()
    {
        Id = PartId.Parse("test/lamp"),
        Manufacturer = "Test",
        Mpn = "lamp",
        Group = ProductGroupId.Lamp,
        ConnectionPoints = [new PortDef { Id = "X1", Pins = [new PinDef { Id = "1" }, new PinDef { Id = "2" }] }],
    };

    /// <summary>The coil drawing of <see cref="Relay"/>, a library symbol since ADR 0020.</summary>
    public static LibrarySymbol RelayCoil { get; } = new()
    {
        Id = SymbolRef.Parse("test/relay-coil"),
        Graphics = [new RectanglePrimitive(new Point2(0, 0), new Point2(10, 10))],
        Pins = [new LibrarySymbolPin("85", new(0, 5), Direction.Left), new LibrarySymbolPin("86", new(10, 5), Direction.Right)],
    };

    public static Part Relay { get; } = new()
    {
        Id = PartId.Parse("test/relay"),
        Manufacturer = "Test",
        Mpn = "relay",
        Group = ProductGroupId.Relay,
        ConnectionPoints = [new PortDef { Id = "P", Pins = [new PinDef { Id = "85" }, new PinDef { Id = "86" }] }],
        Functions =
        [
            new PartFunction
            {
                Id = "coil",
                Type = FunctionTypes.BlackBox,
                Symbol = RelayCoil.Id,
                Points = ValueDictionary.Create([new KeyValuePair<string, LocalPinRef>("85", new("P", "85")), new("86", new("P", "86"))]),
            },
        ],
    };

    public static InMemoryPartCatalog Catalog { get; } = new([Lamp, Relay], [RelayCoil]);

    /// <summary><paramref name="part"/> drawn as <paramref name="role"/> by a pinless library symbol with these anchors, and a catalog holding both.</summary>
    public static (Part Part, InMemoryPartCatalog Catalog) WithAnchors(Part part, string role, params SymbolAnchor[] anchors)
    {
        var symbol = new LibrarySymbol { Id = SymbolRef.Parse($"test/{role}"), Anchors = [.. anchors] };
        var drawn = part with { Functions = [new PartFunction { Id = role, Type = FunctionTypes.BlackBox, Symbol = symbol.Id }] };
        return (drawn, new InMemoryPartCatalog([drawn], [symbol]));
    }
}
