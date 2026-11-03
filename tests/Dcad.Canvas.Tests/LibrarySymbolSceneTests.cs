// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas.Rendering;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Library;
using Dcad.Core.Model;

namespace Dcad.Canvas.Tests;

/// <summary>ADR 0018: the scene draws a role through its map, with the part's own pin names.</summary>
public sealed class LibrarySymbolSceneTests
{
    private static readonly LocalPinRef PinOne = new("P", "1");
    private static readonly SymbolRef Lamp = SymbolRef.Parse("dcad.iec/lamp");

    private static readonly LibrarySymbol Library = new()
    {
        Id = Lamp,
        Graphics = [new CirclePrimitive(new Point2(0, 0), 4)],
        Pins = [new("A", new Point2(-5, 0), Direction.Left)],
    };

    private static readonly Part MappedPart = new()
    {
        Id = PartId.Parse("x/lamp"),
        Manufacturer = "X",
        Mpn = "lamp",
        Category = PartCategory.Lamp,
        Ports = [new PortDef { Id = "P", Kind = PortKind.Blade, Pins = [new PinDef { Id = "1" }, new PinDef { Id = "2" }] }],
        SymbolMaps =
        [
            new SymbolMap
            {
                Role = "body",
                Symbol = Lamp,
                PinMap = ValueDictionary.Create([new KeyValuePair<string, LocalPinRef>("A", PinOne)]),
            },
        ],
    };

    private static (ProjectDocument Document, Sheet Sheet) Document(string? role)
    {
        var device = new Device { Id = DeviceId.New(), Tag = "E1", PartId = MappedPart.Id };
        var symbol = new SymbolInstance { Id = SymbolInstanceId.New(), DeviceId = device.Id, SymbolId = role, Position = new Point2(100, 100) };
        var sheet = new Sheet
        {
            Id = SheetId.New(),
            Number = 1,
            TemplateId = SheetTemplateDefaults.A3LandscapeId,
            Symbols = ValueDictionary.FromValues([symbol], s => s.Id),
        };
        var document = ProjectDocument.Create("t", DateTimeOffset.UnixEpoch) with
        {
            Devices = ValueDictionary.FromValues([device], d => d.Id),
            Sheets = ValueDictionary.FromValues([sheet], s => s.Id),
        };
        return (document, sheet);
    }

    private static SymbolDef DrawnSymbol(Scene scene) => scene.Items.OfType<SymbolRefRenderItem>().Single().Symbol;

    [Fact]
    public void Build_DrawsAMappedRoleWithThePartsPins()
    {
        var (document, sheet) = Document("body");
        var scene = SceneBuilder.Build(sheet, document, new InMemoryPartCatalog([MappedPart], [Library]));

        var symbol = DrawnSymbol(scene);
        Assert.Equal(Library.Graphics, symbol.Graphics);
        Assert.Equal(PinOne, Assert.Single(symbol.PinAnchors).Pin);
        Assert.Equal(PinOne, Assert.Single(scene.Items.OfType<PinMarkerRenderItem>()).Pin);
    }

    [Fact]
    public void Build_FallsBackToTheGeneratorWhenTheLibrarySymbolIsMissing()
    {
        var (document, sheet) = Document("body");
        var scene = SceneBuilder.Build(sheet, document, new InMemoryPartCatalog([MappedPart]));

        Assert.Equal(2, DrawnSymbol(scene).PinAnchors.Count);
    }

    [Fact]
    public void BuildIncremental_RebuildsWhenAProjectSymbolChanges()
    {
        var (before, sheet) = Document("body");
        before = before with { LocalSymbols = ValueDictionary.FromValues([Library], s => s.Id) };
        var catalog = new InMemoryPartCatalog([MappedPart]);
        var previous = new Dictionary<SheetId, Scene> { [sheet.Id] = SceneBuilder.Build(sheet, before, catalog) };

        var edited = Library with { Graphics = [new CirclePrimitive(new Point2(0, 0), 9)] };
        var after = before with { LocalSymbols = ValueDictionary.FromValues([edited], s => s.Id) };
        var result = SceneBuilder.BuildIncremental(after, ChangeSet.Compute(before, after), previous, catalog);

        Assert.Equal(edited.Graphics, DrawnSymbol(result[sheet.Id]).Graphics);
    }

    [Fact]
    public void BuildIncremental_RebuildsWhenACategoryDefaultSymbolGoes()
    {
        var plain = MappedPart with { SymbolMaps = [] };
        var twoPins = Library with { Pins = [new("A", new Point2(-5, 0), Direction.Left), new("B", new Point2(5, 0), Direction.Right)] };
        var (before, sheet) = Document("body");
        var defaults = ValueDictionary.Create([new KeyValuePair<PartCategory, ValueList<DefaultSymbol>>(PartCategory.Lamp, [new DefaultSymbol("body", Lamp)])]);
        before = before with
        {
            Settings = before.Settings with { Drawing = new DrawingSettings { DefaultSymbols = defaults } },
            LocalSymbols = ValueDictionary.FromValues([twoPins], s => s.Id),
            LocalParts = ValueDictionary.FromValues([plain], p => p.Id),
        };
        var catalog = new InMemoryPartCatalog([plain]);
        var previous = new Dictionary<SheetId, Scene> { [sheet.Id] = SceneBuilder.Build(sheet, before, catalog) };
        Assert.Equal(twoPins.Graphics, DrawnSymbol(previous[sheet.Id]).Graphics);

        var after = before with { LocalSymbols = ValueDictionary<SymbolRef, LibrarySymbol>.Empty };
        var result = SceneBuilder.BuildIncremental(after, ChangeSet.Compute(before, after), previous, catalog);

        Assert.NotEqual(twoPins.Graphics, DrawnSymbol(result[sheet.Id]).Graphics);
    }

    [Fact]
    public void BuildIncremental_ReusesASheetThatDoesNotDrawTheChangedSymbol()
    {
        var (before, sheet) = Document("body");
        var other = new Sheet { Id = SheetId.New(), Number = 2, TemplateId = SheetTemplateDefaults.A3LandscapeId };
        before = before with
        {
            Sheets = ValueDictionary.FromValues([sheet, other], s => s.Id),
            LocalSymbols = ValueDictionary.FromValues([Library], s => s.Id),
        };
        var catalog = new InMemoryPartCatalog([MappedPart]);
        var previous = new Dictionary<SheetId, Scene>
        {
            [sheet.Id] = SceneBuilder.Build(sheet, before, catalog),
            [other.Id] = SceneBuilder.Build(other, before, catalog),
        };

        var edited = Library with { Graphics = [new CirclePrimitive(new Point2(0, 0), 9)] };
        var after = before with { LocalSymbols = ValueDictionary.FromValues([edited], s => s.Id) };
        var result = SceneBuilder.BuildIncremental(after, ChangeSet.Compute(before, after), previous, catalog);

        Assert.Same(previous[other.Id], result[other.Id]);
        Assert.NotSame(previous[sheet.Id], result[sheet.Id]);
    }
}
