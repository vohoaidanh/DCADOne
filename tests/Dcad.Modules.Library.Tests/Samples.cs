// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Core;
using Dcad.Core.Library;

namespace Dcad.Modules.Library.Tests;

/// <summary>Parts for the manager's tests: two user libraries and the bundled one.</summary>
internal static class Samples
{
    public static Part Part(string id, string mpn, string maker, ProductGroupId category, int pins = 2, string description = "",
        string? source = null, Completeness completeness = Completeness.Complete) => new()
        {
            Id = PartId.Parse(id),
            Manufacturer = maker,
            Mpn = mpn,
            Description = description,
            Group = category,
            Completeness = completeness,
            SourceLibrary = source,
            ConnectionPoints = [new PortDef { Id = "P", Pins = [.. Enumerable.Range(1, pins).Select(i => new PinDef { Id = i.ToString(CultureInfo.InvariantCulture) })] }],
        };

    /// <summary>ADR 0023 §8: the blocks whose fields the tests' attribute definitions fill (a relay's coil and contact, a fuse).</summary>
    public static IReadOnlyList<FunctionDefinition> Blocks { get; } =
    [
        new() { Id = FunctionTypeId.Parse("dcad/coil"), Points = ["A1", "A2"], Properties = ["coilVoltage"] },
        new() { Id = FunctionTypeId.Parse("dcad/contact-co"), Points = ["11", "12", "14"], Properties = ["contactRating"] },
        new() { Id = FunctionTypeId.Parse("dcad/fuse"), Points = ["1", "2"], Properties = ["ratingA"] },
    ];

    public static FakeLibraryService Service()
    {
        var relay = Part("acme/relay-xyz", "RX-12-5", "ACME", ProductGroupId.Relay, 5, "Mini relay 12 V", "acme");
        var fuse = Part("generic/fuse-10a", "fuse-10a", "Generic", ProductGroupId.Fuse, 2, "Blade fuse 10 A", "acme");
        var lamp = Part("generic/lamp-h7", "lamp-h7", "Generic", ProductGroupId.Lamp, 2, "Halogen lamp H7", "dcad.base", Completeness.Partial);
        var horn = Part("user/horn", "horn-twin", "Bosch", ProductGroupId.Motor, 2, "Twin horn", "user.local", Completeness.Stub);
        var service = new FakeLibraryService(
            FakeLibraryService.User("acme", "ACME vehicle", readOnly: true),
            FakeLibraryService.User("user.local", "My library"),
            FakeLibraryService.Bundled())
        {
            Catalog = new InMemoryPartCatalog([relay, fuse, lamp, horn], functionTypes: Blocks),
        };
        service.Holders[relay.Id] = ["acme"];
        service.Holders[fuse.Id] = ["acme", "dcad.base"]; // the bundled copy is hidden by ACME's
        service.Holders[lamp.Id] = ["dcad.base"];
        service.Holders[horn.Id] = ["user.local"];
        return service;
    }
}
