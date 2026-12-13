// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Modules.Library.Parts;
using Dcad.Modules.Library.Parts.Table;

namespace Dcad.Modules.Library.Tests;

/// <summary>P9: the Parts page - a group's parts as a table, edited in place and saved to their library; new parts by group.</summary>
public sealed class PartsPageTests
{
    private static readonly ProductGroup Relays = new()
    {
        Id = ProductGroupId.Relay,
        Kind = PartKind.Device,
        Properties = ["coilResistance"],
        Functions = [Samples.Blocks[0].Id, Samples.Blocks[1].Id],
    };

    private static readonly AttributeDef[] Definitions =
    [
        new("coilVoltage", AttributeKind.Number) { Quantity = "voltage" },
        new("coilResistance", AttributeKind.Number) { Quantity = "resistance" },
    ];

    private static (PartsPageViewModel Page, FakeLibraryService Library) Page()
    {
        var library = Samples.Service();
        library.Catalog = new InMemoryPartCatalog(library.Catalog.Parts, attributeDefs: Definitions, functionTypes: Samples.Blocks, productGroups: [Relays]);
        library.AttributeDefs = Definitions;
        return (new PartsPageViewModel(new TestHost(library), "en"), library);
    }

    private static PartGroupNode Node(PartsPageViewModel page, ProductGroupId id) =>
        Flatten(page.Groups).Single(n => n.Id == id);

    private static IEnumerable<PartGroupNode> Flatten(IEnumerable<PartGroupNode> nodes) => nodes.SelectMany(n => Flatten(n.Children).Prepend(n));

    [Fact]
    public void TheTree_ListsEveryGroup_AndAGroupShowsItsPartsWithItsFieldsAsColumns()
    {
        var (page, _) = Page();

        page.SelectedGroup = Node(page, ProductGroupId.Relay);

        Assert.Equal(4, page.Groups[0].Count);
        Assert.Equal(["acme/relay-xyz"], page.Rows.Select(r => r.Part.Id.Value));
        Assert.Contains("coilVoltage", page.Columns.Select(c => c.Key));
        Assert.Contains("coilResistance", page.Columns.Select(c => c.Key));
    }

    [Fact]
    public void ACellOfAPartInAReadOnlyLibrary_IsNotSaved_AndOneInTheUsersOwnIs()
    {
        var (page, library) = Page();
        page.SelectedGroup = Node(page, ProductGroupId.Motor);
        var horn = page.Rows.Single();
        var description = page.Columns.ToList().FindIndex(c => c.Key == PartColumns.Description);

        horn.Cells[description].Text = "Twin horn 12 V";
        page.SelectedGroup = Node(page, ProductGroupId.Relay);
        page.Rows.Single().Cells[description].Text = "Changed";

        var saved = Assert.Single(library.SavedParts);
        Assert.Equal(("user.local", "Twin horn 12 V"), (saved.Source, saved.Part.Description));
        Assert.True(page.MessageIsError);
        Assert.Equal("Mini relay 12 V", page.Rows.Single().Cells[description].Text);
    }

    [Fact]
    public void NewPart_IsMadeInTheChosenGroupWithItsFunctions_AndSavedToTheUsersLibrary()
    {
        var (page, library) = Page();
        page.SelectedGroup = Node(page, ProductGroupId.Relay);

        page.StartNewCommand.Execute(null);
        page.NewMaker = "Hella";
        page.NewNumber = "4RA 007";
        page.CreateCommand.Execute(null);

        var (source, part) = Assert.Single(library.SavedParts);
        Assert.Equal("user.local", source);
        Assert.Equal("hella/4ra-007", part.Id.Value);
        Assert.Equal(ProductGroupId.Relay, part.Group);
        Assert.Equal(2, PartFunctions.Of(part, library.Catalog).Count);
        Assert.False(page.IsCreating);
    }

    [Fact]
    public void TheDetail_HasATabPerSection_AndAFieldWritesThePart()
    {
        var (page, library) = Page();
        page.SelectedGroup = Node(page, ProductGroupId.Motor);
        page.SelectedRow = page.Rows.Single();

        Assert.Contains(page.Tabs, t => t.Id == "general");
        Assert.Contains(page.Tabs, t => t.Id == "functions");
        Assert.DoesNotContain(page.Tabs, t => t.Id == "harness");
        var pins = page.Tabs.Single(t => t.Id == "functions").Fields[0];
        Assert.Equal("1, 2", pins.Text);

        pins.Text = "1, 2, 3";

        Assert.Equal(3, PartShape.Pins(Assert.Single(library.SavedParts).Part).Count);
    }

    [Fact]
    public void AnImport_IsPreviewedFirst_AndSavesOnlyWhenAccepted()
    {
        var (page, library) = Page();

        page.PreviewImport("id,description\nuser/horn,Horn pair\n");

        Assert.Empty(library.SavedParts);
        Assert.Equal(PartImportKind.Changed, Assert.Single(page.ImportRows).Kind);
        page.AcceptImportCommand.Execute(null);
        Assert.Equal("Horn pair", Assert.Single(library.SavedParts).Part.Description);
        Assert.False(page.HasImport);
    }
}
