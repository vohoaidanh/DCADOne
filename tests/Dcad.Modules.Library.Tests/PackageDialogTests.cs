// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Parts;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Modules.Library.Catalog;
using Dcad.Modules.Library.Upkeep;
using Dcad.Sdk.Library;

namespace Dcad.Modules.Library.Tests;

/// <summary>S6 d (LB-32, LB-33): the Export and Import package dialogs over the library service.</summary>
public sealed class PackageDialogTests
{
    [Fact]
    public void Export_LeavesOutRestrictedParts_UnlessAsked_AndSaysWhich()
    {
        var library = Samples.Service();
        var mine = Samples.Part("user/mine", "mine", "ACME", ProductGroupId.Lamp, source: "user.local");
        var secret = Samples.Part("user/secret", "secret", "ACME", ProductGroupId.Lamp, source: "user.local") with { Provenance = new Provenance("manual") { License = "Proprietary" } };
        library.Catalog = new InMemoryPartCatalog([.. library.Catalog.Parts, mine, secret]);
        var host = new TestHost(library);
        var export = new ExportPackageViewModel(host, "user.local");

        Assert.Contains("user/secret", export.RestrictedText, StringComparison.Ordinal);
        Assert.True(export.Export(new MemoryStream()));
        export.LeaveOutRestricted = false;
        Assert.True(export.Export(new MemoryStream()));

        Assert.DoesNotContain(PartId.Parse("user/secret"), library.Exports[0].Parts);
        Assert.Contains(PartId.Parse("user/secret"), library.Exports[1].Parts);
        Assert.Equal("user.local.dcadlib", export.SuggestedFileName);
    }

    [Fact]
    public void Export_OfTheProject_WritesItsPartsAsALibraryNamedAfterIt()
    {
        var library = Samples.Service();
        var host = new TestHost(library);
        var store = new DocumentStore(ProjectDocument.Create("Truck 24V", DateTimeOffset.UnixEpoch), new CommandContext(library.Catalog));
        Assert.True(store.Execute(new AddLocalPart(Samples.Part("acme/x", "x", "ACME", ProductGroupId.Lamp))).Succeeded);
        host.Store = store;
        var export = new ExportPackageViewModel(host, LibraryIndex.ProjectId);

        Assert.True(export.Export(new MemoryStream()));

        Assert.Equal("project.truck-24v", library.Exports[0].Id);
        Assert.Equal([PartId.Parse("acme/x")], library.Exports[0].Parts);
    }

    [Fact]
    public void Import_ShowsWhatThePackageHolds_AsksToReplaceALoadedSource_AndImports()
    {
        var library = Samples.Service();
        var host = new TestHost(library);
        var import = new ImportPackageViewModel(host);

        Assert.False(import.Load(new MemoryStream([1, 2, 3])));
        Assert.Equal("bad package", import.Error);
        Assert.False(import.ImportCommand.CanExecute(null));

        library.PackageToRead = new LibraryPackageInfo("user.local", "My library", "2.0.0", 12, 3);
        Assert.True(import.Load(new MemoryStream([1, 2, 3])));
        Assert.True(import.IsReplace);
        Assert.Contains("2.0.0", import.ReplaceText, StringComparison.Ordinal);
        import.ImportCommand.Execute(null);

        Assert.Equal([("/libs/user.local", true)], library.Imports);
    }
}
