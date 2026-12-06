// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Library;

namespace Dcad.App.Tests;

/// <summary>A small, fictional library used by the device grid tests.</summary>
internal static class TestParts
{
    public static Part Lamp { get; } = new()
    {
        Id = PartId.Parse("hella/lamp-h4"),
        Manufacturer = "Hella",
        Mpn = "lamp-h4",
        Group = ProductGroupId.Lamp,
        ConnectionPoints = [new PortDef { Id = "X1", Kind = PortKind.Connector, Pins = [new PinDef { Id = "1" }, new PinDef { Id = "2" }] }],
    };

    public static Part Relay { get; } = new()
    {
        Id = PartId.Parse("bosch/0332019150"),
        Manufacturer = "Bosch",
        Mpn = "0332019150",
        Group = ProductGroupId.Relay,
        ConnectionPoints = [new PortDef { Id = "P", Kind = PortKind.Blade, Pins = [new PinDef { Id = "30" }, new PinDef { Id = "85" }] }],
    };

    public static Part Fuse { get; } = new()
    {
        Id = PartId.Parse("littelfuse/mini-10a"),
        Manufacturer = "Littelfuse",
        Mpn = "mini-10a",
        Group = ProductGroupId.Fuse,
        ConnectionPoints = [new PortDef { Id = "X1", Kind = PortKind.Blade, Pins = [new PinDef { Id = "1" }, new PinDef { Id = "2" }] }],
    };

    public static InMemoryPartCatalog Catalog { get; } = new([Lamp, Relay, Fuse]);
}
