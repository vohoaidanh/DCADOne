// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Project;
using Dcad.Core.Commands.Variants;
using Dcad.Core.Library;
using Dcad.Core.Model;
using static Dcad.Core.Tests.Fixture;
using static Dcad.Core.Tests.SampleProject;

namespace Dcad.Core.Tests;

/// <summary>SE-10: what a piece of one project needs comes along when it is pasted into another.</summary>
public sealed class BringDefinitionsTests
{
    /// <summary>The sample's relay and lamp with the wire between them, taken from <paramref name="source"/>.</summary>
    private static BringDefinitions Piece(ProjectDocument source) =>
        BringDefinitions.Of(source, [source.Devices[D(Relay)], source.Devices[D(Lamp1)]], source.Wires.Values.Take(1), []);

    [Fact]
    public void PartsTheOtherProjectAndItsLibrariesLack_ComeWithTheirSymbolsTypesAndGroups()
    {
        var source = Build();

        var after = Empty().Run(Piece(source), InMemoryPartCatalog.Empty);

        Assert.Equal(source.LocalParts[TestParts.Relay.Id], after.LocalParts[TestParts.Relay.Id]);
        Assert.Equal(source.LocalParts[TestParts.Lamp.Id], after.LocalParts[TestParts.Lamp.Id]);
        Assert.DoesNotContain(TestParts.Ecu.Id, after.LocalParts.Keys); // not used by the piece
        Assert.Contains(TestParts.RelayCoil.Id, after.LocalSymbols.Keys);
        Assert.Contains(TestParts.RelayContact.Id, after.LocalSymbols.Keys);
        Assert.All(PartFunctions.Of(source, InMemoryPartCatalog.Empty, TestParts.Relay).Where(f => source.LocalFunctionTypes.ContainsKey(f.Type)),
            f => Assert.Contains(f.Type, after.LocalFunctionTypes.Keys));
        Assert.Empty(after.Devices); // only the definitions
        Assert.Empty(after.Wires);
    }

    [Fact]
    public void WhatTheOtherProjectHasItself_IsNeverReplaced()
    {
        var source = Build();
        var own = TestParts.Relay with { Description = "its own", Revision = 9 };
        var target = Empty() with { LocalParts = Empty().LocalParts.SetItem(own.Id, own) };

        Assert.Equal(own, target.Run(Piece(source)).LocalParts[own.Id]);
    }

    [Fact]
    public void LocationsAndColoursInUse_ComeToo_WithoutTheHarnessRuleOfTheOtherProject()
    {
        var source = Build()
            .Run(new AddLocation(new Location("bay-7", "Bay 7")))
            .Run(new AddLocation(new Location("bay-8", "Bay 8")))
            .Run(new SetColor(new ColorDefinition("ZZ", 0xAA1122)));
        source = source.Run(new UpdateDevice(source.Devices[D(Relay)] with { Location = "bay-7" }));
        var wire = source.Wires.Values.First() with { Color = "RD/ZZ" };
        source = source with { Wires = source.Wires.SetItem(wire.Id, wire) };

        var after = Empty().Run(Piece(source));

        Assert.Equal("Bay 7", after.Locations["bay-7"].Name);
        Assert.Null(after.Locations["bay-7"].HarnessId);
        Assert.False(after.Locations.ContainsKey("bay-8"));
        Assert.Equal(0xAA1122u, after.ColorTable["ZZ"].Rgb);
    }

    [Fact]
    public void OptionsOfAVariantExpression_ComeToo()
    {
        var source = Build().Run(new AddOption(new VariantOption("FOG", "Fog lamps"))).Run(new AddOption(new VariantOption("TOW", "Tow bar")));
        source = source.Run(new UpdateDevice(source.Devices[D(Relay)] with { VariantExpr = "FOG" }));

        var after = Empty().Run(Piece(source));

        Assert.Equal(["FOG"], after.Options.Keys);
    }

    [Fact]
    public void InTheSameProject_NothingChanges()
    {
        var source = Build();

        Assert.Equal(source, source.Run(Piece(source)));
    }
}
