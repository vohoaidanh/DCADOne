// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Project;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Core.Validation;
using static Dcad.Core.Tests.Fixture;

namespace Dcad.Core.Tests;

public sealed class DocumentStoreTests
{
    private static AddDevice AddLamp(int n, string tag) => new(NewDevice(n, tag, TestParts.Lamp.Id));

    [Fact]
    public void Describe_NamesTheSteps_ByTheCommandsKeyAndArguments()
    {
        // DP-G4: the shell names a step in the user's language; Core keeps English and says what to look up.
        var store = new DocumentStore(Empty(), Context)
        {
            Describe = c => c.DescriptionKey == nameof(AddDevice) ? $"Thêm thiết bị {c.DescriptionArguments[0]}" : null,
        };
        string? announced = null;
        store.DocumentChanged += (_, e) => announced = e.Description;

        Assert.True(store.Execute(AddLamp(1, "E1")).Succeeded);
        Assert.Equal("Thêm thiết bị E1", store.UndoDescription);
        Assert.Equal("Thêm thiết bị E1", announced);

        Assert.True(store.Execute(new RenameDeviceTag(NewDevice(1, "E1", TestParts.Lamp.Id).Id, "E9")).Succeeded);
        Assert.Equal("Rename device to E9", store.UndoDescription); // no words for it: its own English
        Assert.Equal(["E9"], new RenameDeviceTag(DeviceId.New(), "E9").DescriptionArguments);
        Assert.Empty(new Transaction("x", []).DescriptionKey);
    }

    [Fact]
    public void Execute_UndoRedo_RestoreExactSnapshots()
    {
        var initial = Empty();
        var store = new DocumentStore(initial, Context);
        var events = new List<DocumentChangedEventArgs>();
        store.DocumentChanged += (_, e) => events.Add(e);

        Assert.True(store.Execute(AddLamp(1, "E1")).Succeeded);
        var afterFirst = store.Current;
        Assert.True(store.Execute(AddLamp(2, "E2")).Succeeded);

        Assert.True(store.CanUndo);
        Assert.Equal("Add device E2", store.UndoDescription);
        Assert.True(store.Undo());
        Assert.Same(afterFirst, store.Current);
        Assert.Equal("Add device E2", store.RedoDescription);
        Assert.True(store.Undo());
        Assert.Same(initial, store.Current);
        Assert.False(store.Undo());
        Assert.True(store.Redo());
        Assert.Same(afterFirst, store.Current);

        Assert.Equal(
            [DocumentChangeKind.Execute, DocumentChangeKind.Execute, DocumentChangeKind.Undo, DocumentChangeKind.Undo, DocumentChangeKind.Redo],
            events.Select(e => e.Kind).ToArray());
        Assert.Equal([D(1)], events[0].Changes.Devices.Added.ToArray());
        Assert.Equal([D(2)], events[2].Changes.Devices.Removed.ToArray());
        Assert.Equal("Add device E1", events[4].Description);
        Assert.Same(initial, events[3].After);
        Assert.Same(afterFirst, events[3].Before);
    }

    [Fact]
    public void Execute_NewCommandClearsRedo()
    {
        var store = new DocumentStore(Empty(), Context);
        store.Execute(AddLamp(1, "E1"));
        store.Undo();

        store.Execute(AddLamp(2, "E2"));

        Assert.False(store.CanRedo);
        Assert.Null(store.RedoDescription);
        Assert.False(store.Redo());
    }

    [Fact]
    public void ExecuteMerged_JoinsTheLastUndoStep()
    {
        var initial = Empty();
        var store = new DocumentStore(initial, Context);
        store.Execute(AddLamp(1, "E1"));
        var afterFirst = store.Current;
        store.Execute(AddLamp(2, "E2"));

        Assert.True(store.ExecuteMerged(AddLamp(3, "E3")).Succeeded);

        Assert.Equal(3, store.Current.Devices.Count);
        Assert.Equal("Add device E3", store.UndoDescription);
        Assert.Equal(2, store.UndoSteps.Count);
        store.Undo();
        Assert.Equal(afterFirst, store.Current); // E2 and E3 went in one step
        store.Redo();
        Assert.Equal(3, store.Current.Devices.Count);
    }

    [Fact]
    public void ExecuteMerged_ClearsRedo_AndRaisesTheChangeItMade()
    {
        var store = new DocumentStore(Empty(), Context);
        store.Execute(AddLamp(1, "E1"));
        store.Execute(AddLamp(2, "E2"));
        store.Undo();
        var raised = new List<DocumentChangedEventArgs>();
        store.DocumentChanged += (_, e) => raised.Add(e);
        var before = store.Current;

        store.ExecuteMerged(AddLamp(3, "E3"));

        Assert.False(store.CanRedo);
        var change = Assert.Single(raised);
        Assert.Equal(before, change.Before);
        Assert.Equal(store.Current, change.After);
        Assert.Equal(DocumentChangeKind.Execute, change.Kind);
    }

    [Fact]
    public void ExecuteMerged_WithNoHistory_IsAStepOfItsOwn()
    {
        var initial = Empty();
        var store = new DocumentStore(initial, Context);

        store.ExecuteMerged(AddLamp(1, "E1"));

        Assert.Single(store.UndoSteps);
        store.Undo();
        Assert.Equal(initial, store.Current);
    }

    [Fact]
    public void ExecuteMerged_Rejected_LeavesTheLastStepAlone()
    {
        var store = new DocumentStore(Empty(), Context);
        store.Execute(AddLamp(1, "E1"));
        var before = store.Current;

        Assert.False(store.ExecuteMerged(AddLamp(1, "E1")).Succeeded);

        Assert.Equal(before, store.Current);
        Assert.Equal("Add device E1", store.UndoDescription);
    }

    [Fact]
    public void ExecuteMerged_BackToWhereTheStepBegan_LeavesNoStep()
    {
        var initial = Empty().Run(AddLamp(1, "E1"));
        var store = new DocumentStore(initial, Context);
        store.Execute(new RenameDeviceTag(D(1), "E2"));

        store.ExecuteMerged(new RenameDeviceTag(D(1), "E1"));

        Assert.Equal(initial, store.Current);
        Assert.False(store.CanUndo);
    }

    [Fact]
    public void Execute_RejectedCommand_LeavesStoreUntouched()
    {
        var store = new DocumentStore(Empty(), Context);
        store.Execute(AddLamp(1, "E1"));
        var before = store.Current;
        var raised = false;
        store.DocumentChanged += (_, _) => raised = true;

        var result = store.Execute(AddLamp(2, "e1"));

        Assert.False(result.Succeeded);
        Assert.Same(before, store.Current);
        Assert.False(raised);
        Assert.Equal("Add device E1", store.UndoDescription);
    }

    [Fact]
    public void Execute_CommandWithoutChanges_AddsNoHistory()
    {
        var store = new DocumentStore(SampleProject.Build(), Context);

        var result = store.Execute(new MoveSymbols(S(1), [Sym(1)], Point2.Origin));

        Assert.True(result.Succeeded);
        Assert.False(store.CanUndo);
    }

    [Fact]
    public void UndoLimit_DropsOldestEntries()
    {
        var store = new DocumentStore(Empty(), Context, undoLimit: 2);
        for (var i = 1; i <= 3; i++)
        {
            store.Execute(AddLamp(i, $"E{i}"));
        }

        Assert.True(store.Undo());
        Assert.True(store.Undo());
        Assert.False(store.Undo());
        Assert.Single(store.Current.Devices);
        Assert.Equal(2, store.UndoLimit);
        Assert.Same(Context, store.Context);
    }

    [Fact]
    public void Constructor_ValidatesArguments()
    {
        Assert.Throws<ArgumentNullException>(() => new DocumentStore(null!, Context));
        Assert.Throws<ArgumentNullException>(() => new DocumentStore(Empty(), null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => new DocumentStore(Empty(), Context, 0));
        Assert.Throws<ArgumentNullException>(() => new DocumentStore(Empty(), Context).Execute(null!));
    }

    [Fact]
    public void Transaction_IsOneUndoStep_AndAtomic()
    {
        var store = new DocumentStore(Empty(), Context);
        var transaction = new Transaction("Add lamps", [AddLamp(1, "E1"), AddLamp(2, "E2")]);

        Assert.True(store.Execute(transaction).Succeeded);
        Assert.Equal(2, store.Current.Devices.Count);
        Assert.Equal("Add lamps", store.UndoDescription);
        store.Undo();
        Assert.Empty(store.Current.Devices);

        var failing = new Transaction("Add twice", [AddLamp(1, "E1"), AddLamp(1, "E1")]);
        var result = store.Execute(failing);
        Assert.False(result.Succeeded);
        Assert.Equal("DEVICE_ALREADY_EXISTS", result.Errors[0].Code);
        Assert.Empty(store.Current.Devices);

        var invalidAtEnd = new Transaction("Duplicate tags", [AddLamp(1, "E1"), AddLamp(2, "E1")]);
        Assert.Contains(store.Execute(invalidAtEnd).Errors, e => e.Code == "DEVICE_TAG_DUPLICATE");
        Assert.Equal(2, invalidAtEnd.Commands.Count);
    }

    [Fact]
    public void Transaction_RunsForeignCommandsThroughApply()
    {
        var foreign = new ForeignCommand();
        var transaction = new Transaction("Mixed", [AddLamp(1, "E1"), foreign]);

        var result = transaction.Apply(Empty(), Context);

        Assert.True(result.Succeeded);
        Assert.Equal("Renamed by plugin", result.Document!.Meta.Name);
    }

    [Fact]
    public void ChangeSet_ReportsExtensionFileChangesAsProjectChanges()
    {
        var before = SampleProject.Build();
        var after = before with { ExtFiles = before.ExtFiles.Add("acme.panel/rails.json", "[]") };

        Assert.True(ChangeSet.Compute(before, after).ProjectChanged);
        Assert.False(ChangeSet.Compute(before, before).ProjectChanged);
    }

    [Fact]
    public void ChangeSet_ReportsModifiedEntitiesAndProjectChanges()
    {
        var before = SampleProject.Build();
        var after = before
            .Run(new RenameDeviceTag(D(SampleProject.Lamp1), "E10"))
            .Run(new AddLocation(new Location("trailer", "Trailer")));

        var changes = ChangeSet.Compute(before, after);

        Assert.Equal([D(SampleProject.Lamp1)], changes.Devices.Modified.ToArray());
        Assert.True(changes.ProjectChanged);
        Assert.False(changes.IsEmpty);
        Assert.True(changes.Wires.IsEmpty);
        Assert.True(ChangeSet.Compute(before, before).IsEmpty);
    }

    [Fact]
    public void Execute_ValidatesAForeignCommand_LikeABuiltInOne()
    {
        // A plugin's own IDocumentCommand (not a DocumentCommand) must not slip an invariant violation into the store:
        // an orphan topology would otherwise only surface when saving fails.
        var store = new DocumentStore(Empty(), Context);
        var orphan = TopologyId.New();

        var result = store.Execute(new DelegateCommand(d => d with { Topologies = d.Topologies.Add(orphan, new Topology { Id = orphan }) }));

        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, e => e.Code == "TOPOLOGY_ORPHAN");
        Assert.Empty(store.Current.Topologies);
        Assert.False(store.CanUndo);
    }

    [Fact]
    public void Execute_AcceptsAValidForeignCommand()
    {
        var store = new DocumentStore(Empty(), Context);

        Assert.True(store.Execute(new ForeignCommand()).Succeeded);
        Assert.Equal("Renamed by plugin", store.Current.Meta.Name);
        Assert.Equal("Plugin command", store.UndoDescription);
    }

    [Fact]
    public void CommandResult_FailureRequiresErrors()
    {
        Assert.Throws<ArgumentException>(() => CommandResult.Failure([]));
        Assert.Throws<ArgumentNullException>(() => CommandResult.Success(null!));
        Assert.Equal("Success", CommandResult.Success(Empty()).ToString());
        Assert.StartsWith("Failure: X [s] m", CommandResult.Failure("X", "m", "s").ToString(), StringComparison.Ordinal);
    }

    private sealed class DelegateCommand(Func<ProjectDocument, ProjectDocument> change) : IDocumentCommand
    {
        public string Description => "Plugin change";

        public CommandResult Apply(ProjectDocument document, CommandContext context) => CommandResult.Success(change(document));
    }

    [Fact]
    public void Steps_ListTheHistory_NextToBeUndoneOrRedoneFirst()
    {
        var store = new DocumentStore(Empty(), Context);
        Assert.Empty(store.UndoSteps);
        Assert.Empty(store.RedoSteps);

        store.Execute(AddLamp(1, "E1"));
        store.Execute(AddLamp(2, "E2"));
        store.Execute(AddLamp(3, "E3"));
        store.Undo();
        store.Undo();

        Assert.Equal(["Add device E1"], store.UndoSteps);
        Assert.Equal(["Add device E2", "Add device E3"], store.RedoSteps);
    }

    [Fact]
    public void UndoOfSeveralSteps_ReachesTheSameSnapshot_WithOneChange()
    {
        var initial = Empty();
        var store = new DocumentStore(initial, Context);
        store.Execute(AddLamp(1, "E1"));
        var afterFirst = store.Current;
        store.Execute(AddLamp(2, "E2"));
        store.Execute(AddLamp(3, "E3"));
        var last = store.Current;
        var events = new List<DocumentChangedEventArgs>();
        store.DocumentChanged += (_, e) => events.Add(e);

        Assert.Equal(2, store.Undo(2));

        Assert.Same(afterFirst, store.Current);
        var change = Assert.Single(events);
        Assert.Equal(DocumentChangeKind.Undo, change.Kind);
        Assert.Same(last, change.Before);
        Assert.Same(afterFirst, change.After);
        Assert.Equal(["Add device E1"], store.UndoSteps);
        Assert.Equal(["Add device E2", "Add device E3"], store.RedoSteps); // the same order as undoing one at a time

        events.Clear();
        Assert.Equal(2, store.Redo(2));

        Assert.Same(last, store.Current);
        Assert.Equal(DocumentChangeKind.Redo, Assert.Single(events).Kind);
        Assert.Empty(store.RedoSteps);
    }

    [Fact]
    public void SeveralSteps_StopAtTheEndOfTheHistory_AndNothingToDoStaysSilent()
    {
        var initial = Empty();
        var store = new DocumentStore(initial, Context);
        store.Execute(AddLamp(1, "E1"));
        var events = new List<DocumentChangedEventArgs>();
        store.DocumentChanged += (_, e) => events.Add(e);

        Assert.Equal(1, store.Undo(5));
        Assert.Same(initial, store.Current);
        Assert.Single(events);

        events.Clear();
        Assert.Equal(0, store.Undo(5));
        Assert.Empty(events);

        Assert.Throws<ArgumentOutOfRangeException>(() => store.Undo(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => store.Redo(-1));
    }

    private sealed class ForeignCommand : IDocumentCommand
    {
        public string Description => "Plugin command";

        public CommandResult Apply(ProjectDocument document, CommandContext context) =>
            CommandResult.Success(document with { Meta = document.Meta with { Name = "Renamed by plugin" } });
    }
}
