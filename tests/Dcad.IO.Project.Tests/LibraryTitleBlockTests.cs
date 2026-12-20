// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;
using Dcad.IO.Project.Library;

namespace Dcad.IO.Project.Tests;

/// <summary>CR-35 step 7: title blocks as library files - the file form, the sources' priority, what is refused, the shipped blocks.</summary>
public sealed class LibraryTitleBlockTests
{
    /// <summary>What dcad ships under <c>library/titleblocks/</c>: the standard block, alone and with the revision history (CR-52).</summary>
    private static readonly TitleBlock[] ShippedBlocks = [StandardTitleBlock.Create(), .. RevisionTitleBlock.Shipped];

    private static TitleBlock Sample(string id = "acme/title-a", string description = "Ours") =>
        StandardTitleBlock.Create() with { Id = id, Description = description };

    private static string Library(TempFolder temp, string name, string id)
    {
        var root = Path.Combine(temp.Path, name);
        LibraryFolder.Create(root, id, name, "test");
        return root;
    }

    private static void Write(string root, TitleBlock block, string? relative = null)
    {
        var path = Path.Combine(root, (relative ?? ProjectLayout.TitleBlockPath(block.Id)).Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, TitleBlockFile.Write(block));
    }

    [Fact]
    public void ATitleBlockFile_RoundTrips_AndNeverWritesItsSource()
    {
        var block = Sample() with { SourceLibrary = "acme.user" };

        var read = TitleBlockFile.Read(TitleBlockFile.Write(block), "titleblocks/acme/title-a.json");

        Assert.Equal(block with { SourceLibrary = null }, read);
        Assert.DoesNotContain("acme.user", System.Text.Encoding.UTF8.GetString(TitleBlockFile.Write(block)), StringComparison.Ordinal);
    }

    [Fact]
    public void ATitleBlockPath_IsNamespaceSlashName_UnderTitleBlocks()
    {
        Assert.Equal("titleblocks/acme/title-a.json", ProjectLayout.TitleBlockPath("acme/title-a"));
        Assert.Equal(ProjectFileKind.TitleBlock, ProjectLayout.Classify("titleblocks/acme/title-a.json"));
        Assert.Equal(ProjectFileKind.None, ProjectLayout.Classify("titleblocks/title-a.json"));
    }

    [Fact]
    public void TheStore_ListsTheTitleBlocksOfEveryLibrary_AndTheFirstLibraryWins()
    {
        using var temp = new TempFolder();
        var user = Library(temp, "user", "acme.user");
        var company = Library(temp, "company", "acme.company");
        Write(user, Sample(description: "user copy"));
        Write(company, Sample(description: "company copy"));
        Write(company, Sample("acme/other"));

        var store = LibraryStore.Load([user, company]);

        Assert.Equal(["acme/other", "acme/title-a"], store.TitleBlocks.Select(t => t.Id));
        var used = store.TitleBlocks.Single(t => t.Id == "acme/title-a");
        Assert.Equal(("user copy", "acme.user"), (used.Description, used.SourceLibrary));
        Assert.Equal(["acme.user", "acme.company"], store.TitleBlockHolders["acme/title-a"]);
        Assert.Contains(store.Issues, i => i.Code == "TITLEBLOCK_SHADOWED");
    }

    [Fact]
    public void AnInvalidTitleBlock_IsSkippedAndReported_AndOneUnderAnotherName_IsLoadedButReported()
    {
        using var temp = new TempFolder();
        var root = Library(temp, "user", "acme.user");
        Write(root, Sample("acme/no-size") with { WidthMm = 0 });
        Write(root, Sample("acme/moved"), "titleblocks/acme/elsewhere.json");

        var store = LibraryStore.Load([root]);

        Assert.Equal(["acme/moved"], store.TitleBlocks.Select(t => t.Id));
        Assert.Contains(store.Issues, i => i.Code == "TITLEBLOCK_INVALID");
        Assert.Contains(store.Issues, i => i.Code == "TITLEBLOCK_PATH_MISMATCH");
    }

    [Fact]
    public void APackage_CarriesTheTitleBlocks_AndChecksThemOnImport()
    {
        using var stream = new MemoryStream();
        LibraryPackage.Export(stream, "acme.pack", "Pack", "1.0.0", [], [], titleBlocks: [Sample()]);

        stream.Position = 0;
        var info = LibraryPackage.Inspect(stream);

        Assert.Equal(1, info.TitleBlocks);
    }

    [Fact]
    public void ATitleBlockForALibrary_NeedsALibraryId_AndASize()
    {
        Assert.Empty(FrameValidator.Validate(Sample(), forLibrary: true));
        Assert.Contains(FrameValidator.Validate(Sample("Title A"), forLibrary: true), e => e.Code == "FRAME_BLOCK_ID_INVALID");
        Assert.Contains(FrameValidator.Validate(Sample() with { HeightMm = 0 }), e => e.Code == "FRAME_BLOCK_SIZE_INVALID");
    }

    [Fact]
    public void TheShippedTitleBlocks_AreTheBlocksTheShippedFramesUse_InCanonicalForm()
    {
        var folder = Path.Combine(Repo.Library, ProjectLayout.TitleBlocksFolder);
        foreach (var block in ShippedBlocks)
        {
            var file = Path.Combine(Repo.Library, ProjectLayout.TitleBlockPath(block.Id).Replace('/', Path.DirectorySeparatorChar));
            var canonical = TitleBlockFile.Write(block);
            if (Repo.UpdateGolden)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                File.WriteAllBytes(file, canonical);
            }

            Assert.True(File.Exists(file) && File.ReadAllBytes(file).AsSpan().SequenceEqual(canonical), $"{file} is not the shipped block; rerun with DCAD_UPDATE_GOLDEN=1.");
        }

        var store = LibraryStore.Load([Repo.Library]);
        Assert.Equal(ShippedBlocks.Select(b => b.Id).Order(StringComparer.Ordinal), store.TitleBlocks.Select(b => b.Id));
        Assert.DoesNotContain(store.Issues, i => i.Code.StartsWith("TITLEBLOCK_", StringComparison.Ordinal));
        Assert.Equal(ShippedBlocks.Length, Directory.EnumerateFiles(folder, "*.json", SearchOption.AllDirectories).Count());

        var framed = PlotFrameDefaults.Shipped.Values.SelectMany(f => f.TitleBlocks).Select(p => p.Block).DistinctBy(b => b.Id).ToList();
        Assert.Equal(RevisionTitleBlock.Shipped.Count, framed.Count);
        Assert.All(framed, b => Assert.Equal(b, store.TitleBlocks.Single(t => t.Id == b.Id) with { SourceLibrary = null }));
    }
}
