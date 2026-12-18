// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.Modules.Library.Browser;
using Dcad.Modules.Library.Browser.Arranging;
using Dcad.Modules.Library.Catalog;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Library.Tests;

/// <summary>CR-41: the symbol groups changed from the Library page - gathered while arranging, else written at once.</summary>
public sealed class SymbolArrangingTests
{
    private const string Mine = "user.local";

    private static readonly LibrarySymbol Fuse = Symbol("dcad.iec/fuse", "dcad/fuse");
    private static readonly LibrarySymbol Pressure = Symbol("dcad.iec/pressure", "dcad/sensor");
    private static readonly LibrarySymbol Hall = Symbol("dcad.iec/hall", "dcad/sensor");

    private static LibrarySymbol Symbol(string id, string function) =>
        new() { Id = SymbolRef.Parse(id), Function = FunctionTypeId.Parse(function), SourceLibrary = "dcad.base" };

    private static SymbolGroup Group(string id, string name) =>
        new() { Id = SymbolGroupId.Parse(id), Names = ValueDictionary<string, string>.Empty.SetItem("en", name).SetItem("vi", name) };

    private static SymbolGroupId Id(string id) => SymbolGroupId.Parse(id);

    /// <summary>ACME (read-only, above) decides where fuses stand; dcad places the rest; "My library" says nothing yet.</summary>
    private static (LibraryManagerViewModel Vm, FakeLibraryService Service) New()
    {
        var service = Samples.Service();
        service.Catalog = new InMemoryPartCatalog(service.Catalog.Parts, [Fuse, Pressure, Hall], functionTypes: Samples.Blocks);
        service.SymbolGroupFiles["acme"] = new SymbolGroupLayer
        {
            SourceLibrary = "acme",
            Functions = ValueDictionary<FunctionTypeId, SymbolGroupId>.Empty.SetItem(FunctionTypeId.Parse("dcad/fuse"), Id("dcad/protection")),
        };
        service.SymbolGroupFiles["dcad.base"] = new SymbolGroupLayer
        {
            SourceLibrary = "dcad.base",
            Groups = [Group("dcad/protection", "Protection"), Group("dcad/sensors", "Sensors"), Group("dcad/spare", "Spare")],
            Functions = ValueDictionary<FunctionTypeId, SymbolGroupId>.Empty.SetItem(FunctionTypeId.Parse("dcad/sensor"), Id("dcad/sensors")),
        };
        service.UseSymbolGroups();
        var vm = new LibraryManagerViewModel(new TestHost(service)) { IsSymbols = true };
        return (vm, service);
    }

    private static SymbolGroupId PlaceOf(FakeLibraryService service, LibrarySymbol symbol) => SymbolGroups.Of(service.Catalog).PlaceOf(symbol).Group;

    private static void Select(LibraryManagerViewModel vm, LibrarySymbol symbol) =>
        vm.State.Selected = vm.State.Index.Symbols.Single(s => s.Id == symbol.Id.Value);

    private static void Arrange(LibraryManagerViewModel vm) => vm.Arranging.StartCommand.Execute(null);

    [Fact]
    public void Arranging_ShowsTheChanges_AndWritesThemTogetherOnSave()
    {
        var (vm, service) = New();
        Assert.DoesNotContain(vm.Tree.Nodes, n => n.Label == "Spare"); // an empty group shows only while arranging
        Assert.False(((IEditHistory)vm).IsEditing);

        Arrange(vm);
        Assert.True(((IEditHistory)vm).IsEditing);
        Assert.Equal("My library", vm.Arranging.Target?.Name); // the highest that can be written
        Assert.Contains(vm.Tree.Nodes, n => n.Label == "Spare");
        Assert.False(vm.IsDirty);

        Assert.True(vm.Arranging.Move(Pressure, Id("dcad/spare")));
        Assert.True(vm.Arranging.Move(Hall, Id("dcad/spare")));

        Assert.True(vm.IsDirty);
        Assert.Equal(2, vm.Arranging.Changes);
        Assert.Equal("2", vm.Tree.Nodes.Single(n => n.Label == "Spare").Count); // shown before it is written
        Assert.False(service.SymbolGroupFiles.ContainsKey(Mine));

        vm.Arranging.SaveCommand.Execute(null);

        Assert.Equal(2, service.SymbolGroupFiles[Mine].Symbols.Count);
        Assert.False(vm.IsDirty);
        Assert.False(vm.Arranging.IsActive);
        Assert.Equal(Id("dcad/spare"), PlaceOf(service, Pressure));
        Assert.Equal(LibraryStrings.Format(LibraryStrings.ArrangeSaved, 2, "My library"), vm.Message);
    }

    [Fact]
    public void UndoAndRedo_GoStepByStep_AndDiscardWritesNothing()
    {
        var (vm, service) = New();
        Arrange(vm);
        vm.Arranging.Move(Pressure, Id("dcad/spare"));
        vm.Arranging.Move(Hall, Id("dcad/spare"));

        vm.Undo();
        Assert.Equal(1, vm.Arranging.Changes);
        vm.Undo();
        Assert.False(vm.CanUndo);
        Assert.False(vm.IsDirty);
        vm.Redo();
        Assert.Equal(1, vm.Arranging.Changes);
        vm.Arranging.Move(Hall, Id("dcad/protection"));
        Assert.False(vm.CanRedo); // another way was taken

        vm.Arranging.LeaveCommand.Execute(null);

        Assert.False(vm.Arranging.IsActive);
        Assert.False(service.SymbolGroupFiles.ContainsKey(Mine));
        Assert.Equal("2", vm.Tree.Nodes.Single(n => n.Label == "Sensors").Count); // as the libraries say again
    }

    [Fact]
    public void ASaveThatFails_KeepsTheChanges()
    {
        var (vm, service) = New();
        Arrange(vm);
        vm.Arranging.Move(Pressure, Id("dcad/spare"));
        service.SymbolGroupsError = "disk full";

        Assert.False(vm.Arranging.TrySave());

        Assert.True(vm.Arranging.IsActive);
        Assert.True(vm.IsDirty);
        Assert.Equal("disk full", vm.Message);
        service.SymbolGroupsError = null;
        Assert.True(vm.Arranging.TrySave());
        Assert.Equal(Id("dcad/spare"), PlaceOf(service, Pressure));
    }

    [Fact]
    public void WhatALibraryAboveDecides_IsRefused_AndNamesIt()
    {
        var (vm, service) = New();
        Select(vm, Fuse);

        Assert.False(vm.Arranging.Move(Fuse, Id("dcad/spare")));

        Assert.Equal(LibraryStrings.Format(LibraryStrings.ArrangeOverruled, "ACME vehicle", "My library"), vm.Arranging.Refusal);
        Assert.False(service.SymbolGroupFiles.ContainsKey(Mine));
        Select(vm, Pressure);
        Assert.False(vm.Arranging.IsRefused);
    }

    [Fact]
    public void MoveToGroup_AndReset_AreWrittenAtOnce_WhenNotArranging()
    {
        var (vm, service) = New();
        Select(vm, Pressure);
        Assert.Equal("Sensors", vm.Arranging.Place?.Group);
        Assert.False(vm.Arranging.Place?.IsCustom);
        Assert.False(vm.ResetPlaceAction.CanRun()); // dcad's own place: nothing to take back

        vm.MoveToGroupAction.Run();
        var dialog = vm.Arranging.Moving!;
        Assert.False(dialog.MoveCommand.CanExecute(null)); // it stands there already
        dialog.WholeType = true;
        dialog.Group = dialog.Groups.Single(g => g.Name == "Spare");
        dialog.MoveCommand.Execute(null);

        Assert.Null(vm.Arranging.Moving);
        Assert.Equal((Id("dcad/spare"), Id("dcad/spare")), (PlaceOf(service, Pressure), PlaceOf(service, Hall)));
        Assert.Equal(("Spare", true, "Sensors"), (vm.Arranging.Place!.Group, vm.Arranging.Place.IsCustom, vm.Arranging.Place.InBase));

        vm.ResetPlaceAction.Run();
        Assert.Equal(Id("dcad/sensors"), PlaceOf(service, Hall)); // the type's entry was the one
    }

    [Fact]
    public void ASymbolHidden_LeavesInsert_KeepsItsRow_AndTheChipsFindIt()
    {
        var (vm, service) = New();
        Select(vm, Pressure);
        vm.Actions.Single(a => a.Id == "hide").Run();

        Assert.True(SymbolGroups.Of(service.Catalog).IsHidden(Pressure.Id));
        vm.Arranging.Move(Hall, Id("dcad/spare"));
        vm.State.SearchText = "is:hidden";
        Assert.Equal([Pressure.Id.Value], vm.List.RowsShown.Select(r => r.Entry.Id));
        vm.State.SearchText = "is:moved";
        Assert.Equal([Fuse.Id.Value, Hall.Id.Value], vm.List.RowsShown.Select(r => r.Entry.Id));
        vm.State.SearchText = string.Empty;

        Select(vm, Pressure);
        Assert.False(vm.Actions.Single(a => a.Id == "hide").CanRun());
        vm.Actions.Single(a => a.Id == "offer").Run();
        Assert.False(SymbolGroups.Of(service.Catalog).IsHidden(Pressure.Id));
    }

    [Fact]
    public void AGroupIsMade_Renamed_AndRemovedAfterAQuestion()
    {
        var (vm, service) = New();
        Arrange(vm);
        Assert.True(vm.Arranging.MakeGroup("Level, float", Id("dcad/sensors")));
        vm.Arranging.ShowGroup("user.local/level-float");
        vm.Arranging.Group!.NameVi = "Mức";
        vm.Arranging.Group.ApplyCommand.Execute(null);
        vm.Arranging.Move(Pressure, Id("user.local/level-float"));

        vm.Arranging.ShowGroup("user.local/level-float");
        vm.Arranging.AskRemoveGroupCommand.Execute(null);
        Assert.True(vm.Arranging.HasPendingRemoval); // a symbol stands in it
        vm.Arranging.CancelRemovalCommand.Execute(null);
        Assert.True(vm.Arranging.TrySave());
        Assert.Equal(["dcad/sensors", "user.local/level-float"], SymbolGroups.Of(service.Catalog).Path(PlaceOf(service, Pressure)).Select(g => g.Id.Value));

        Arrange(vm);
        vm.Arranging.ShowGroup("user.local/level-float");
        vm.Arranging.AskRemoveGroupCommand.Execute(null);
        vm.Arranging.ConfirmRemovalCommand.Execute(null);
        Assert.True(vm.Arranging.TrySave());
        Assert.Equal(Id("dcad/sensors"), PlaceOf(service, Pressure));
    }

    [Fact]
    public void AReload_KeepsTheChanges_AndALibraryTakenAwayDropsThem()
    {
        var (vm, service) = New();
        Arrange(vm);
        vm.Arranging.Move(Pressure, Id("dcad/spare"));

        service.Raise();
        Assert.Equal(1, vm.Arranging.Changes);
        Assert.Equal("1", vm.Tree.Nodes.Single(n => n.Label == "Spare").Count);

        service.SetReadOnly(Mine, true);
        Assert.False(vm.Arranging.IsActive);
        Assert.Equal(LibraryStrings.ArrangeLibraryGone, vm.Message);
        Arrange(vm); // nothing left that can be written
        Assert.False(vm.Arranging.IsActive);
        Assert.Equal(LibraryStrings.ArrangeNoLibrary, vm.Message);
    }

    [Fact]
    public void ThePartsTab_WaitsForTheChangesToBeSavedOrDiscarded()
    {
        var (vm, _) = New();
        Arrange(vm);
        vm.Arranging.Move(Pressure, Id("dcad/spare"));

        vm.IsParts = true;
        Assert.True(vm.IsSymbols);
        Assert.Equal(LibraryStrings.ArrangeSaveFirst, vm.Message);

        vm.Arranging.LeaveCommand.Execute(null);
        vm.IsParts = true;
        Assert.True(vm.IsParts);
        Assert.DoesNotContain(vm.MenuActions, a => a.Id == "movetogroup");
    }

    [Fact]
    public void ARow_SaysHowItDiffersFromDcad_AndSoDoTheTreeAndTheLibrary()
    {
        var (vm, _) = New();
        vm.Arranging.Move(Pressure, Id("dcad/spare"));
        vm.Arranging.Hide(Hall, hidden: true);

        EntryRowViewModel Row(LibrarySymbol symbol) => vm.List.RowsShown.Single(r => r.Entry.Id == symbol.Id.Value);
        Assert.Equal(LibraryStrings.Format(LibraryStrings.RowMovedFrom, "Sensors"), Row(Pressure).Difference);
        Assert.Equal("My library", Row(Pressure).GroupSource);
        Assert.Equal(LibraryStrings.RowHiddenInInsert, Row(Hall).Difference);
        Assert.Equal(LibraryStrings.PlacedByDcad, Row(Hall).GroupSource);
        Assert.Equal(LibraryStrings.Format(LibraryStrings.RowPlacedBy, "ACME vehicle"), Row(Fuse).Difference); // dcad puts it nowhere here
        Assert.Equal(("A", "B"), (Row(Hall).VariantOrRevision, Row(Pressure).VariantOrRevision));

        Assert.Equal((true, false), (vm.Tree.Nodes.Single(n => n.Label == "Spare").HasPlaced, vm.Tree.Nodes.Single(n => n.Label == "Sensors").HasPlaced));
        Assert.True(vm.Tree.Libraries.Single(l => l.Label == "My library").HasGroupChanges);
        Assert.Equal(LibraryStrings.Format(LibraryStrings.SummarySymbols, 2, 0, 1), vm.SummaryText);
    }

    [Fact]
    public void TheSymbolGroupsTab_IsArranging_AndTheSymbolsTabLeavesIt()
    {
        var (vm, _) = New();
        vm.ShowPartsCommand.Execute(null);
        Assert.Empty(vm.GroupMenu.Of(vm.Tree.Nodes[^1])); // product groups have their own page

        vm.ShowGroupsCommand.Execute(null);
        Assert.Equal((true, false, false), (vm.IsGroupsPage, vm.IsSymbolsPage, vm.IsParts));

        vm.Arranging.Move(Pressure, Id("dcad/spare"));
        vm.ShowSymbolsCommand.Execute(null);
        Assert.True(vm.IsGroupsPage); // not lost
        Assert.Equal(LibraryStrings.ArrangeSaveFirst, vm.Message);

        vm.Arranging.TrySave();
        Assert.True(vm.IsSymbolsPage);
    }

    private static TreeNodeViewModel Node(LibraryManagerViewModel vm, string label) =>
        vm.Tree.Nodes.SelectMany(n => n.SelfAndDescendants()).Single(n => n.Label == label);

    private static GroupMenuItem Line(LibraryManagerViewModel vm, string label, string id) => vm.GroupMenu.Of(Node(vm, label)).Single(i => i.Id == id);

    private static void Type(LibraryManagerViewModel vm, TreeNodeViewModel node, string name, bool keep = true)
    {
        Assert.True(node.IsEditing);
        node.EditText = name;
        vm.Tree.EndEdit(keep);
    }

    [Fact]
    public void TheGroupMenu_MakesRenamesAndMoves_AtOnce()
    {
        var (vm, service) = New();
        var shown = vm.State.Scope;

        Line(vm, "Sensors", "new").Command!.Execute(null);
        Type(vm, Node(vm, "Sensors").Children[^1], "Level");
        var level = Node(vm, "Level");
        Assert.True(level.IsOwn); // empty, yet in sight without arranging
        Assert.False(vm.Arranging.IsActive);
        Assert.Equal(shown, vm.State.Scope);
        Assert.Equal(["dcad/sensors", "user.local/level"], SymbolGroups.Of(service.Catalog).Path(Id("user.local/level")).Select(g => g.Id.Value));

        var rename = Line(vm, "Level", "rename");
        service.Raise(); // the libraries are read again under the open menu
        rename.Command!.Execute(null);
        Type(vm, Node(vm, "Level"), "Fill level");
        var move = Line(vm, "Fill level", "move").Items!;
        Assert.DoesNotContain(move, i => i.Id == "move:user.local/level"); // not into itself
        Assert.False(move.Single(i => i.Id == "move:dcad/sensors").Command!.CanExecute(null)); // it stands there
        move.Single(i => i.Id == "move:").Command!.Execute(null);
        Assert.Contains(vm.Tree.Nodes, n => n.Label == "Fill level");

        Select(vm, Pressure);
        Line(vm, "Fill level", "here").Command!.Execute(null);
        Assert.Equal(Id("user.local/level"), PlaceOf(service, Pressure));

        Line(vm, "Fill level", "remove").Command!.Execute(null);
        Assert.True(vm.Arranging.HasPendingRemoval);
        Assert.NotEmpty(vm.Arranging.RemovalQuestion);
        vm.Arranging.ConfirmRemovalCommand.Execute(null);
        Assert.Equal(Id("dcad/sensors"), PlaceOf(service, Pressure));
        Assert.DoesNotContain(vm.Tree.Nodes, n => n.Label == "Fill level");
    }

    [Fact]
    public void ANameLeftEmptyOrCancelled_ChangesNothing()
    {
        var (vm, service) = New();
        var before = service.SymbolGroupFiles.GetValueOrDefault(Mine);

        Line(vm, "Sensors", "new").Command!.Execute(null);
        Type(vm, Node(vm, "Sensors").Children[^1], "  ");
        Line(vm, "Sensors", "new").Command!.Execute(null);
        Type(vm, Node(vm, "Sensors").Children[^1], "Level", keep: false);
        Line(vm, "Sensors", "rename").Command!.Execute(null);
        Type(vm, Node(vm, "Sensors"), "Sensors");

        Assert.Empty(Node(vm, "Sensors").Children);
        Assert.Equal(before, service.SymbolGroupFiles.GetValueOrDefault(Mine));
    }

    [Fact]
    public void WhileArranging_TheGroupMenu_JoinsTheChanges()
    {
        var (vm, _) = New();
        Arrange(vm);
        Line(vm, "Sensors", "rename").Command!.Execute(null);
        Type(vm, Node(vm, "Sensors"), "Probes");
        Assert.Equal(1, vm.Arranging.Changes);
        vm.Arranging.UndoCommand.Execute(null);
        Assert.Contains(vm.Tree.Nodes, n => n.Label == "Sensors");
    }

    [Fact]
    public void TheGroupMenu_SaysWhyNothingCanBeChanged()
    {
        var (vm, service) = New();
        Assert.Equal(["new"], vm.GroupMenu.Of(vm.Tree.Nodes[0]).Select(i => i.Id)); // all symbols: only a group at the top
        service.SymbolGroupFiles["acme"] = service.SymbolGroupFiles["acme"] with { Groups = [Group("dcad/sensors", "ACME sensors")] };
        service.UseSymbolGroups();
        service.Raise();
        Line(vm, "ACME sensors", "rename").Command!.Execute(null);
        Type(vm, Node(vm, "ACME sensors"), "Probes");
        Assert.True(vm.IsError); // ACME stands above

        service.SetReadOnly(Mine, true);
        var only = Assert.Single(vm.GroupMenu.Of(Node(vm, "ACME sensors")));
        Assert.Equal((LibraryStrings.ArrangeNoLibrary, true), (only.Label, only.Command is null));
    }
}
