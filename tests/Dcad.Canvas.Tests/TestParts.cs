// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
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
        Category = PartCategory.Lamp,
        Ports = [new PortDef { Id = "X1", Pins = [new PinDef { Id = "1" }, new PinDef { Id = "2" }] }],
    };

    public static Part Relay { get; } = new()
    {
        Id = PartId.Parse("test/relay"),
        Manufacturer = "Test",
        Mpn = "relay",
        Category = PartCategory.Relay,
        Ports = [new PortDef { Id = "P", Pins = [new PinDef { Id = "85" }, new PinDef { Id = "86" }] }],
        Symbols =
        [
            new SymbolDef
            {
                Id = "coil",
                Graphics = [new RectanglePrimitive(new Point2(0, 0), new Point2(10, 10))],
                PinAnchors =
                [
                    new SymbolPinAnchor(new("P", "85"), new(0, 5), Direction.Left),
                    new SymbolPinAnchor(new("P", "86"), new(10, 5), Direction.Right),
                ],
            },
        ],
    };

    public static InMemoryPartCatalog Catalog { get; } = new([Lamp, Relay]);
}
