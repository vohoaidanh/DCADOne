// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Core.Validation;

namespace Dcad.Core.Tests;

/// <summary>ADR 0018: a role resolves to the part's own symbol, else its map onto a library symbol.</summary>
public sealed class SymbolResolverTests
{
    private static readonly SymbolRef CoilRef = SymbolRef.Parse("dcad.iec/relay-coil");

    private static readonly LibrarySymbol Coil = new()
    {
        Id = CoilRef,
        Graphics = [new LinePrimitive(new Point2(0, 0), new Point2(5, 0))],
        Pins = [new("A1", new Point2(0, 0), Direction.Left), new("A2", new Point2(5, 0), Direction.Right)],
        Anchors = [new(SymbolAnchorNames.Tag, new Point2(0, -5))],
    };

    private static readonly PartFunction CoilMap = new()
    {
        Id = "coil",
        Type = FunctionTypes.BlackBox,
        Symbol = CoilRef,
        Points = Dict(("A1", new LocalPinRef("P", "86")), ("A2", new LocalPinRef("P", "85"))),
    };

    private static Part MappedRelay => TestParts.Relay with { Id = PartId.Parse("x/relay"), Functions = [CoilMap] };

    private static InMemoryPartCatalog Catalog => new([MappedRelay], [Coil]);

    [Fact]
    public void Find_TurnsAMapIntoASymbolDefInThePartsPinNames()
    {
        var symbol = SymbolResolver.Find(Fixture.Empty(), Catalog, MappedRelay, "coil");

        Assert.NotNull(symbol);
        Assert.Equal("coil", symbol.Id);
        Assert.Equal(Coil.Graphics, symbol.Graphics);
        Assert.Equal(Coil.Anchors, symbol.Anchors);
        Assert.True(symbol.IsPartial);
        Assert.Equal(new SymbolPinAnchor(new("P", "86"), new Point2(0, 0), Direction.Left), symbol.PinAnchors[0]);
        Assert.Equal(new SymbolPinAnchor(new("P", "85"), new Point2(5, 0), Direction.Right), symbol.PinAnchors[1]);
    }

    [Theory]
    [InlineData("hides a static pin", true)]
    [InlineData("dynamic port", true)]
    [InlineData("every pin", false)]
    public void Find_IsPartialWhenAStaticPinIsNotDrawnOrAPortIsDynamic(string kind, bool partial)
    {
        var staticPort = new PortDef { Id = "P", Kind = PortKind.Blade, Pins = [new PinDef { Id = "1" }, new PinDef { Id = "2" }] };
        var dynamicPort = new PortDef { Id = "D", Kind = PortKind.Blade, IsDynamic = true };
        var (ports, a2) = kind switch
        {
            "hides a static pin" => (new[] { staticPort, dynamicPort }, new LocalPinRef("D", "1")),
            "dynamic port" => (new[] { dynamicPort }, new LocalPinRef("D", "1")),
            _ => (new[] { staticPort }, new LocalPinRef("P", "2")),
        };
        var a1 = kind == "dynamic port" ? new LocalPinRef("D", "2") : new LocalPinRef("P", "1");
        var part = MappedRelay with { ConnectionPoints = ValueList.From(ports), InternalLinks = [], Functions = [CoilMap with { Points = Dict(("A1", a1), ("A2", a2)) }] };

        Assert.Equal(partial, SymbolResolver.Find(Fixture.Empty(), Catalog, part, "coil")!.IsPartial);
    }

    [Fact]
    public void Lookup_FindsTheSameAsTheResolverAndRemembersIt()
    {
        var lookup = new SymbolLookup(Fixture.Empty(), Catalog);

        var first = lookup.Find(MappedRelay, "coil");

        Assert.Equal(SymbolResolver.Find(Fixture.Empty(), Catalog, MappedRelay, "coil"), first);
        Assert.Same(first, lookup.Find(MappedRelay, "coil"));
        Assert.Null(lookup.Find(MappedRelay, "contact"));
    }

    [Fact]
    public void ForInstance_DrawsTheRole_OrLeavesItToTheGenerator()
    {
        var device = new Device { Id = DeviceId.New(), Tag = "K1", Parts = DeviceParts.Only(MappedRelay.Id) };
        var role = new SymbolInstance { Id = SymbolInstanceId.New(), DeviceId = device.Id, Function = "coil" };
        var unknownRole = role with { Function = "nope" };
        var generated = role with { Function = null };
        var document = Fixture.Empty();

        Assert.NotNull(SymbolResolver.ForInstance(document, Catalog, MappedRelay, role));
        Assert.Null(SymbolResolver.ForInstance(document, Catalog, MappedRelay, unknownRole));
        Assert.Null(SymbolResolver.ForInstance(document, Catalog, MappedRelay, generated));
    }

    [Fact]
    public void ShownPins_AreTheRolesPins_ElseTheSubset_ElseEveryPin()
    {
        var device = new Device { Id = DeviceId.New(), Tag = "K1", Parts = DeviceParts.Only(MappedRelay.Id) };
        var role = new SymbolInstance { Id = SymbolInstanceId.New(), DeviceId = device.Id, Function = "coil" };
        var document = Fixture.Empty();
        LocalPinRef p85 = new("P", "85"), p86 = new("P", "86"), p30 = new("P", "30");

        Assert.Equal([p86, p85], SymbolResolver.ShownPins(document, Catalog, MappedRelay, device, role));
        Assert.Equal([p85], SymbolResolver.ShownPins(document, Catalog, MappedRelay, device, role with { PinSubset = [p85, p30] }));
        Assert.Equal([p30], SymbolResolver.ShownPins(document, Catalog, MappedRelay, device, role with { Function = null, PinSubset = [p30] }));
        // A role that does not resolve is drawn by the generator, like no role: every pin.
        Assert.Equal(5, SymbolResolver.ShownPins(document, Catalog, MappedRelay, device, role with { Function = "nope" }).Count);
    }

    [Fact]
    public void Find_PrefersTheProjectsCopyOfASymbol()
    {
        var edited = Coil with { Graphics = [] };
        var document = Fixture.Empty() with { LocalSymbols = Dict((CoilRef, edited)) };

        Assert.Empty(SymbolResolver.Find(document, Catalog, MappedRelay, "coil")!.Graphics);
    }

    [Fact]
    public void Find_IsNullForAnUnknownRoleOrSymbolOrAnIncompleteMap()
    {
        var document = Fixture.Empty();
        Assert.Null(SymbolResolver.Find(document, Catalog, MappedRelay, "contact"));
        Assert.Null(SymbolResolver.Find(document, InMemoryPartCatalog.Empty, MappedRelay, "coil"));

        var incomplete = MappedRelay with { Functions = [CoilMap with { Points = Dict(("A1", new LocalPinRef("P", "86"))) }] };
        Assert.Null(SymbolResolver.Find(document, Catalog, incomplete, "coil"));
    }

    [Fact]
    public void Roles_ListsMappedRolesOnceAndSkipsWhatCannotBeDrawn()
    {
        var part = MappedRelay with
        {
            Functions = [CoilMap, CoilMap with { Id = "extra" }, CoilMap with { Id = "extra" }, CoilMap with { Id = "lost", Symbol = SymbolRef.Parse("x/lost") }],
        };

        Assert.Equal(["coil", "extra"], SymbolResolver.Roles(Fixture.Empty(), Catalog, part));
    }

    [Fact]
    public void AddingADevice_EmbedsThePartAndTheSymbolsItUses()
    {
        var store = new DocumentStore(Fixture.Empty(), new CommandContext(Catalog));
        var device = new Device { Id = DeviceId.New(), Tag = "K1", Parts = DeviceParts.Only(MappedRelay.Id) };

        Assert.True(store.Execute(new AddDevice(device)).Succeeded);

        Assert.True(store.Current.LocalParts.ContainsKey(MappedRelay.Id));
        Assert.Equal(Coil, store.Current.LocalSymbols[CoilRef]);
    }

    [Fact]
    public void Embed_NeverReplacesAProjectCopy()
    {
        var edited = Coil with { Description = "ours" };
        var document = Fixture.Empty() with
        {
            LocalParts = Dict((MappedRelay.Id, MappedRelay)),
            LocalSymbols = Dict((CoilRef, edited)),
        };

        Assert.Same(document, UsedParts.Embed(document, Catalog));
    }

    [Theory]
    [InlineData("unknown symbol", "PART_FUNCTION_SYMBOL_MISSING")]
    [InlineData("missing pin", "PART_FUNCTION_POINT_MISSING")]
    [InlineData("extra pin", "PART_FUNCTION_POINT_UNKNOWN")]
    public void Validator_RejectsABadMap(string kind, string code)
    {
        var map = kind switch
        {
            "unknown symbol" => CoilMap with { Symbol = SymbolRef.Parse("x/lost") },
            "missing pin" => CoilMap with { Points = Dict(("A1", new LocalPinRef("P", "86"))) },
            _ => CoilMap with { Points = CoilMap.Points.Add("A3", new LocalPinRef("P", "30")) },
        };
        var part = MappedRelay with { Functions = [map] };
        var document = Fixture.Empty() with { LocalParts = Dict((part.Id, part)) };

        Assert.Contains(DocumentValidator.Validate(document, Catalog), e => e.Code == code);
    }

    [Fact]
    public void Validator_AcceptsAGoodMapAndAPlacedRole()
    {
        var part = MappedRelay;
        var device = DeviceParts.WithMain(ProjectDocument.Create("t", DateTimeOffset.UnixEpoch), InMemoryPartCatalog.Empty, new Device { Id = DeviceId.New(), Tag = "K1" }, part);
        var sheetId = SheetId.New();
        var symbol = new SymbolInstance { Id = SymbolInstanceId.New(), DeviceId = device.Id, Function = "coil", Position = new Point2(0, 0) };
        var document = Fixture.Empty() with
        {
            LocalParts = Dict((part.Id, part)),
            LocalSymbols = Dict((CoilRef, Coil)),
            Devices = Dict((device.Id, device)),
            Sheets = Dict((sheetId, new Sheet
            {
                Id = sheetId,
                Number = 1,
                PlotFrameId = PlotFrameDefaults.A3LandscapeId,
                Symbols = Dict((symbol.Id, symbol)),
            })),
        };

        var errors = DocumentValidator.Validate(document, InMemoryPartCatalog.Empty)
            .Where(e => e.Code.StartsWith("PART_SYMBOL", StringComparison.Ordinal) || e.Code.StartsWith("SYMBOL_", StringComparison.Ordinal));
        Assert.Empty(errors);
    }

    [Theory]
    [InlineData("twice", "PART_FUNCTION_PIN_TWICE")]
    [InlineData("unknown", "PART_FUNCTION_PIN_MISSING")]
    [InlineData("role", "PART_FUNCTION_DUPLICATE")]
    public void PartValidator_ChecksMapsAgainstThePart(string kind, string code)
    {
        var part = kind switch
        {
            "twice" => MappedRelay with { Functions = [CoilMap with { Points = Dict(("A1", new LocalPinRef("P", "86")), ("A2", new LocalPinRef("P", "86"))) }] },
            "unknown" => MappedRelay with { Functions = [CoilMap with { Points = Dict(("A1", new LocalPinRef("P", "nope"))) }] },
            _ => MappedRelay with { Functions = [CoilMap, CoilMap] },
        };

        Assert.Contains(PartValidator.Validate(part).Errors, e => e.Code == code);
    }

    [Theory]
    [InlineData("pin", "SYMBOL_PIN_DUPLICATE")]
    [InlineData("anchor", "SYMBOL_ANCHOR_DUPLICATE")]
    [InlineData("empty", "SYMBOL_PIN_ID_EMPTY")]
    [InlineData("id", "SYMBOL_ID_EMPTY")]
    [InlineData("all optional", "SYMBOL_ALL_PINS_OPTIONAL")]
    [InlineData("graphic pin", "SYMBOL_PRIMITIVE_PIN_UNKNOWN")]
    public void SymbolValidator_ChecksTheSymbol(string kind, string code)
    {
        var symbol = kind switch
        {
            "pin" => Coil with { Pins = [Coil.Pins[0], Coil.Pins[0]] },
            "anchor" => Coil with { Anchors = [Coil.Anchors[0], Coil.Anchors[0]] },
            "empty" => Coil with { Pins = [Coil.Pins[0] with { Id = string.Empty }] },
            "all optional" => Coil with { Pins = ValueList.From(Coil.Pins.Select(p => p with { Optional = true })) },
            "graphic pin" => Coil with { Graphics = [new LinePrimitive(Point2.Origin, new Point2(1, 0)) { Pin = "A9" }] },
            _ => Coil with { Id = default },
        };

        Assert.Contains(SymbolValidator.Validate(symbol), e => e.Code == code);
    }

    [Fact]
    public void AnOptionalPinTheMapLeavesOut_IsNotDrawn_NorItsGraphics()
    {
        // ADR 0020 §6, MD-12: the alternator's W is optional; a part without W draws no W stub. Pins never move.
        var stubA2 = new LinePrimitive(new Point2(5, 0), new Point2(7.5, 0)) { Pin = "A2" };
        var body = new RectanglePrimitive(Point2.Origin, new Point2(5, 5));
        var symbol = Coil with
        {
            Graphics = [body, stubA2],
            Pins = [Coil.Pins[0], Coil.Pins[1] with { Optional = true }],
        };
        var part = MappedRelay with { Functions = [CoilMap with { Points = Dict(("A1", new LocalPinRef("P", "86"))) }] };
        var document = Fixture.Empty() with { LocalSymbols = Dict((CoilRef, symbol)) };

        var drawn = SymbolResolver.Find(document, Catalog, part, "coil")!;

        Assert.Equal([new LocalPinRef("P", "86")], drawn.PinAnchors.Select(a => a.Pin));
        Assert.Equal(Coil.Pins[0].Position, drawn.PinAnchors[0].Position);
        Assert.Equal([body], drawn.Graphics);
        Assert.Empty(SymbolValidator.CheckFunctions(part, s => s == CoilRef ? symbol : null));

        var full = SymbolResolver.Find(document, Catalog, MappedRelay, "coil")!;
        Assert.Equal([body, stubA2], full.Graphics);
    }

    [Fact]
    public void ARequiredPinTheMapLeavesOut_StillCannotBeDrawn()
    {
        var part = MappedRelay with { Functions = [CoilMap with { Points = Dict(("A1", new LocalPinRef("P", "86"))) }] };

        Assert.Null(SymbolResolver.Find(Fixture.Empty(), Catalog, part, "coil"));
        Assert.Contains(SymbolValidator.CheckFunctions(part, s => s == CoilRef ? Coil : null), e => e.Code == "PART_FUNCTION_POINT_MISSING");
    }

    private static ValueDictionary<TKey, TValue> Dict<TKey, TValue>(params (TKey Key, TValue Value)[] items)
        where TKey : notnull =>
        ValueDictionary.Create(items.Select(i => new KeyValuePair<TKey, TValue>(i.Key, i.Value)));
}
