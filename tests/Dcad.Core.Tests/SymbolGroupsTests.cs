// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Library;

namespace Dcad.Core.Tests;

/// <summary>CR-40: how the libraries' arrangements are laid over each other, and where a symbol ends up.</summary>
public sealed class SymbolGroupsTests
{
    private static readonly LibrarySymbol Fuse = Symbol("dcad.iec/fuse", "dcad/fuse");

    private static readonly SymbolGroupLayer Base = new()
    {
        SourceLibrary = "dcad",
        Groups =
        [
            Group("dcad/io", "I/O", order: 20),
            Group("dcad/io-in", "Inputs", "dcad/io", 10),
            Group("dcad/protection", "Protection", order: 10),
        ],
        Functions = Places("dcad/fuse", "dcad/protection"),
    };

    [Fact]
    public void ASymbolStandsWhereItsTypeIsPlaced_AndInOtherWhenNobodyPlacesIt()
    {
        var groups = new SymbolGroups([Base]);

        Assert.Equal(new SymbolPlace(Id("dcad/protection"), "dcad", ByType: true), groups.PlaceOf(Fuse));
        Assert.Equal(new SymbolPlace(SymbolGroups.Other, null), groups.PlaceOf(Symbol("acme/x", "acme/x")));
        Assert.Equal(new SymbolPlace(SymbolGroups.Other, null), groups.PlaceOf(Symbol("acme/x", null)));
        Assert.Equal(SymbolGroups.Other, Assert.Single(groups.Path(SymbolGroups.Other)).Id);
        Assert.Empty(groups.Problems);
    }

    [Fact]
    public void AHigherLibrary_ChangesOnlyTheFieldsItGives()
    {
        var company = new SymbolGroupLayer { Groups = [new SymbolGroup { Id = Id("dcad/io-in"), Names = Names("vi", "Đầu vào") }] };

        var group = new SymbolGroups([company, Base]).All[Id("dcad/io-in")];

        Assert.Equal(("Inputs", "Đầu vào"), (group.NameIn("en"), group.NameIn("vi")));
        Assert.Equal((Id("dcad/io"), 10), (group.Parent, group.Order));
    }

    [Fact]
    public void AGroupCanMove_UnderAnother_AndToTheTop()
    {
        var company = new SymbolGroupLayer
        {
            Groups =
            [
                new SymbolGroup { Id = Id("dcad/protection"), Parent = Id("dcad/io") },
                new SymbolGroup { Id = Id("dcad/io-in"), IsTopLevel = true },
            ],
        };
        var groups = new SymbolGroups([company, Base]);

        Assert.Equal(["dcad/io", "dcad/protection"], groups.Path(Id("dcad/protection")).Select(g => g.Id.Value));
        Assert.Equal(["dcad/io-in"], groups.Path(Id("dcad/io-in")).Select(g => g.Id.Value));
    }

    [Fact]
    public void TheHighestLibraryDecides_AndInsideOneTheSymbolGoesBeforeItsType()
    {
        var bundled = Base with { Symbols = Places(SymbolRef.Parse("dcad.iec/fuse"), "dcad/io") };
        Assert.Equal(Id("dcad/io"), new SymbolGroups([bundled]).PlaceOf(Fuse).Group);

        // The company's rule for the type wins over dcad's rule for the one symbol, and takes a symbol dcad adds later.
        var company = new SymbolGroupLayer { SourceLibrary = "acme", Groups = [Group("acme/box", "Box")], Functions = Places("dcad/fuse", "acme/box") };
        var groups = new SymbolGroups([company, bundled]);
        Assert.Equal(new SymbolPlace(Id("acme/box"), "acme", ByType: true), groups.PlaceOf(Fuse));
        Assert.Equal(Id("acme/box"), groups.PlaceOf(Symbol("dcad.iec/fuse-new", "dcad/fuse")).Group);
    }

    [Fact]
    public void APlaceInAnUnknownGroup_IsPassedOver_AndReported()
    {
        var company = new SymbolGroupLayer { Functions = Places("dcad/fuse", "acme/gone") };
        var groups = new SymbolGroups([company, Base]);

        Assert.Equal(Id("dcad/protection"), groups.PlaceOf(Fuse).Group);
        Assert.Equal("SYMBOL_GROUP_UNKNOWN", Assert.Single(groups.Problems).Code);
    }

    [Fact]
    public void AnUnknownParent_OrACircle_PutsTheGroupAtTheTop_AndIsReported()
    {
        var groups = new SymbolGroups(
        [
            new SymbolGroupLayer
            {
                Groups = [Group("t/a", "A", "t/b"), Group("t/b", "B", "t/a"), Group("t/below", "Below", "t/a"), Group("t/lost", "Lost", "t/none")],
            },
        ]);

        Assert.Equal(["SYMBOL_GROUP_PARENT_UNKNOWN", "SYMBOL_GROUP_CYCLE", "SYMBOL_GROUP_CYCLE"], groups.Problems.Select(p => p.Code));
        Assert.Equal(["t/a"], groups.Path(Id("t/a")).Select(g => g.Id.Value));
        Assert.Equal(["t/a", "t/below"], groups.Path(Id("t/below")).Select(g => g.Id.Value));
        Assert.Equal(["t/lost"], groups.Path(Id("t/lost")).Select(g => g.Id.Value));
    }

    [Fact]
    public void HiddenSymbols_AreThoseAnyLibraryHides()
    {
        var groups = new SymbolGroups([new SymbolGroupLayer { Hidden = [Fuse.Id] }, Base]);

        Assert.True(groups.IsHidden(Fuse.Id));
        Assert.False(groups.IsHidden(SymbolRef.Parse("dcad.iec/lamp")));
    }

    [Fact]
    public void TheArrangementOfACatalog_IsMadeOncePerContent()
    {
        var live = new LivePartCatalog(new InMemoryPartCatalog([], symbolGroups: [Base]));
        var before = SymbolGroups.Of(live);
        Assert.Same(before, SymbolGroups.Of(live));

        live.Swap(InMemoryPartCatalog.Empty);

        Assert.Equal(SymbolGroups.Other, SymbolGroups.Of(live).PlaceOf(Fuse).Group);
    }

    private static SymbolGroupId Id(string id) => SymbolGroupId.Parse(id);

    private static SymbolGroup Group(string id, string name, string? parent = null, int? order = null) =>
        new() { Id = Id(id), Names = Names("en", name), Parent = parent is null ? null : Id(parent), Order = order };

    private static ValueDictionary<string, string> Names(string language, string name) => ValueDictionary<string, string>.Empty.SetItem(language, name);

    private static ValueDictionary<FunctionTypeId, SymbolGroupId> Places(string function, string group) =>
        ValueDictionary<FunctionTypeId, SymbolGroupId>.Empty.SetItem(FunctionTypeId.Parse(function), Id(group));

    private static ValueDictionary<SymbolRef, SymbolGroupId> Places(SymbolRef symbol, string group) =>
        ValueDictionary<SymbolRef, SymbolGroupId>.Empty.SetItem(symbol, Id(group));

    private static LibrarySymbol Symbol(string id, string? function) =>
        new() { Id = SymbolRef.Parse(id), Function = function is null ? null : FunctionTypeId.Parse(function) };
}
