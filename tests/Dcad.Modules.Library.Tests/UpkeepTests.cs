// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Collections;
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

    [Fact]
    public void ThePromoteDialog_ListsWhatWasMadeInTheProject_AndCopiesTheCheckedOnes_InOneStep()
    {
        var (host, store, library) = Project();
        var dialog = new PromoteViewModel(host);
        Assert.Equal(["acme/spare", "acme/used"], dialog.Rows.Select(r => r.Id));
        Assert.Equal("user.local", dialog.Target?.Id); // the read-only libraries are not offered
        Assert.Equal(LibraryStrings.Format(LibraryStrings.PromoteRun, 2), dialog.RunLabel);
        var closed = false;
        dialog.Closed += (_, _) => closed = true;
        var steps = store.UndoSteps.Count;

        dialog.PromoteCommand.Execute(null);

        Assert.True(closed);
        Assert.Equal([Spare, Used], library.SavedParts.Where(s => s.Source == "user.local").Select(s => s.Part.Id));
        Assert.All(store.Current.LocalParts.Values, p => Assert.Equal("user.local", p.SourceLibrary));
        Assert.Equal(steps + 1, store.UndoSteps.Count);
        Assert.Empty(Promotion.Candidates(store.Current).Parts); // nothing is left to promote
    }

    [Fact]
    public void ThePromoteDialog_StartsWithThePartsOfTheSelectedDevices_AndLeavesOutAnIdTheLibraryHas()
    {
        var (host, _, library) = Project();
        var selected = new PromoteViewModel(host, [Used.Value]);
        Assert.Equal([Used.Value], selected.Rows.Where(r => r.IsChecked).Select(r => r.Id));

        library.Holders[Used] = ["user.local"];
        var taken = new PromoteViewModel(host, [Used.Value]);
        Assert.False(taken.Rows.Single(r => r.Id == Used.Value).CanGo);
        Assert.False(taken.PromoteCommand.CanExecute(null));
    }

    [Fact]
    public void Promote_WritesNoLibrarySymbolOver_ThatComesOnlyBecauseAPartIsDrawnByIt()
    {
        var (host, store, library) = Project();
        var fuse = FunctionTypeId.Parse("dcad/fuse");
        var id = SymbolRef.Parse("user.sym/fuse-mine");
        LibrarySymbol Symbol(string? source) => new()
        {
            Id = id,
            Function = fuse,
            SourceLibrary = source,
            Pins = [new LibrarySymbolPin("1", new Point2(0, 0), Direction.Left), new LibrarySymbolPin("2", new Point2(10, 0), Direction.Right)],
        };
        var part = Samples.Part("acme/fuse-own", "fuse-own", "ACME", ProductGroupId.Fuse) with
        {
            Functions =
            [
                new PartFunction
                {
                    Id = "fuse", Type = fuse, Symbol = id,
                    Points = ValueDictionary<string, LocalPinRef>.Empty.SetItem("1", new("P", "1")).SetItem("2", new("P", "2")),
                },
            ],
        };
        Assert.True(store.Execute(new AddLocalSymbol(Symbol(null))).Succeeded);
        Assert.True(store.Execute(new AddLocalPart(part)).Succeeded);
        library.Catalog = new InMemoryPartCatalog(library.Catalog.Parts, [Symbol("user.local")], functionTypes: Samples.Blocks); // the library has another one

        var (saved, error) = Promotion.Save(host, "user.local", [part], [], "one");

        Assert.Equal(0, saved);
        Assert.Contains(id.Value, error, StringComparison.Ordinal);
        Assert.Empty(library.SavedSymbols);
        Assert.Empty(library.SavedParts);
        Assert.Null(store.Current.LocalParts[part.Id].SourceLibrary);
    }

    [Fact]
    public async Task Promote_SaysWhenThereIsNothingToPromote_OrTheIdIsNotTheProjects()
    {
        var (host, store, library) = Project();
        await PromoteViewModel.RunAsync(host, "acme/relay-xyz");
        Assert.Contains(LibraryStrings.Format(LibraryStrings.PromoteUnknown, "acme/relay-xyz"), host.Reports);

        Assert.Null(Promotion.Save(host, "user.local", [.. store.Current.LocalParts.Values], [], "all").Error);
        await PromoteViewModel.RunAsync(host);
        Assert.Contains(LibraryStrings.PromoteNothing, host.Reports);
        Assert.Equal(2, library.SavedParts.Count);
    }
}
