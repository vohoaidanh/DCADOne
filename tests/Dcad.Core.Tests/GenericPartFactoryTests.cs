// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Commands.Parts;
using Dcad.Core.Library;
using Dcad.Core.Model;

namespace Dcad.Core.Tests;

public sealed class GenericPartFactoryTests
{
    private static LibrarySymbol FakeSymbol(string name, string description, params string[] pins) =>
        new()
        {
            Id = SymbolRef.Parse($"dcad.iec/{name}"),
            Description = description,
            Pins = [.. pins.Select(p => new LibrarySymbolPin(p, Point2.Origin, Direction.Left))],
            Revision = 1,
        };

    [Fact]
    public void InferCategory_CategorizesSymbolsCorrectly()
    {
        Assert.Equal(PartCategory.Fuse, GenericPartFactory.InferCategory(SymbolRef.Parse("dcad.iec/fuse")));
        Assert.Equal(PartCategory.Fuse, GenericPartFactory.InferCategory(SymbolRef.Parse("dcad.iec/fusible-link")));
        Assert.Equal(PartCategory.Relay, GenericPartFactory.InferCategory(SymbolRef.Parse("dcad.iec/relay-coil")));
        Assert.Equal(PartCategory.Relay, GenericPartFactory.InferCategory(SymbolRef.Parse("dcad.iec/contact-no")));
        Assert.Equal(PartCategory.Switch, GenericPartFactory.InferCategory(SymbolRef.Parse("dcad.iec/emergency-stop")));
        Assert.Equal(PartCategory.Switch, GenericPartFactory.InferCategory(SymbolRef.Parse("dcad.iec/push-button")));
        Assert.Equal(PartCategory.Lamp, GenericPartFactory.InferCategory(SymbolRef.Parse("dcad.iec/lamp")));
        Assert.Equal(PartCategory.Motor, GenericPartFactory.InferCategory(SymbolRef.Parse("dcad.iec/motor")));
        Assert.Equal(PartCategory.Sensor, GenericPartFactory.InferCategory(SymbolRef.Parse("dcad.iec/sensor-temperature")));
        Assert.Equal(PartCategory.Battery, GenericPartFactory.InferCategory(SymbolRef.Parse("dcad.iec/battery")));
        Assert.Equal(PartCategory.Actuator, GenericPartFactory.InferCategory(SymbolRef.Parse("dcad.iec/solenoid")));
        Assert.Equal(PartCategory.GroundPoint, GenericPartFactory.InferCategory(SymbolRef.Parse("dcad.iec/ground-chassis")));
        Assert.Equal(PartCategory.Terminal, GenericPartFactory.InferCategory(SymbolRef.Parse("dcad.iec/terminal")));
        Assert.Equal(PartCategory.Generic, GenericPartFactory.InferCategory(SymbolRef.Parse("dcad.iec/resistor")));
        Assert.Equal(PartCategory.Generic, GenericPartFactory.InferCategory(SymbolRef.Parse("dcad.iec/alternator")));
    }

    [Fact]
    public void SanitizeSlug_NormalizesRatings()
    {
        Assert.Equal("20a", GenericPartFactory.SanitizeSlug("20A"));
        Assert.Equal("20a", GenericPartFactory.SanitizeSlug("20 A"));
        Assert.Equal("4.7k", GenericPartFactory.SanitizeSlug("4.7k"));
        Assert.Equal("100r", GenericPartFactory.SanitizeSlug("100Ω"));
        Assert.Equal("10uf", GenericPartFactory.SanitizeSlug("10µF"));
    }

    [Fact]
    public void CreateForSymbol_WithoutRating_ProducesCompleteValidPart()
    {
        var symbol = FakeSymbol("fuse", "Fuse", "1", "2");
        var part = GenericPartFactory.CreateForSymbol(symbol);

        Assert.Equal(PartId.Parse("generic/fuse"), part.Id);
        Assert.Equal(PartCategory.Fuse, part.Category);
        Assert.Equal("Generic Fuse", part.Description);
        Assert.Single(part.Ports);
        Assert.Equal(2, part.Ports[0].Pins.Count);
        Assert.Single(part.SymbolMaps);
        Assert.Equal(symbol.Id, part.SymbolMaps[0].Symbol);

        var report = PartValidator.Validate(part);
        Assert.Empty(report.Errors);
        Assert.Equal(Completeness.Complete, report.Completeness);
    }

    [Fact]
    public void CreateForSymbol_WithRating_ProducesParameterizedPart()
    {
        var symbol = FakeSymbol("fuse", "Fuse", "1", "2");
        var part = GenericPartFactory.CreateForSymbol(symbol, "20A");

        Assert.Equal(PartId.Parse("generic/fuse-20a"), part.Id);
        Assert.Equal("20A", part.Attributes["rating"]);
        Assert.Equal("20", part.Attributes["ratingA"]);
        Assert.Equal("Fuse (20A)", part.Description);

        var report = PartValidator.Validate(part);
        Assert.Empty(report.Errors);
        Assert.Equal(Completeness.Complete, report.Completeness);
    }

    [Fact]
    public void AddLocalPart_AddsToDocumentLocalParts()
    {
        var symbol = FakeSymbol("fuse", "Fuse", "1", "2");
        var part = GenericPartFactory.CreateForSymbol(symbol, "30A");
        var doc = ProjectDocument.Create("test", DateTimeOffset.UtcNow);
        var catalog = new InMemoryPartCatalog([], [symbol]);
        var store = new Commands.DocumentStore(doc, new Commands.CommandContext(catalog));

        var result = store.Execute(new AddLocalPart(part));
        Assert.True(result.Succeeded);
        Assert.True(store.Current.LocalParts.TryGetValue(part.Id, out var saved));
        Assert.Equal("Fuse (30A)", saved.Description);

        Assert.True(store.Undo());
        Assert.False(store.Current.LocalParts.ContainsKey(part.Id));

        Assert.True(store.Redo());
        Assert.True(store.Current.LocalParts.ContainsKey(part.Id));
    }
}

