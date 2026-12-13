// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Core.Validation;
using static Dcad.Core.Tests.Fixture;

namespace Dcad.Core.Tests;

/// <summary>
/// ADR 0023 §2, §3 (step P6 c4): a placed symbol may name the symbol it draws its function with (one of the function's
/// block), as when a hall sensor is drawn first - the block's first symbol is only the default.
/// </summary>
public sealed class SymbolChoiceTests
{
    private static readonly FunctionDefinition Sensor = new() { Id = FunctionTypeId.Parse("dcad/sensor-3wire"), Points = ["1", "2", "3"] };

    private static readonly FunctionDefinition Lamp = new() { Id = FunctionTypeId.Parse("dcad/lamp"), Points = ["1", "2"] };

    private static readonly LibrarySymbol Plain = Symbol("dcad.iec/sensor-3wire", Sensor, 10);

    private static readonly LibrarySymbol Hall = Symbol("dcad.iec/hall-sensor", Sensor, 20);

    private static readonly LibrarySymbol LampSymbol = Symbol("dcad.iec/lamp", Lamp, 10, "1", "2");

    private static readonly FunctionDefinition NoContact = new()
    {
        Id = FunctionTypeId.Parse("dcad/contact-no"),
        Points = ["13", "14"],
        Links = [new FunctionLink("13", "14", InternalLinkKind.ContactNO)],
    };

    private static readonly FunctionDefinition Changeover = new()
    {
        Id = FunctionTypeId.Parse("dcad/contact-co"),
        Points = ["11", "12", "14"],
        Links = [new FunctionLink("11", "14", InternalLinkKind.ContactNO), new FunctionLink("11", "12", InternalLinkKind.ContactNC)],
    };

    private static readonly LibrarySymbol NoSymbol = Symbol("dcad.iec/contact-no", NoContact, 10, "13", "14");

    private static readonly LibrarySymbol CoSymbol = Symbol("dcad.iec/contact-co", Changeover, 10, "11", "12", "14");

    // A relay of one changeover contact, drawn by its block's symbol.
    private static readonly Part Relay = new()
    {
        Id = PartId.Parse("test/relay-1co"),
        Manufacturer = "Test",
        Mpn = "relay-1co",
        Group = ProductGroupId.Relay,
        ConnectionPoints = [new PortDef { Id = "P", Pins = [new PinDef { Id = "11" }, new PinDef { Id = "12" }, new PinDef { Id = "14" }] }],
        Functions =
        [
            new PartFunction
            {
                Id = "k",
                Type = Changeover.Id,
                Points = Dcad.Core.Collections.ValueDictionary.Create(new[] { "11", "12", "14" }.Select(p => new KeyValuePair<string, LocalPinRef>(p, new("P", p)))),
            },
        ],
    };

    private static readonly InMemoryPartCatalog Catalog = new([Relay], [Plain, Hall, LampSymbol, NoSymbol, CoSymbol], functionTypes: [Sensor, Lamp, NoContact, Changeover]);

    private static LibrarySymbol Symbol(string id, FunctionDefinition block, double width, params string[] pins) => new()
    {
        Id = SymbolRef.Parse(id),
        Function = block.Id,
        Pins = [.. (pins.Length > 0 ? pins : ["1", "2", "3"]).Select((p, i) => new LibrarySymbolPin(p, new Point2(width * i, 0), Direction.Down))],
    };

    private static (ProjectDocument Document, SymbolInstance Instance) Drawn(LibrarySymbol chosen)
    {
        var document = Empty().Run(new AddDevice(new Device { Id = D(1), Tag = "B1" }), Catalog).Run(new AddSheet(NewSheet(1, 1)), Catalog);
        var (id, function) = SymbolFirst.Function(document, Catalog, document.Devices[D(1)], chosen);
        var instance = new SymbolInstance { Id = Sym(1), DeviceId = D(1), Function = id, Symbol = chosen.Id };
        return (document.Run(new PlaceFunction(S(1), instance, function), Catalog), instance);
    }

    [Fact]
    public void APlacedSymbol_DrawsWithTheSymbolItChose_NotTheBlocksFirst()
    {
        var (document, instance) = Drawn(Hall);
        DeviceParts.TryBody(document, Catalog, document.Devices[D(1)], out var body);

        var drawing = SymbolResolver.ForInstance(document, Catalog, body!, instance);

        Assert.Equal(new Point2(40, 0), drawing!.PinAnchors[2].Position);
        Assert.Equal(new Point2(20, 0), SymbolResolver.ForInstance(document, Catalog, body!, instance with { Symbol = Plain.Id })!.PinAnchors[2].Position);
        Assert.Equal(instance.Function, SymbolResolver.DrawnRole(document, Catalog, body!, instance));
        Assert.Equal(instance.Function, new SymbolLookup(document, Catalog).DrawnRole(body!, instance));
    }

    [Fact]
    public void AChosenSymbolThatIsGone_FallsBackToTheBlocksSymbol_NotTheBox()
    {
        // P7: a function draws with the placed symbol's choice, else its part function's symbol, else its block's first.
        var (document, instance) = Drawn(Hall);
        document = document with { LocalSymbols = document.LocalSymbols.Remove(Hall.Id) };
        var catalog = new InMemoryPartCatalog([Relay], [Plain, LampSymbol, NoSymbol, CoSymbol], functionTypes: [Sensor, Lamp, NoContact, Changeover]);
        DeviceParts.TryBody(document, catalog, document.Devices[D(1)], out var body);

        var drawing = SymbolResolver.ForInstance(document, catalog, body!, instance);

        Assert.NotNull(drawing);
        Assert.Equal(new Point2(20, 0), drawing.PinAnchors[2].Position);
    }

    [Fact]
    public void TheChosenSymbol_IsEmbeddedIntoTheProject()
    {
        var (document, _) = Drawn(Hall);

        Assert.True(document.LocalSymbols.ContainsKey(Hall.Id));
    }

    [Fact]
    public void ASymbolOfAnotherBlock_IsRejected()
    {
        var (document, instance) = Drawn(Plain);
        var sheet = document.Sheets[S(1)];
        var wrong = document with { Sheets = document.Sheets.SetItem(S(1), sheet with { Symbols = sheet.Symbols.SetItem(Sym(1), instance with { Symbol = LampSymbol.Id }) }) };

        Assert.Contains(DocumentValidator.Validate(wrong, Catalog), e => e.Code == "SYMBOL_TYPE_MISMATCH");
        Assert.DoesNotContain(DocumentValidator.Validate(document, Catalog), e => e.Code == "SYMBOL_TYPE_MISMATCH");
    }

    [Fact]
    public void AChosenSymbol_OfAnotherBlock_IsDropped_WhenItsSymbolJoinsAFunctionOfThatBlock()
    {
        // An NO contact drawn first, with its symbol chosen, joins a relay's changeover: the changeover draws itself.
        var (document, instance) = Drawn(NoSymbol);
        document = document.Run(new AddDevice(new Device { Id = D(2), Tag = "K1", Parts = DeviceParts.Only(Relay.Id) }), Catalog);
        var pins = Dcad.Core.Collections.ValueDictionary.Create(new[]
        {
            new KeyValuePair<LocalPinRef, LocalPinRef>(new("P", "13"), new("P", "11")),
            new KeyValuePair<LocalPinRef, LocalPinRef>(new("P", "14"), new("P", "14")),
        });

        document = document.Run(new JoinSymbolToDevice(S(1), instance.Id, D(2), "k", pins), Catalog);

        var joined = document.Sheets[S(1)].Symbols[instance.Id];
        Assert.Equal(D(2), joined.DeviceId);
        Assert.Null(joined.Symbol);
        Assert.DoesNotContain(DocumentValidator.Validate(document, Catalog), e => e.Code == "SYMBOL_TYPE_MISMATCH");
    }
}
