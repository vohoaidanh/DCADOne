// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.App.Parts;
using Dcad.App.Settings;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Model;
using Dcad.IO.Project;
using Dcad.IO.Project.Library;
using Dcad.Modules.Schematic.Pages;
using Dcad.Sdk.Library;

namespace Dcad.App.Tests;

/// <summary>CR-34 T2: plot frames through the library service, and a page taking one from a library into its project.</summary>
public sealed class LibraryTemplateServiceTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "dcad-frame-tests", Guid.NewGuid().ToString("N"));
    private readonly List<LibraryService> _services = [];

    public void Dispose()
    {
        foreach (var service in _services)
        {
            service.Dispose();
        }

        try
        {
            Directory.Delete(_folder, recursive: true);
        }
        catch (IOException)
        {
            // A watcher may still hold the folder for a moment; the temp folder is cleaned by the OS.
        }
    }

    private static string RepoLibrary
    {
        get
        {
            var dir = AppContext.BaseDirectory;
            while (dir is not null && !File.Exists(Path.Combine(dir, "global.json")))
            {
                dir = Path.GetDirectoryName(dir);
            }

            return Path.Combine(dir ?? throw new InvalidOperationException("Could not find repository root."), "library");
        }
    }

    private LibraryService NewService(out string userRoot, bool readOnly = false)
    {
        userRoot = Path.Combine(_folder, Guid.NewGuid().ToString("N"), "mine");
        LibraryFolder.Create(userRoot, "acme.mine", "mine", "test");
        var store = new AppSettingsStore(Path.Combine(_folder, "settings", Guid.NewGuid().ToString("N") + ".json"));
        store.Save(new AppSettings { LibrarySources = [new LibrarySourceSetting(userRoot) { ReadOnly = readOnly }] });
        var service = new LibraryService(store, RepoLibrary, Path.Combine(_folder, "default"), deleteFile: File.Delete);
        _services.Add(service);
        return service;
    }

    private static PlotFrame Ours(string id = "acme/ours") =>
        PlotFrameDefaults.Shipped[PlotFrameDefaults.DcadA4LandscapeId] with { Id = id, Description = "ours" };

    [Fact]
    public void TheBundledLibrary_OffersTheRevisionTemplates()
    {
        var service = NewService(out _);

        Assert.Contains(service.PlotFrames, t => t.Id == "dcad/a3-landscape-revisions" && t.SourceLibrary == "dcad.base");
        Assert.Equal(2, service.Sources[^1].PlotFrameCount);
    }

    [Fact]
    public void ASavedTemplate_IsListed_FileWritten_AndDeleteTakesItAway()
    {
        var service = NewService(out var root);

        Assert.True(service.SavePlotFrame("acme.mine", Ours()).Succeeded);

        Assert.True(File.Exists(Path.Combine(root, "plotframes", "acme", "ours.json")));
        Assert.Equal("acme.mine", service.PlotFrames.Single(t => t.Id == "acme/ours").SourceLibrary);
        Assert.Equal(1, service.Sources[0].PlotFrameCount);
        Assert.Equal(["acme.mine"], service.SourcesHavingPlotFrame("acme/ours"));

        Assert.True(service.DeletePlotFrame("acme.mine", "acme/ours").Succeeded);
        Assert.DoesNotContain(service.PlotFrames, t => t.Id == "acme/ours");
        Assert.False(service.DeletePlotFrame("acme.mine", "acme/ours").Succeeded); // nothing left to delete
    }

    [Fact]
    public void TheBundledLibrary_OffersTheStandardTitleBlocks_AndASavedOneIsListed_UntilItIsDeleted()
    {
        var service = NewService(out var root);
        Assert.Contains(service.TitleBlocks, b => b.Id == StandardTitleBlock.Id && b.SourceLibrary == "dcad.base");
        Assert.Equal(3, service.Sources[^1].TitleBlockCount);

        var ours = StandardTitleBlock.Create() with { Id = "acme/title-a", Description = "ours" };
        Assert.True(service.SaveTitleBlock("acme.mine", ours).Succeeded);
        Assert.True(File.Exists(Path.Combine(root, "titleblocks", "acme", "title-a.json")));
        Assert.Equal("acme.mine", service.TitleBlocks.Single(b => b.Id == "acme/title-a").SourceLibrary);
        Assert.Equal(["acme.mine"], service.SourcesHavingTitleBlock("acme/title-a"));
        Assert.False(service.SaveTitleBlock("acme.mine", ours with { Id = "Not An Id" }).Succeeded);
        Assert.False(service.SaveTitleBlock("dcad.base", ours).Succeeded); // the bundled library is read-only

        Assert.True(service.DeleteTitleBlock("acme.mine", "acme/title-a").Succeeded);
        Assert.DoesNotContain(service.TitleBlocks, b => b.Id == "acme/title-a");
    }

    [Fact]
    public void ATemplate_IsRefused_WhenItsIdIsNotALibraryId_OrTheSourceIsReadOnly()
    {
        var service = NewService(out _);
        var locked = NewService(out _, readOnly: true);

        Assert.False(service.SavePlotFrame("acme.mine", Ours("Not A Library Id")).Succeeded);
        Assert.False(service.SavePlotFrame("dcad.base", Ours()).Succeeded); // the bundled library is read-only
        Assert.False(locked.SavePlotFrame("acme.mine", Ours()).Succeeded);
    }

    [Fact]
    public void AnEarlierSourceOfTheSameId_Wins()
    {
        var service = NewService(out _);
        Assert.True(service.SavePlotFrame("acme.mine", Ours("dcad/a3-landscape-revisions")).Succeeded);

        var used = service.PlotFrames.Single(t => t.Id == "dcad/a3-landscape-revisions");

        Assert.Equal(("ours", "acme.mine"), (used.Description, used.SourceLibrary));
        Assert.Equal(["acme.mine", "dcad.base"], service.SourcesHavingPlotFrame("dcad/a3-landscape-revisions"));
    }

    [Fact]
    public void APageTakingALibraryTemplate_GetsACopyInTheProject_ThatALaterLibraryChangeDoesNotTouch()
    {
        var store = new DocumentStore(ProjectDocument.Create("T", DateTimeOffset.UtcNow), new CommandContext(TestParts.Catalog));
        var library = new[] { Ours() with { SourceLibrary = "acme.mine" } };

        Assert.Contains("acme/ours", PagePlotFrames.Ids(store.Current, library));
        Assert.Null(PagePlotFrames.EnsureInProject(store, "acme/ours", library));
        Assert.Equal("ours", store.Current.PlotFrames["acme/ours"].Description);
        Assert.Null(store.Current.PlotFrames["acme/ours"].SourceLibrary); // the file never says where it came from, so neither does the copy

        var changed = new[] { Ours() with { Description = "changed in the library" } };
        Assert.Null(PagePlotFrames.EnsureInProject(store, "acme/ours", changed));
        Assert.Equal("ours", store.Current.PlotFrames["acme/ours"].Description);
        Assert.Equal("ours", PagePlotFrames.Find("acme/ours", store.Current, changed)!.Description);
    }

    [Fact]
    public void AFrameSavedAndReadBack_IsStillTheFormsOwn_WhenTheFileRoundedItsCoordinates()
    {
        var service = NewService(out _);
        var portrait = PlotFrameDefaults.Shipped[PlotFrameDefaults.A4PortraitId] with { Id = "acme/portrait" }; // a 175 x 35 block: its cells are not round numbers
        Assert.True(service.SavePlotFrame("acme.mine", portrait).Succeeded);

        var read = service.PlotFrames.Single(t => t.Id == "acme/portrait");
        var draft = Dcad.Modules.Library.PlotFrames.PlotFrameDraft.From(read);

        Assert.NotEqual(portrait.TitleBlocks[0].Block.Elements, read.TitleBlocks[0].Block.Elements); // four decimals on disk
        Assert.True(draft.OwnsTitleBlocks);
        Assert.Equal((175.0, 35.0), (draft.TitleBlockWidthMm, draft.TitleBlockHeightMm));
    }

    [Fact]
    public void AnIdNobodyHas_AddsNothing_AndIsNotAnError()
    {
        var store = new DocumentStore(ProjectDocument.Create("T", DateTimeOffset.UtcNow), new CommandContext(TestParts.Catalog));

        Assert.Null(PagePlotFrames.EnsureInProject(store, "nobody/has-this", []));
        Assert.DoesNotContain("nobody/has-this", store.Current.PlotFrames.Keys);
    }
}
