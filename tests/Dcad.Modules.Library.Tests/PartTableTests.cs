// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Modules.Library.Parts.Table;

namespace Dcad.Modules.Library.Tests;

/// <summary>P9: the Parts table - columns by product group, edits of many rows at once, import / export.</summary>
public sealed class PartTableTests
{
    private static readonly FunctionDefinition Coil = new() { Id = FunctionTypeId.Parse("dcad/coil"), Points = ["A1", "A2"], Properties = ["coilVoltage"] };

    private static readonly FunctionDefinition Contact = new() { Id = FunctionTypeId.Parse("dcad/contact-co"), Points = ["11", "12", "14"] };

    private static readonly ProductGroup Relays = new()
    {
        Id = ProductGroupId.Relay,
        Kind = PartKind.Device,
        Properties = ["coilResistance"],
        Functions = [Coil.Id, Contact.Id],
    };

    private static readonly AttributeDef[] Definitions =
    [
        new("coilVoltage", AttributeKind.Number) { Quantity = "voltage" },
        new("coilResistance", AttributeKind.Number) { Quantity = "resistance" },
    ];

    private static readonly InMemoryPartCatalog Catalog = new([], attributeDefs: Definitions, functionTypes: [Coil, Contact], productGroups: [Relays]);

    private static Part Relay(string number) => ProductGroups.NewPart(Catalog, Relays.Id, PartId.Parse("acme/" + number.ToLowerInvariant()), "Acme", number);

    private static IReadOnlyList<PartColumn> Columns => PartColumns.For(Catalog, Definitions, Relays.Id);

    private static PartColumn Column(string key) => Columns.Single(c => c.Key == key);

    [Fact]
    public void AGroupsTable_HasThePartsOwnColumns_ThenItsFieldsAndItsBlocksFields()
    {
        Assert.Equal(
            ["id", "group", "maker", "partNumber", "description", "tagPrefix", "coilResistance", "coilVoltage"],
            Columns.Select(c => c.Key));
        Assert.True(Column("id").IsReadOnly);
        Assert.True(Column("coilVoltage").IsField);
    }

    [Fact]
    public void ACell_TakesAValueInAnyUnitOfItsQuantity_AndAWrongValueChangesNothing()
    {
        var rows = new[] { Relay("R1") };

        var set = PartTable.Set(rows, 0, Column("coilVoltage"), "12 V");
        var wrong = PartTable.Set(rows, 0, Column("coilVoltage"), "twelve");

        Assert.Equal("12", PartAttributes.Stored(Assert.Single(set.Changed), "coilVoltage"));
        Assert.False(wrong.Succeeded);
        Assert.Empty(wrong.Changed);
    }

    [Fact]
    public void APaste_FillsABlockOfCells_AndOneBadCellChangesNoPart()
    {
        var rows = new[] { Relay("R1"), Relay("R2"), Relay("R3") };
        var description = Columns.ToList().FindIndex(c => c.Key == "description");

        var pasted = PartTable.Paste(rows, Columns, 1, description, "Mini relay\tK\r\nMicro relay\tKA\r\n");
        var bad = PartTable.Paste(rows, Columns, 0, description, "a\tK\tnot a number");

        Assert.Equal(["Mini relay", "Micro relay"], pasted.Changed.Select(p => p.Description));
        Assert.Equal(["K", "KA"], pasted.Changed.Select(p => p.TagPrefix));
        Assert.False(bad.Succeeded);
    }

    [Fact]
    public void OneCellPastedOnSeveralRows_FillsEach_AndFillDownCopiesTheFirst()
    {
        var rows = new[] { PartAttributes.WithValue(Relay("R1"), Catalog, "coilVoltage", "24"), Relay("R2"), Relay("R3") };
        var voltage = Columns.ToList().FindIndex(c => c.Key == "coilVoltage");

        var pasted = PartTable.Paste(rows, Columns, 1, voltage, "12", selected: [1, 2]);
        var filled = PartTable.FillDown(rows, [0, 2], Column("coilVoltage"));

        Assert.All(pasted.Changed, p => Assert.Equal("12", PartAttributes.Stored(p, "coilVoltage")));
        Assert.Equal(2, pasted.Changed.Count);
        Assert.Equal("24", PartAttributes.Stored(Assert.Single(filled.Changed), "coilVoltage"));
        Assert.Equal("acme/r3", filled.Changed[0].Id.Value);
    }

    [Fact]
    public void Replace_ChangesTheColumnsTextInEveryRowThatHasIt()
    {
        var rows = new[] { Relay("R1") with { Description = "Relay 12V" }, Relay("R2") with { Description = "Lamp" } };

        var replaced = PartTable.Replace(rows, [], Column("description"), "relay", "Mini relay");

        Assert.Equal("Mini relay 12V", Assert.Single(replaced.Changed).Description);
    }

    [Fact]
    public void AnExportedFile_ComesBackUnchanged_AndAnImportSaysWhatIsNewOrChanged()
    {
        var kept = PartAttributes.WithValue(Relay("R1") with { Description = "Mini, 12 V" }, Catalog, "coilVoltage", "12");
        var table = PartCsv.Table([kept], Columns);
        var csv = string.Join("\n", new[] { string.Join(",", table.Columns.Select(c => c.Key)) }
            .Concat(table.Rows.Select(r => string.Join(",", r.Select(v => Quote((string)v!))))));

        var same = PartCsv.Read(csv, Catalog, Definitions, id => id == kept.Id ? kept : null);
        var changedAndNew = PartCsv.Read(
            "id;group;maker;partNumber;coilVoltage\nacme/r1;;;;24 V\n;electrical/relays;Acme;R9;12\n;;;;\n;nowhere;Acme;R10;\n",
            Catalog, Definitions, id => id == kept.Id ? kept : null);

        Assert.Equal(PartImportKind.Same, Assert.Single(same.Rows).Kind);
        Assert.Equal([PartImportKind.Changed, PartImportKind.New, PartImportKind.Error], changedAndNew.Rows.Select(r => r.Kind));
        Assert.Equal("24", PartAttributes.Stored(changedAndNew.Rows[0].After!, "coilVoltage"));
        Assert.Equal([Coil.Id, Contact.Id], PartFunctions.Of(changedAndNew.Rows[1].After!, Catalog).Select(f => f.Type));
        Assert.Equal(2, changedAndNew.ToSave.Count);
    }

    [Fact]
    public void Parse_ReadsQuotedCellsWithSeparatorsQuotesAndLineBreaks()
    {
        var lines = PartCsv.Parse("﻿a,b\r\n\"x, \"\"y\"\"\",\"two\nlines\"\r\n");

        Assert.Equal(["a", "b"], lines[0]);
        Assert.Equal(["x, \"y\"", "two\nlines"], lines[1]);
    }

    private static string Quote(string cell) => cell.IndexOfAny([',', '"', '\n']) < 0 ? cell : "\"" + cell.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
}
