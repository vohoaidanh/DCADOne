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

/// <summary>CR-34 T2: page templates through the library service, and a page taking one from a library into its project.</summary>
public sealed class LibraryTemplateServiceTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "dcad-template-tests", Guid.NewGuid().ToString("N"));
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

    private static SheetTemplate Ours(string id = "acme/ours") =>
        SheetTemplateDefaults.Shipped[SheetTemplateDefaults.DcadA4LandscapeId] with { Id = id, Description = "ours" };

    [Fact]
    public void TheBundledLibrary_OffersTheRevisionTemplates()
    {
        var service = NewService(out _);

        Assert.Contains(service.Templates, t => t.Id == "dcad/a3-landscape-revisions" && t.SourceLibrary == "dcad.base");
        Assert.Equal(2, service.Sources[^1].TemplateCount);
    }

    [Fact]
    public void ASavedTemplate_IsListed_FileWritten_AndDeleteTakesItAway()
    {
        var service = NewService(out var root);

        Assert.True(service.SaveTemplate("acme.mine", Ours()).Succeeded);

        Assert.True(File.Exists(Path.Combine(root, "templates", "acme", "ours.json")));
        Assert.Equal("acme.mine", service.Templates.Single(t => t.Id == "acme/ours").SourceLibrary);
        Assert.Equal(1, service.Sources[0].TemplateCount);
        Assert.Equal(["acme.mine"], service.SourcesHavingTemplate("acme/ours"));

        Assert.True(service.DeleteTemplate("acme.mine", "acme/ours").Succeeded);
        Assert.DoesNotContain(service.Templates, t => t.Id == "acme/ours");
        Assert.False(service.DeleteTemplate("acme.mine", "acme/ours").Succeeded); // nothing left to delete
    }

    [Fact]
    public void ATemplate_IsRefused_WhenItsIdIsNotALibraryId_OrTheSourceIsReadOnly()
    {
        var service = NewService(out _);
        var locked = NewService(out _, readOnly: true);

        Assert.False(service.SaveTemplate("acme.mine", Ours("Not A Library Id")).Succeeded);
        Assert.False(service.SaveTemplate("dcad.base", Ours()).Succeeded); // the bundled library is read-only
        Assert.False(locked.SaveTemplate("acme.mine", Ours()).Succeeded);
    }

    [Fact]
    public void AnEarlierSourceOfTheSameId_Wins()
    {
        var service = NewService(out _);
        Assert.True(service.SaveTemplate("acme.mine", Ours("dcad/a3-landscape-revisions")).Succeeded);

        var used = service.Templates.Single(t => t.Id == "dcad/a3-landscape-revisions");

        Assert.Equal(("ours", "acme.mine"), (used.Description, used.SourceLibrary));
        Assert.Equal(["acme.mine", "dcad.base"], service.SourcesHavingTemplate("dcad/a3-landscape-revisions"));
    }

    [Fact]
    public void APageTakingALibraryTemplate_GetsACopyInTheProject_ThatALaterLibraryChangeDoesNotTouch()
    {
        var store = new DocumentStore(ProjectDocument.Create("T", DateTimeOffset.UtcNow), new CommandContext(TestParts.Catalog));
        var library = new[] { Ours() with { SourceLibrary = "acme.mine" } };

        Assert.Contains("acme/ours", PageTemplates.Ids(store.Current, library));
        Assert.Null(PageTemplates.EnsureInProject(store, "acme/ours", library));
        Assert.Equal("ours", store.Current.SheetTemplates["acme/ours"].Description);
        Assert.Null(store.Current.SheetTemplates["acme/ours"].SourceLibrary); // the file never says where it came from, so neither does the copy

        var changed = new[] { Ours() with { Description = "changed in the library" } };
        Assert.Null(PageTemplates.EnsureInProject(store, "acme/ours", changed));
        Assert.Equal("ours", store.Current.SheetTemplates["acme/ours"].Description);
        Assert.Equal("ours", PageTemplates.Find("acme/ours", store.Current, changed)!.Description);
    }

    [Fact]
    public void AnIdNobodyHas_AddsNothing_AndIsNotAnError()
    {
        var store = new DocumentStore(ProjectDocument.Create("T", DateTimeOffset.UtcNow), new CommandContext(TestParts.Catalog));

        Assert.Null(PageTemplates.EnsureInProject(store, "nobody/has-this", []));
        Assert.DoesNotContain("nobody/has-this", store.Current.SheetTemplates.Keys);
    }
}
