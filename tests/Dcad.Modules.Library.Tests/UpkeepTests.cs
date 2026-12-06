// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Parts;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Modules.Library.Browser;
using Dcad.Modules.Library.Catalog;
using Dcad.Modules.Library.Upkeep;

namespace Dcad.Modules.Library.Tests;

/// <summary>S6 c: purge unused (LB-35), where used (LB-34), promote to library (LB-31).</summary>
public sealed class UpkeepTests
{
    private static readonly PartId Used = PartId.Parse("acme/used");
    private static readonly PartId Spare = PartId.Parse("acme/spare");

    private static (TestHost Host, DocumentStore Store, FakeLibraryService Library) Project()
    {
        var library = Samples.Service();
        var host = new TestHost(library);
        var store = new DocumentStore(ProjectDocument.Create("p", DateTimeOffset.UnixEpoch), new CommandContext(library.Catalog));
        Assert.True(store.Execute(new AddLocalPart(Samples.Part(Used.Value, "used", "ACME", ProductGroupId.Lamp))).Succeeded);
        Assert.True(store.Execute(new AddLocalPart(Samples.Part(Spare.Value, "spare", "ACME", ProductGroupId.Lamp))).Succeeded);
        Assert.True(store.Execute(new AddDevice(new Device { Id = new DeviceId(Guid.Parse("00000000-0000-7000-8000-000000000001")), Tag = "E1", Parts = DeviceParts.Only(Used) })).Succeeded);
        host.Store = store;
        return (host, store, library);
    }

    [Fact]
    public void Purge_ListsWhatNothingUses_AndRemovesTheCheckedOnes_InOneStep()
    {
        var (host, store, _) = Project();
        var purge = new PurgeViewModel(host);

        Assert.Equal(["acme/spare"], purge.Rows.Select(r => r.Id));
        Assert.Equal(LibraryStrings.Format(LibraryStrings.PurgeRemove, 1), purge.RemoveLabel);
        purge.RemoveCommand.Execute(null);

        Assert.False(store.Current.LocalParts.ContainsKey(Spare));
        Assert.True(store.Current.LocalParts.ContainsKey(Used));
        store.Undo(1);
        Assert.True(store.Current.LocalParts.ContainsKey(Spare));
    }

    [Fact]
    public async Task Purge_SaysWhenNothingIsUnused()
    {
        var (host, store, _) = Project();
        Assert.True(store.Execute(new RemoveLocalPart(Spare)).Succeeded);

        await PurgeViewModel.RunAsync(host);

        Assert.Contains(LibraryStrings.PurgeNothing, host.Reports);
    }

    [Fact]
    public void WhereUsed_SelectsTheDevicesOfThePart_AndRevealsThem()
    {
        var (host, _, _) = Project();

        Assert.True(PurgeViewModel.WhereUsed(host, "acme/used"));
        Assert.False(PurgeViewModel.WhereUsed(host, "acme/spare"));

        Assert.Single(host.Devices);
        Assert.Equal(1, host.Reveals);
    }

    [Fact]
    public void Promote_SavesAProjectPartToALibrary_AndTheProjectCopyNamesItAsItsSource()
    {
        var (host, store, library) = Project();
        var vm = new LibraryManagerViewModel(host);
        vm.State.Selected = vm.State.Index.Parts.Single(p => p.Id == "acme/spare" && p.SourceId == LibraryIndex.ProjectId);

        var promote = vm.Actions.Single(a => a.Id == "promote");
        Assert.True(promote.CanRun());
        promote.Run();
        var dialog = Assert.IsType<CopyViewModel>(vm.Copy);
        Assert.Equal(LibraryStrings.PromoteTitle, dialog.Title);
        Assert.DoesNotContain(dialog.Targets, t => t.IsProject);
        dialog.Target = dialog.Targets.Single(t => t.Id == "user.local");
        dialog.CopyCommand.Execute(null);

        Assert.Contains(library.SavedParts, s => s.Source == "user.local" && s.Part.Id == Spare);
        Assert.Equal("user.local", store.Current.LocalParts[Spare].SourceLibrary);
    }
}
