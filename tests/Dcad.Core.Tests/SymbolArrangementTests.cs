// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Library;

namespace Dcad.Core.Tests;

/// <summary>CR-41: one library's arrangement changed step by step, under a company's and over dcad's.</summary>
public sealed class SymbolArrangementTests
{
    private static readonly LibrarySymbol Fuse = Symbol("dcad.iec/fuse", "dcad/fuse");
    private static readonly LibrarySymbol Pressure = Symbol("dcad.iec/pressure", "dcad/sensor");
    private static readonly LibrarySymbol Hall = Symbol("dcad.iec/hall", "dcad/sensor");

    private static readonly SymbolGroupLayer Company = new()
    {
        SourceLibrary = "acme",
        Groups = [Group("acme/box", "Box", "dcad/protection"), new SymbolGroup { Id = Id("dcad/sensors"), Names = Names("en", "Senders") }],
        Functions = Places("dcad/fuse", "acme/box"),
        Hidden = [Hall.Id],
    };

    private static readonly SymbolGroupLayer Mine = new() { SourceLibrary = "mine" };

    private static readonly SymbolGroupLayer Base = new()
    {
        SourceLibrary = "dcad",
        Groups = [Group("dcad/protection", "Protection"), Group("dcad/sensors", "Sensors")],
        Functions = Places("dcad/fuse", "dcad/protection").SetItem(FunctionTypeId.Parse("dcad/sensor"), Id("dcad/sensors")),
    };

    private static SymbolArrangement New() => new([Company, Mine, Base], "mine");

    [Fact]
    public void AMovedSymbol_IsOneEntry_AndMovingItBackLeavesNone()
    {
        var moved = New().Move(Pressure, Id("dcad/protection"));

        Assert.Equal(new SymbolPlace(Id("dcad/protection"), "mine"), moved.Groups.PlaceOf(Pressure));
        Assert.Equal(Id("dcad/sensors"), moved.Groups.PlaceOf(Hall).Group);
        Assert.Equal(1, moved.Changes);

        var back = moved.Move(Pressure, Id("dcad/sensors"));
        Assert.Equal(0, back.Changes);
        Assert.Equal("dcad", back.Groups.PlaceOf(Pressure).Source);
        Assert.Equal(0, moved.Reset(Pressure).Changes);
    }

    [Fact]
    public void AMovedType_TakesEverySymbolOfIt_AlsoThoseMovedAloneBefore()
    {
        var moved = New().Move(Pressure, Id("acme/box")).MoveType(FunctionTypeId.Parse("dcad/sensor"), Id("dcad/protection"), [Pressure.Id, Hall.Id]);

        Assert.All([Pressure, Hall, Symbol("dcad.iec/later", "dcad/sensor")],
            s => Assert.Equal(new SymbolPlace(Id("dcad/protection"), "mine", ByType: true), moved.Groups.PlaceOf(s)));
        Assert.Equal(1, moved.Changes);
        Assert.Equal("dcad", moved.Reset(Hall).Groups.PlaceOf(Pressure).Source); // the entry is the type's
    }

    [Fact]
    public void WhatALibraryAboveDecides_IsSaid()
    {
        var at = New();

        Assert.Equal("acme", at.PlaceDecidedAbove(Fuse));
        Assert.Equal("acme", at.PlaceDecidedAbove(Fuse, wholeType: true));
        Assert.Null(at.PlaceDecidedAbove(Pressure));
        Assert.Equal("acme", at.NameDecidedAbove(Id("dcad/sensors"), "en"));
        Assert.Null(at.NameDecidedAbove(Id("dcad/sensors"), "vi"));
        Assert.Null(at.ParentDecidedAbove(Id("dcad/sensors")));
        Assert.Equal("acme", at.ParentDecidedAbove(Id("acme/box")));
        Assert.Equal("acme", at.HiddenElsewhere(Hall.Id));
        Assert.Null(at.HiddenElsewhere(Fuse.Id));

        // One symbol placed above does not stop its type from being moved.
        var single = Company with { Functions = ValueDictionary<FunctionTypeId, SymbolGroupId>.Empty, Symbols = ValueDictionary<SymbolRef, SymbolGroupId>.Empty.SetItem(Fuse.Id, Id("acme/box")) };
        Assert.Null(new SymbolArrangement([single, Mine, Base], "mine").PlaceDecidedAbove(Fuse, wholeType: true));
    }

    [Fact]
    public void AGroupIsMade_Renamed_Moved_AndGivenOnlyWhatChanged()
    {
        var made = New().Set(Group("mine/a", "A", "dcad/sensors")).Set(new SymbolGroup { Id = Id("mine/a"), Names = Names("vi", "Á") });

        Assert.Equal(["dcad/sensors", "mine/a"], made.Groups.Path(Id("mine/a")).Select(g => g.Id.Value));
        Assert.Equal(("A", "Á"), (made.Groups.All[Id("mine/a")].NameIn("en"), made.Groups.All[Id("mine/a")].NameIn("vi")));
        Assert.Equal(1, made.Changes);
        Assert.True(made.IsOwn(Id("mine/a")));

        var top = made.Set(new SymbolGroup { Id = Id("dcad/sensors"), Parent = Id("dcad/protection") }).Set(new SymbolGroup { Id = Id("dcad/sensors"), IsTopLevel = true });
        var said = Assert.Single(top.Layer.Groups, g => g.Id == Id("dcad/sensors"));
        Assert.Equal((null, true, 0), (said.Parent, said.IsTopLevel, said.Names.Count));
        Assert.False(top.IsOwn(Id("dcad/sensors")));
    }

    [Fact]
    public void AnOwnGroupRemoved_GivesItsSymbolsBack_AndItsGroupsStandWhereItStood()
    {
        var at = New().Set(Group("mine/a", "A", "dcad/sensors")).Set(Group("mine/b", "B", "mine/a")).Move(Pressure, Id("mine/a"));
        Assert.Equal(1, at.PlacesIn(Id("mine/a")));

        var removed = at.Remove(Id("mine/a"));

        Assert.Equal(Id("dcad/sensors"), removed.Groups.PlaceOf(Pressure).Group);
        Assert.Equal(["dcad/sensors", "mine/b"], removed.Groups.Path(Id("mine/b")).Select(g => g.Id.Value));
        Assert.Empty(removed.Groups.Problems);

        // Of a group another library made only the changes go.
        var renamed = New().Set(new SymbolGroup { Id = Id("dcad/protection"), Names = Names("en", "Fuses") }).Move(Pressure, Id("dcad/protection")).Remove(Id("dcad/protection"));
        Assert.Equal("Protection", renamed.Groups.All[Id("dcad/protection")].NameIn("en"));
        Assert.Equal(Id("dcad/protection"), renamed.Groups.PlaceOf(Pressure).Group);
    }

    [Fact]
    public void HiddenTwice_IsOneEntry_AndShownAgainNone()
    {
        var hidden = New().Hide(Fuse.Id, hidden: true).Hide(Fuse.Id, hidden: true);

        Assert.Equal([Fuse.Id], hidden.Layer.Hidden);
        Assert.Equal("mine", hidden.Groups.HiddenBy(Fuse.Id));
        Assert.Equal("acme", hidden.Groups.HiddenBy(Hall.Id));
        Assert.Equal(0, hidden.Hide(Fuse.Id, hidden: false).Changes);
    }

    [Fact]
    public void Saving_AppliesTheChangesToTheFileAsItIs_SoAnotherPersonsEntriesStay()
    {
        var at = New().Move(Pressure, Id("dcad/protection"));
        var meanwhile = new SymbolGroupLayer { Hidden = [Fuse.Id], Symbols = ValueDictionary<SymbolRef, SymbolGroupId>.Empty.SetItem(Hall.Id, Id("acme/box")) };

        var written = at.Apply(meanwhile);

        Assert.Equal([Fuse.Id], written.Hidden);
        Assert.Equal([Hall.Id, Pressure.Id], written.Symbols.Keys);
        Assert.Equal(1, at.Over([Company, Mine with { Hidden = [Fuse.Id] }, Base])!.Changes);
        Assert.Null(at.Over([Company, Base]));
    }

    private static SymbolGroupId Id(string id) => SymbolGroupId.Parse(id);

    private static SymbolGroup Group(string id, string name, string? parent = null) =>
        new() { Id = Id(id), Names = Names("en", name), Parent = parent is null ? null : Id(parent) };

    private static ValueDictionary<string, string> Names(string language, string name) => ValueDictionary<string, string>.Empty.SetItem(language, name);

    private static ValueDictionary<FunctionTypeId, SymbolGroupId> Places(string function, string group) =>
        ValueDictionary<FunctionTypeId, SymbolGroupId>.Empty.SetItem(FunctionTypeId.Parse(function), Id(group));

    private static LibrarySymbol Symbol(string id, string function) => new() { Id = SymbolRef.Parse(id), Function = FunctionTypeId.Parse(function) };
}
