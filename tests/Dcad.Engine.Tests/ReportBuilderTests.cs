// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using System.Text;
using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Engine.Reports;
using Dcad.IO.Project;
using Dcad.IO.Project.Library;

namespace Dcad.Engine.Tests;

/// <summary>RP-03: the device list, wire list and bill of materials as plain rows - golden for both samples.</summary>
public sealed class ReportBuilderTests
{
    private static readonly string[] Samples = ["headlamp", "machine-24v"];

    public static TheoryData<string, string> Reports()
    {
        var data = new TheoryData<string, string>();
        foreach (var sample in Samples)
        {
            foreach (var report in new[] { ReportIds.Devices, ReportIds.Wires, ReportIds.Bom })
            {
                data.Add(sample, report);
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Reports))]
    public void Golden(string sample, string report)
    {
        var library = LibraryStore.Load(Repo.Libraries);
        var document = ProjectStorage.Load(Path.Combine(Repo.Root, "samples", sample + ".dcad")).Document;
        var table = report switch
        {
            ReportIds.Devices => ReportBuilder.DeviceList(document, library),
            ReportIds.Wires => ReportBuilder.WireList(document, library),
            _ => ReportBuilder.Bom(document, library),
        };

        Assert.Equal(report, table.Id);
        Assert.All(table.Rows, row => Assert.Equal(table.Columns.Count, row.Count));
        var text = Tsv(table);
        var path = Path.Combine(Repo.Root, "tests", "Dcad.Engine.Tests", "Golden", $"{sample}-{report}.tsv");
        if (Environment.GetEnvironmentVariable("DCAD_UPDATE_GOLDEN") == "1")
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, text, new UTF8Encoding(false));
        }

        Assert.True(File.Exists(path), $"{path} is missing; rerun with DCAD_UPDATE_GOLDEN=1.");
        Assert.Equal(File.ReadAllText(path), text);
    }

    [Fact]
    public void Columns_AreTheSpecsKeys_InOrder()
    {
        var empty = ProjectDocument.Create("t", DateTimeOffset.UnixEpoch);
        Assert.Equal(["tag", "description", "value", "maker", "mpn", "category", "location", "parent", "pages"],
            ReportBuilder.DeviceList(empty, BuiltInParts.Catalog).Columns.Select(c => c.Key));
        Assert.Equal(["number", "signal", "csa", "color", "type", "from", "to", "pages", "locked"],
            ReportBuilder.WireList(empty, BuiltInParts.Catalog).Columns.Select(c => c.Key));
        Assert.Equal(["item", "qty", "maker", "mpn", "description", "category", "value", "tags"],
            ReportBuilder.Bom(empty, BuiltInParts.Catalog).Columns.Select(c => c.Key));
        Assert.Equal(ReportValueKind.Number, ReportBuilder.WireList(empty, BuiltInParts.Catalog).Columns.Single(c => c.Key == "csa").Kind);
        Assert.Equal(ReportValueKind.Count, ReportBuilder.Bom(empty, BuiltInParts.Catalog).Columns.Single(c => c.Key == "qty").Kind);
    }

    [Fact]
    public void Tags_AndWireNumbers_AreInNaturalOrder()
    {
        string[] tags = ["K10", "F10", "K2", "X1.10", "F2", "K1", "X1.2"];
        string[] numbers = ["100a", "W2", "10", "100", "9"];
        Assert.Equal(["F2", "F10", "K1", "K2", "K10", "X1.2", "X1.10"], tags.Order(NaturalOrder.Instance));
        Assert.Equal(["9", "10", "100", "100a", "W2"], numbers.Order(NaturalOrder.Instance));
    }

    [Fact]
    public void Bom_CountsDevicesPerPart_LeavesSplicesAndGroundsOut_AndAGenericPartHasNoMaker()
    {
        var library = LibraryStore.Load(Repo.Libraries);
        var document = ProjectStorage.Load(Repo.HeadlampSample).Document;
        var bom = ReportBuilder.Bom(document, library);
        var qty = bom.ColumnIndex("qty");
        var tags = bom.ColumnIndex("tags");

        Assert.Equal(document.Devices.Values.Count(d => !(DeviceParts.MainId(d) is { } id && ReportBuilder.IsLeftOutOfBom(id))), bom.Rows.Sum(r => (int)r[qty]!));
        Assert.DoesNotContain(bom.Rows, r => ((string)r[tags]!).Split(", ").Any(t => t.StartsWith("GP", StringComparison.Ordinal)));
        Assert.Equal(Enumerable.Range(1, bom.Rows.Count), bom.Rows.Select(r => (int)r[bom.ColumnIndex("item")]!));

        var id = DeviceId.New();
        var generic = document with { Devices = document.Devices.SetItem(id, new Device { Id = id, Tag = "Z9", Parts = DeviceParts.Only(BuiltInParts.Generic2Pin) }) };
        var row = ReportBuilder.Bom(generic, library).Rows.Single(r => (string)r[tags]! == "Z9");
        Assert.Equal(ReportBuilder.NoMaker, row[bom.ColumnIndex("maker")]);
    }

    [Fact]
    public void WireList_GivesEndsAsTagPortPin_CsaAsANumber_AndTheLock()
    {
        var library = LibraryStore.Load(Repo.Libraries);
        var document = ProjectStorage.Load(Repo.HeadlampSample).Document;
        var wires = ReportBuilder.WireList(document, library);
        var wire = document.Wires.Values.Single(w => w.Number == "1009");
        var row = wires.Rows.Single(r => (string)r[0]! == "1009");

        Assert.Equal("HEADLAMP", row[wires.ColumnIndex("signal")]);
        Assert.Equal(wire.CsaMm2, row[wires.ColumnIndex("csa")]);
        Assert.Equal($"{document.Devices[wire.A.Device].Tag}.{wire.A.Port}.{wire.A.Pin}", row[wires.ColumnIndex("from")]);
        Assert.Equal(wire.NumberLocked, row[wires.ColumnIndex("locked")]);
    }

    /// <summary>Plain text of a table for the golden files: one row per line, cells by tab, numbers invariant.</summary>
    private static string Tsv(ReportTable table)
    {
        var text = new StringBuilder();
        text.Append(string.Join('\t', table.Columns.Select(c => c.Key))).Append('\n');
        foreach (var row in table.Rows)
        {
            text.Append(string.Join('\t', row.Select(cell => cell switch
            {
                null => string.Empty,
                double d => d.ToString(CultureInfo.InvariantCulture),
                int i => i.ToString(CultureInfo.InvariantCulture),
                bool b => b ? "true" : "false",
                _ => cell.ToString(),
            }))).Append('\n');
        }

        return text.ToString();
    }
}
