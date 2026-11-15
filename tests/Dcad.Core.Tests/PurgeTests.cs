// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Parts;
using Dcad.Core.Library;
using Dcad.Core.Model;
using static Dcad.Core.Tests.Fixture;

namespace Dcad.Core.Tests;

/// <summary>S6 c (LB-35): what the project holds that nothing uses, and the removal of a project symbol.</summary>
public sealed class PurgeTests
{
    [Fact]
    public void Unused_ListsPartsNoDeviceUses_AndSymbolsNoPartMaps()
    {
        var spare = TestParts.Lamp with { Id = PartId.Parse("hella/spare"), Mpn = "spare" };
        var document = Empty()
            .Run(new AddLocalPart(TestParts.Relay))
            .Run(new AddDevice(NewDevice(1, "K1", TestParts.Relay.Id)))
            .Run(new AddLocalPart(spare))
            .Run(new AddLocalSymbol(TestParts.RelayContact with { Id = SymbolRef.Parse("acme/orphan") }));

        var (parts, symbols) = UsedParts.Unused(document);

        Assert.Equal([spare.Id], parts);
        Assert.Equal([SymbolRef.Parse("acme/orphan")], symbols);
    }

    [Fact]
    public void ATemplate_CountsAsUsed_WhenAPartDerivedFromItIs()
    {
        var template = TestParts.Lamp with { Id = PartId.Parse("hella/lamp-t"), Mpn = "lamp-t", Template = new PartTemplate() };
        var derived = TestParts.Lamp with { Id = PartId.Parse("hella/lamp-t_5"), Mpn = "lamp-t_5", DerivedFrom = template.Id };
        var document = Empty().Run(new AddLocalPart(template)).Run(new AddLocalPart(derived)).Run(new AddDevice(NewDevice(1, "E1", derived.Id)));

        Assert.Empty(UsedParts.Unused(document).Parts);
    }

    [Fact]
    public void RemoveLocalSymbol_RemovesAnUnusedOne_AndRefusesOneAPartMaps()
    {
        var orphan = TestParts.RelayContact with { Id = SymbolRef.Parse("acme/orphan") };
        var document = Empty().Run(new AddLocalPart(TestParts.Relay)).Run(new AddDevice(NewDevice(1, "K1", TestParts.Relay.Id)))
            .Run(new AddLocalSymbol(orphan));

        Assert.False(document.Run(new RemoveLocalSymbol(orphan.Id)).LocalSymbols.ContainsKey(orphan.Id));
        document.Fails(new RemoveLocalSymbol(TestParts.RelayCoil.Id), "SYMBOL_IN_USE");
        Empty().Fails(new RemoveLocalSymbol(orphan.Id), "SYMBOL_NOT_FOUND");
    }
}
