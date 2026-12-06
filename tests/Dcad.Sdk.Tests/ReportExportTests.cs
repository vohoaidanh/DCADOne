// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Engine.Reports;
using Dcad.IO.Project;
using Dcad.IO.Project.Library;
using Dcad.Sdk.Plugins;
using Dcad.Sdk.Reports;

namespace Dcad.Sdk.Tests;

/// <summary>RP-05: the reports in the language of an export, and CSV - BOM bytes, CRLF, RFC 4180 quoting, golden.</summary>
public sealed class ReportExportTests
{
    private static readonly ReportInfo Info = new("P", null, null, DateTimeOffset.UnixEpoch, "1.0", "en");

    /// <summary>The repository root: from the test's own source file, so a build with its output elsewhere finds it too.</summary>
    private static string Root { get; } = RootOf();

    private static string RootOf([System.Runtime.CompilerServices.CallerFilePath] string file = "")
    {
        var root = new DirectoryInfo(Path.GetDirectoryName(file)!);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "dcad.slnx")))
        {
            root = root.Parent;
        }

        return root!.FullName;
    }

    private static byte[] Csv(LocalizedReport report, char separator)
    {
        using var stream = new MemoryStream();
        new CsvReportRenderer(separator).Write(stream, [report], Info);
        return stream.ToArray();
    }

    [Fact]
    public void Localize_TitlesHeadersCategoriesAndYesNo_InTheLanguageChosen()
    {
        var table = new ReportTable(ReportIds.Bom,
            [new("qty", ReportValueKind.Count), new("category", ReportValueKind.Text), new("plugin.extra", ReportValueKind.Boolean)],
            [[2, "electrical/relays", true], [1, "acme/widget", false]]);
        var relays = new ProductGroup
        {
            Id = ProductGroupId.Relay,
            Names = Core.Collections.ValueDictionary<string, string>.Empty.SetItem("en", "Relays & contactors").SetItem("vi", "Rơ-le & contactor"),
        };
        var catalog = new InMemoryPartCatalog([], productGroups: [relays]);

        var vi = ReportText.Localize(table, "vi", catalog);
        Assert.Equal("Bảng kê vật tư", vi.Title);
        Assert.Equal(["SL", "Loại", "plugin.extra"], vi.Headers); // a column dcad does not know keeps its key
        Assert.Equal("Rơ-le & contactor", vi.Table.Rows[0][1]);
        Assert.Equal("widget", vi.Table.Rows[1][1]); // a group the catalog lacks: its last segment
        Assert.Equal(("có", "không"), (vi.Yes, vi.No));

        var en = ReportText.Localize(table, "en", catalog);
        Assert.Equal(("Bill of materials", "Qty", "Relays & contactors"), (en.Title, en.Headers[0], en.Table.Rows[0][1]));
        Assert.Equal("Bill of materials", ReportText.Localize(table, null, catalog).Title);
    }

    [Fact]
    public void Csv_HasABom_Crlf_QuotesTheSeparatorAndQuotes_AndWritesNumbersWithADot()
    {
        var table = new ReportTable("t",
            [new("a", ReportValueKind.Text), new("b", ReportValueKind.Number), new("c", ReportValueKind.Boolean)],
            [["x;y", 2.5, true], ["say \"hi\"", 0.75, false], ["two\nlines", null, null]]);
        var report = new LocalizedReport(table, "T", ["A", "B", "C"]) { Yes = "có", No = "không" };

        var bytes = Csv(report, ';');
        Assert.Equal([0xEF, 0xBB, 0xBF], bytes[..3]);
        Assert.Equal("A;B;C\r\n\"x;y\";2.5;có\r\n\"say \"\"hi\"\"\";0.75;không\r\n\"two\nlines\";;\r\n", Encoding.UTF8.GetString(bytes[3..]));

        // With ',' the ';' needs no quotes, a ',' does.
        var comma = Encoding.UTF8.GetString(Csv(report with { Table = table with { Rows = [["x;y", 1.0, true], ["a,b", 2.0, false]] } }, ','));
        Assert.Equal("﻿A,B,C\r\nx;y,1,có\r\n\"a,b\",2,không\r\n", comma);
    }

    [Fact]
    public void Csv_SeparatorByLanguage_AndAQuoteIsNoSeparator()
    {
        Assert.Equal(';', CsvReportRenderer.SeparatorFor("vi"));
        Assert.Equal(',', CsvReportRenderer.SeparatorFor("en"));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CsvReportRenderer('"'));
    }

    [Fact]
    public void ARendererId_IsUnique_AndCsvIsTaken()
    {
        var clash = Assert.Throws<InvalidOperationException>(() => PluginRegistry.Build([new RendererPlugin("csv")]));
        Assert.Contains("report renderer 'csv'", clash.Message, StringComparison.Ordinal);
        Assert.Single(PluginRegistry.Build([new RendererPlugin("pdf-table")]).ReportRenderers);
    }

    [Fact]
    public void Golden_TheHeadlampBillOfMaterials_InVietnamese()
    {
        var library = LibraryStore.Load([Path.Combine(Root, "tests", "TestLibrary"), Path.Combine(Root, "library")]);
        var document = ProjectStorage.Load(Path.Combine(Root, "samples", "headlamp.dcad")).Document;
        var bytes = Csv(ReportText.Localize(ReportBuilder.Bom(document, library), "vi", library), CsvReportRenderer.SeparatorFor("vi"));

        var path = Path.Combine(Root, "tests", "Dcad.Sdk.Tests", "Golden", "headlamp-bom.vi.csv");
        if (Environment.GetEnvironmentVariable("DCAD_UPDATE_GOLDEN") == "1")
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, bytes);
        }

        Assert.True(File.Exists(path), $"{path} is missing; rerun with DCAD_UPDATE_GOLDEN=1.");
        Assert.Equal(File.ReadAllBytes(path), bytes);
    }

    [Fact]
    public void Info_TakesTheNumberAndRevisionTheTitleBlockShows()
    {
        var document = ProjectDocument.Create("Đèn pha", DateTimeOffset.UnixEpoch);
        var info = ReportText.InfoOf(document, DateTimeOffset.UnixEpoch, "vi");
        Assert.Equal(("Đèn pha", null, null, "vi"), (info.Project, info.Number, info.Revision, info.Language));
        Assert.False(string.IsNullOrEmpty(info.AppVersion));
    }

    private sealed class RendererPlugin(string id) : IDcadPlugin
    {
        public string Id => "test." + id;

        public void Register(IPluginRegistry registry) => registry.ReportRenderers.Add(new NamedRenderer(id));
    }

    private sealed class NamedRenderer(string id) : IReportRenderer
    {
        public string Id => id;

        public string Extension => "." + id;

        public bool OneFilePerReport => false;

        public string Name(System.Globalization.CultureInfo culture) => id;

        public void Write(Stream stream, IReadOnlyList<LocalizedReport> reports, ReportInfo info)
        {
        }
    }
}
