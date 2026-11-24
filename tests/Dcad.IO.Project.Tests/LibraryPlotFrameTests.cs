// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text;
using Dcad.Core.Collections;
using Dcad.Core.Model;
using Dcad.IO.Project.Library;

namespace Dcad.IO.Project.Tests;

/// <summary>CR-34 T2: plot frames as library files - the file form, the sources' priority, what is refused.</summary>
public sealed class LibraryTemplateTests
{
    private static PlotFrame Sample(string id = "acme/a3-revisions", string description = "Ours") =>
        PlotFrameDefaults.Shipped[PlotFrameDefaults.DcadA3LandscapeId] with
        {
            Id = id,
            Description = description,
            Names = ValueDictionary.Create([new KeyValuePair<string, string>("en", "A3 with revisions"), new KeyValuePair<string, string>("vi", "A3 có sửa đổi")]),
            Blocks =
            [
                StandardTitleBlock.Create(),
                new TableBlock
                {
                    Id = "revisions",
                    Source = TableBlock.RevisionsSource,
                    OffsetYMm = 40,
                    Rows = 6,
                    Columns = [new TableColumn { WidthMm = 20, HeaderKey = "Revision", Value = "{row.rev}" }, new TableColumn { WidthMm = 160, Header = "What changed", Value = "{row.description}" }],
                },
            ],
        };

    private static string Library(TempFolder temp, string name, string id)
    {
        var root = Path.Combine(temp.Path, name);
        LibraryFolder.Create(root, id, name, "test");
        return root;
    }

    private static void WriteTemplate(string root, PlotFrame frame)
    {
        var path = Path.Combine(root, ProjectLayout.PlotFramePath(frame.Id).Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, PlotFrameFile.Write(frame));
    }

    [Fact]
    public void ATemplateFile_RoundTrips_WithItsNamesAndBlocks_AndNeverWritesItsSource()
    {
        var frame = Sample() with { SourceLibrary = "acme.base" };

        var read = PlotFrameFile.Read(PlotFrameFile.Write(frame), "plotframes/acme/a3-revisions.json");

        Assert.Equal(frame with { SourceLibrary = null }, read);
        Assert.DoesNotContain("acme.base", Encoding.UTF8.GetString(PlotFrameFile.Write(frame)), StringComparison.Ordinal);
    }

    [Fact]
    public void ATemplatePath_IsNamespaceSlashName_UnderTemplates()
    {
        Assert.Equal("plotframes/acme/a3-revisions.json", ProjectLayout.PlotFramePath("acme/a3-revisions"));
        Assert.Equal(ProjectFileKind.PlotFrame, ProjectLayout.Classify("plotframes/acme/a3-revisions.json"));
        Assert.Equal(ProjectFileKind.None, ProjectLayout.Classify("plotframes/a3.json"));
    }

    [Fact]
    public void TheStore_ListsTheTemplatesOfEveryLibrary_AndTheFirstLibraryWins()
    {
        using var temp = new TempFolder();
        var user = Library(temp, "user", "acme.user");
        var company = Library(temp, "company", "acme.company");
        WriteTemplate(user, Sample(description: "user copy"));
        WriteTemplate(company, Sample(description: "company copy"));
        WriteTemplate(company, Sample("acme/other"));

        var store = LibraryStore.Load([user, company]);

        Assert.Equal(["acme/a3-revisions", "acme/other"], store.PlotFrames.Select(t => t.Id));
        Assert.True(store.TryGetTemplate("acme/a3-revisions", out var used));
        Assert.Equal(("user copy", "acme.user"), (used.Description, used.SourceLibrary));
        Assert.Equal(["acme.user", "acme.company"], store.PlotFrameHolders["acme/a3-revisions"]);
        Assert.Contains(store.Issues, i => i.Code == "TEMPLATE_SHADOWED");
    }

    [Fact]
    public void AnInvalidTemplate_IsSkippedAndReported_NotLoaded()
    {
        using var temp = new TempFolder();
        var root = Library(temp, "lib", "acme.lib");
        WriteTemplate(root, Sample("acme/good"));
        WriteTemplate(root, Sample("acme/no-room") with { ZoneColumns = 0 });
        File.WriteAllText(Path.Combine(root, "plotframes", "acme", "broken.json"), "{ not json");
        WriteTemplate(root, Sample("Upper/Case"));

        var store = LibraryStore.Load([root]);

        Assert.Equal(["acme/good"], store.PlotFrames.Select(t => t.Id));
        Assert.Equal(3, store.Issues.Count(i => i.Code == "TEMPLATE_INVALID"));
    }

    [Fact]
    public void ATemplateStoredUnderAnotherName_IsLoaded_ButReported()
    {
        using var temp = new TempFolder();
        var root = Library(temp, "lib", "acme.lib");
        var path = Path.Combine(root, "plotframes", "acme", "wrong-name.json");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, PlotFrameFile.Write(Sample()));

        var store = LibraryStore.Load([root]);

        Assert.Single(store.PlotFrames);
        Assert.Contains(store.Issues, i => i.Code == "TEMPLATE_PATH_MISMATCH");
    }

    [Fact]
    public void ThePackageOfALibrary_CarriesItsTemplates_AndTheyAreCheckedOnImport()
    {
        using var output = new MemoryStream();
        LibraryPackage.Export(output, "acme.pack", "Pack", "1.0.0", [], [], null, [Sample()]);
        output.Position = 0;

        var info = LibraryPackage.Inspect(output);
        output.Position = 0;
        using var temp = new TempFolder();
        LibraryPackage.Extract(output, Path.Combine(temp.Path, "out"));

        Assert.Equal(1, info.PlotFrames);
        Assert.Equal(["acme/a3-revisions"], LibraryStore.Load([Path.Combine(temp.Path, "out")]).PlotFrames.Select(t => t.Id));
    }

    [Fact]
    public void TheBundledRevisionTemplates_AreInCanonicalForm_AndValid()
    {
        var store = LibraryStore.Load([Repo.Library]);

        Assert.Contains(store.PlotFrames, t => t.Id == "dcad/a3-landscape-revisions");
        Assert.Contains(store.PlotFrames, t => t.Id == "dcad/a4-landscape-revisions");
        Assert.DoesNotContain(store.Issues, i => i.Code.StartsWith("TEMPLATE_", StringComparison.Ordinal));
        foreach (var file in Directory.EnumerateFiles(Path.Combine(Repo.Library, "plotframes"), "*.json", SearchOption.AllDirectories))
        {
            var bytes = File.ReadAllBytes(file);
            var canonical = PlotFrameFile.Write(PlotFrameFile.Read(bytes, file));
            if (Repo.UpdateGolden)
            {
                File.WriteAllBytes(file, canonical);
                bytes = canonical;
            }

            Assert.True(bytes.AsSpan().SequenceEqual(canonical), $"{file} is not canonical; rerun with DCAD_UPDATE_GOLDEN=1.");
        }
    }
}
