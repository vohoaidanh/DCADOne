// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Parts;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Modules.Library.Browser;
using Dcad.Modules.Library.Browser.Details;
using Dcad.Modules.Library.Catalog;

namespace Dcad.Modules.Library.Tests;

/// <summary>LB-07, LB-09, D-68: the action table, the copy dialog, editing in place.</summary>
public sealed class LibraryActionsTests
{
    private static (LibraryManagerViewModel Vm, TestHost Host, FakeLibraryService Service) New()
    {
        var service = Samples.Service();
        var host = new TestHost(service);
        return (new LibraryManagerViewModel(host), host, service);
    }

    private static void Select(LibraryManagerViewModel vm, string id, string source) =>
        vm.State.Selected = vm.State.Index.Parts.Single(p => p.Id == id && p.SourceId == source);

    private static LibraryAction Action(LibraryManagerViewModel vm, string id) => vm.Actions.Single(a => a.Id == id);

    private static DocumentStore Store(FakeLibraryService service, params Part[] local)
    {
        var store = new DocumentStore(ProjectDocument.Create("p", DateTimeOffset.UnixEpoch), new CommandContext(service.Catalog));
        foreach (var part in local)
        {
            Assert.True(store.Execute(new AddLocalPart(part)).Succeeded);
        }

        return store;
    }

    [Fact]
    public void OneTable_FeedsTheToolbarAndTheMenu()
    {
        var (vm, _, _) = New();

        Assert.Equal(["newpart", "edit", "place", "duplicate", "delete"], vm.ToolbarActions.Select(a => a.Id)); // CR-56: each once
        Assert.DoesNotContain(vm.MenuActions, a => a.Kind == Catalog.EntryKind.Symbol); // a part has no place of its own to move (CR-41)
        vm.ShowSymbolsCommand.Execute(null);
        Assert.Equal(["newsymbol", "edit", "place"], vm.ToolbarActions.Select(a => a.Id));
        vm.State.Selected = null;
        Assert.True(Action(vm, "newsymbol").CanRun()); // New is about no entry
        Assert.Equal("Ctrl+Shift+D", Action(vm, "duplicate").Gesture);
        Assert.Equal("F2", Action(vm, "edit").Gesture);
    }

    [Fact]
    public void Place_GoesToTheSchematicByCommandName_AndNeedsAProject()
    {
        var (vm, host, service) = New();
        Select(vm, "acme/relay-xyz", "acme");
        Assert.False(Action(vm, "place").CanRun());

        host.Store = Store(service);
        Action(vm, "place").Run();

        Assert.Contains("run PLACEPART acme/relay-xyz", host.Reports);
    }

    [Fact]
    public void Delete_OnlyAWritableCopy_AndOnlyAfterTheQuestion()
    {
        var (vm, _, service) = New();
        Select(vm, "acme/relay-xyz", "acme");
        Assert.False(Action(vm, "delete").CanRun()); // ACME is read-only

        Select(vm, "user/horn", "user.local");
        Action(vm, "delete").Run();
        Assert.True(vm.HasPendingDelete);
        Assert.Empty(service.DeletedParts);

        vm.ConfirmDeleteCommand.Execute(null);
        Assert.Equal(("user.local", PartId.Parse("user/horn")), Assert.Single(service.DeletedParts));
        Assert.False(vm.IsError);
    }

    [Fact]
    public void EditingInPlace_SavesTheLibrarysCopy()
    {
        var (vm, _, service) = New();
        Select(vm, "user/horn", "user.local");
        Assert.True(vm.Details.CanEdit);
        var description = ((GeneralSection)vm.Details.Sections[0]).Fields.Single(f => f.Key == DetailSections.Description);

        description.Value = "Twin horn, 410 / 510 Hz";
        Assert.True(vm.Details.IsDirty);
        vm.Details.SaveCommand.Execute(null);

        var (source, part) = Assert.Single(service.SavedParts);
        Assert.Equal("user.local", source);
        Assert.Equal("Twin horn, 410 / 510 Hz", part.Description);
        Assert.False(vm.Details.IsDirty);
    }

    [Fact]
    public void AReadOnlyCopy_IsNotEditableInPlace()
    {
        var (vm, _, _) = New();
        Select(vm, "acme/relay-xyz", "acme");

        Assert.False(vm.Details.CanEdit);
        Assert.All(((GeneralSection)vm.Details.Sections[0]).Fields, f => Assert.True(f.IsReadOnly));
    }

    [Fact]
    public void EditingTheProjectsCopy_IsOneUndoStep()
    {
        var (vm, host, service) = New();
        var lamp = service.Catalog.Parts.Single(p => p.Id.Value == "generic/lamp-h7");
        var store = Store(service, lamp);
        host.Store = store;
        Select(vm, "generic/lamp-h7", LibraryIndex.ProjectId);

        ((GeneralSection)vm.Details.Sections[0]).Fields.Single(f => f.Key == DetailSections.Maker).Value = "Osram";
        vm.Details.SaveCommand.Execute(null);

        Assert.Equal("Osram", store.Current.LocalParts[lamp.Id].Manufacturer);
        Assert.Equal($"Update part {lamp.Id}", store.UndoDescription);
        Assert.True(store.Undo());
        Assert.Equal("Generic", store.Current.LocalParts[lamp.Id].Manufacturer);
    }

    [Fact]
    public void LeavingUnsavedEdits_SaysTheyWereDiscarded()
    {
        var (vm, _, _) = New();
        Select(vm, "user/horn", "user.local");
        ((GeneralSection)vm.Details.Sections[0]).Fields.Single(f => f.Key == DetailSections.Maker).Value = "Hella";

        Select(vm, "acme/relay-xyz", "acme");

        Assert.Equal(LibraryStrings.Format(LibraryStrings.Discarded, "horn-twin"), vm.Details.Notice);
    }

    [Fact]
    public async Task AReloadThatCannotRead_IsSaid_NotThrown()
    {
        var (vm, _, service) = New();
        service.OnReload = () => Task.FromException(new IOException("locked by another program"));

        await vm.ReloadCommand.ExecuteAsync(null);

        Assert.True(vm.IsError);
        Assert.Equal(LibraryStrings.Format(LibraryStrings.ReloadFailed, "locked by another program"), vm.Message);

        using var sources = new Dcad.Modules.Library.Sources.SourcesViewModel(service);
        await sources.ReloadCommand.ExecuteAsync(null);
        Assert.True(sources.IsError);
    }

    [Fact]
    public void ConfirmingADelete_AfterTheProjectClosed_IsAnError_NotADelete()
    {
        var (vm, host, service) = New();
        var lamp = service.Catalog.Parts.Single(p => p.Id.Value == "generic/lamp-h7");
        host.Store = Store(service, lamp);
        Select(vm, "generic/lamp-h7", LibraryIndex.ProjectId);
        Action(vm, "delete").Run();

        host.Store = null;
        vm.ConfirmDeleteCommand.Execute(null);

        Assert.True(vm.IsError);
        Assert.Equal(LibraryStrings.NoProject, vm.Message);
    }

    [Fact]
    public void CopyToTheProject_IsAddLocalPart()
    {
        var (vm, host, service) = New();
        var store = Store(service);
        host.Store = store;
        Select(vm, "acme/relay-xyz", "acme");

        Action(vm, "copy").Run();
        var copy = vm.Copy!;
        copy.Target = copy.Targets.Single(t => t.IsProject);
        copy.CopyCommand.Execute(null);

        Assert.True(store.Current.LocalParts.ContainsKey(PartId.Parse("acme/relay-xyz")));
    }
}
