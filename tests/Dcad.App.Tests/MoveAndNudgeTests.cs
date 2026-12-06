// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.App.Selection;
using Dcad.App.ViewModels;
using Dcad.Canvas.Tools;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Model;
using Dcad.Modules.Schematic.Pages;

namespace Dcad.App.Tests;

/// <summary>U3.3 through the page editor: a drag is one undo step (SE-03), arrows nudge and merge (SE-06).</summary>
public sealed class MoveAndNudgeTests
{
    private static readonly SheetId Page = SheetId.New();
    private static readonly SymbolInstanceId Lamp = SymbolInstanceId.New();
    private static readonly Point2 Start = new(50, 50);

    /// <summary>The lamp's body: a press on its free pin would draw a wire (WR-07).</summary>
    private static readonly Point2 Grab = new(57.5, 50);

    private static readonly Point2 Drop = new(77.5, 60);

    private static (DocumentStore Store, SheetEditorViewModel Editor, Clock Time) NewEditor()
    {
        var device = new Device { Id = DeviceId.New(), Tag = "E1", Parts = DeviceParts.Only(TestParts.Lamp.Id) };
        var store = new DocumentStore(ProjectDocument.Create("Test", DateTimeOffset.UnixEpoch), new CommandContext(TestParts.Catalog));
        store.Execute(new AddDevice(device));
        store.Execute(new AddSheet(new Sheet { Id = Page, Number = 1, Title = "1", PlotFrameId = PlotFrameDefaults.A3LandscapeId }));
        store.Execute(new PlaceSymbol(Page, new SymbolInstance { Id = Lamp, DeviceId = device.Id, Position = Start }));
        var time = new Clock();
        return (store, new SheetEditorViewModel(store, Page, new WireDefaults()) { Time = time }, time);
    }

    private static Point2 Position(DocumentStore store) => store.Current.Sheets[Page].Symbols[Lamp].Position;

    [Fact]
    public void ADrag_IsOneUndoStep()
    {
        var (store, editor, _) = NewEditor();
        var steps = store.UndoSteps.Count;

        editor.PointerDown(Grab);
        editor.PointerMove(new Point2(67.5, 50));
        editor.PointerMove(Drop);
        editor.PointerUp(Drop);

        Assert.Equal(new Point2(70, 60), Position(store));
        Assert.Equal(steps + 1, store.UndoSteps.Count);
        Assert.Equal("Move symbol", store.UndoDescription);
        store.Undo();
        Assert.Equal(Start, Position(store));
    }

    [Fact]
    public void Esc_WhileDragging_MovesNothing_ThenASecondClearsTheSelection()
    {
        var (store, editor, _) = NewEditor();
        editor.PointerDown(Grab);
        editor.PointerMove(Drop);

        editor.Cancel();

        Assert.Null(editor.State.Moving);
        Assert.Single(editor.State.Selected);
        editor.PointerUp(Drop);
        Assert.Equal(Start, Position(store));

        editor.Cancel();
        Assert.Empty(editor.State.Selected);
    }

    [Fact]
    public void TheStatusBar_ShowsHowFarADragGoes()
    {
        var (_, editor, _) = NewEditor();
        editor.PointerDown(Grab);
        editor.PointerMove(Drop);

        Assert.Contains(PageDocumentKind.DeltaText(new Point2(20, 10)), editor.CursorStatus(Drop), StringComparison.Ordinal);
        Assert.Equal(PageCursor.Move, editor.CursorKind);
        Assert.Null(editor.State.Snap); // nothing marks the pointer: what was grabbed lands on the grid
        Assert.Null(editor.State.HoverPin);
        Assert.Null(editor.State.Hover);

        editor.PointerMove(new Point2(71, 61));
        Assert.Null(editor.State.HoverPin);
        Assert.Null(editor.State.Hover);
    }

    /// <summary>The ghost and the targets were built on the old document; a release must not write them.</summary>
    [Fact]
    public void ADocumentChange_WhileDragging_EndsTheDrag()
    {
        var (store, editor, _) = NewEditor();
        editor.PointerDown(Grab);
        editor.PointerMove(Drop);

        store.Execute(new RenameSheet(Page, "Power"));

        Assert.Null(editor.State.Moving);
        Assert.Single(editor.State.Selected);
        editor.PointerUp(Drop);
        Assert.Equal(Start, Position(store));
    }

    [Fact]
    public void HidingTheTab_WhileDragging_EndsTheDrag()
    {
        var (store, editor, _) = NewEditor();
        editor.PointerDown(Grab);
        editor.PointerMove(Drop);

        editor.IsShown = false;

        Assert.Null(editor.State.Moving);
        editor.PointerUp(Drop);
        Assert.Equal(Start, Position(store));
    }

    /// <summary>A delete during a drag leaves nothing to move, and no rejected move on the release.</summary>
    [Fact]
    public void DeletingWhatIsDragged_LeavesNoRejectedMove()
    {
        var (store, editor, _) = NewEditor();
        var messages = new List<string>();
        editor.Message += (_, m) => messages.Add(m.Text);
        editor.PointerDown(Grab);
        editor.PointerMove(Drop);

        store.Execute(new RemoveSymbol(Page, Lamp));
        editor.PointerUp(Drop);

        Assert.Empty(messages);
    }

    [Theory]
    [InlineData(1, 0, ToolModifiers.None, 2.5, 0)]
    [InlineData(-1, 0, ToolModifiers.None, -2.5, 0)]
    [InlineData(0, 1, ToolModifiers.Shift, 0, 25)]
    [InlineData(0, -1, ToolModifiers.Alt, 0, -0.5)]
    public void AnArrow_MovesTheSelection(int dx, int dy, ToolModifiers modifiers, double x, double y)
    {
        var (store, editor, _) = NewEditor();
        editor.State.ReplaceSelection([EntityRef.Of(Lamp)]);

        Assert.True(editor.Nudge(dx, dy, modifiers));

        Assert.Equal(new Point2(Start.X + x, Start.Y + y), Position(store));
    }

    [Fact]
    public void AnArrow_WithNothingToMove_OrWithCtrl_IsNotTaken()
    {
        var (store, editor, _) = NewEditor();

        Assert.False(editor.Nudge(1, 0, ToolModifiers.None));

        editor.State.ReplaceSelection([EntityRef.Of(Lamp)]);
        Assert.False(editor.Nudge(1, 0, ToolModifiers.Ctrl));
        Assert.Equal(Start, Position(store));
    }

    [Fact]
    public void AnArrow_DuringAnotherTool_IsNotTaken()
    {
        var (store, editor, _) = NewEditor();
        editor.State.ReplaceSelection([EntityRef.Of(Lamp)]);
        editor.UseWire();

        Assert.False(editor.Nudge(1, 0, ToolModifiers.None));
        Assert.Equal(Start, Position(store));
    }

    [Fact]
    public void NudgesInARow_UndoAsOne()
    {
        var (store, editor, time) = NewEditor();
        editor.State.ReplaceSelection([EntityRef.Of(Lamp)]);
        var steps = store.UndoSteps.Count;

        for (var i = 0; i < 5; i++)
        {
            editor.Nudge(1, 0, ToolModifiers.None);
            time.Advance(TimeSpan.FromMilliseconds(900));
        }

        Assert.Equal(new Point2(62.5, 50), Position(store));
        Assert.Equal(steps + 1, store.UndoSteps.Count);
        store.Undo();
        Assert.Equal(Start, Position(store));
    }

    [Fact]
    public void ANudgeAfterASecond_IsAStepOfItsOwn()
    {
        var (store, editor, time) = NewEditor();
        editor.State.ReplaceSelection([EntityRef.Of(Lamp)]);
        var steps = store.UndoSteps.Count;

        editor.Nudge(1, 0, ToolModifiers.None);
        time.Advance(TimeSpan.FromMilliseconds(1100));
        editor.Nudge(1, 0, ToolModifiers.None);

        Assert.Equal(steps + 2, store.UndoSteps.Count);
    }

    [Fact]
    public void AnythingBetweenTwoNudges_KeepsThemApart()
    {
        var (store, editor, _) = NewEditor();
        editor.State.ReplaceSelection([EntityRef.Of(Lamp)]);
        var steps = store.UndoSteps.Count;

        editor.Nudge(1, 0, ToolModifiers.None);
        store.Execute(new RenameSheet(Page, "Power"));
        editor.Nudge(1, 0, ToolModifiers.None);

        Assert.Equal(steps + 3, store.UndoSteps.Count);
    }

    /// <summary>There and back removes the step; the next nudge must not join whatever came before it.</summary>
    [Fact]
    public void NudgingThereAndBack_LeavesNoStep_AndTheNextOneJoinsNothing()
    {
        var (store, editor, _) = NewEditor();
        editor.State.ReplaceSelection([EntityRef.Of(Lamp)]);
        var steps = store.UndoSteps.Count;
        var placed = store.UndoDescription;

        editor.Nudge(1, 0, ToolModifiers.None);
        editor.Nudge(-1, 0, ToolModifiers.None);
        Assert.Equal(steps, store.UndoSteps.Count);
        Assert.Equal(placed, store.UndoDescription);

        editor.Nudge(1, 0, ToolModifiers.None);

        Assert.Equal(steps + 1, store.UndoSteps.Count);
        store.Undo();
        Assert.Equal(Start, Position(store));
        Assert.Equal(placed, store.UndoDescription);
    }

    [Fact]
    public void ThePropertiesHeader_SaysWhatIsSelected()
    {
        var symbols = new[] { SymbolInstanceId.New(), SymbolInstanceId.New(), SymbolInstanceId.New() };
        var wires = new[] { WireId.New(), WireId.New() };

        Assert.Equal("3 symbols, 2 wires", Dcad.Modules.Schematic.Properties.SchematicPropertySections.SummaryOf(SelectionSet.Of(wires: wires, symbols: symbols).Items));
        Assert.Equal("3 symbols", Dcad.Modules.Schematic.Properties.SchematicPropertySections.SummaryOf(SelectionSet.Of(symbols: symbols).Items));
        Assert.Equal("2 devices", Dcad.Modules.Schematic.Properties.SchematicPropertySections.SummaryOf(SelectionSet.Of(devices: [DeviceId.New(), DeviceId.New()]).Items));
        Assert.Equal("1 symbol, 1 wire", Dcad.Modules.Schematic.Properties.SchematicPropertySections.SummaryOf(SelectionSet.Of(devices: [DeviceId.New()], wires: [wires[0]], symbols: [symbols[0]]).Items));
        Assert.Null(Dcad.Modules.Schematic.Properties.SchematicPropertySections.SummaryOf(SelectionSet.Of(devices: [DeviceId.New()], symbols: [symbols[0]]).Items));
        Assert.Null(Dcad.Modules.Schematic.Properties.SchematicPropertySections.SummaryOf(SelectionSet.Empty.Items));

        Assert.True(Dcad.Modules.Schematic.Properties.SchematicPropertySections.IsMixed(SelectionSet.Of(wires: wires, symbols: symbols).Items));
        Assert.False(Dcad.Modules.Schematic.Properties.SchematicPropertySections.IsMixed(SelectionSet.Of(symbols: symbols).Items));
        Assert.False(Dcad.Modules.Schematic.Properties.SchematicPropertySections.IsMixed(SelectionSet.Of(devices: [DeviceId.New()], symbols: [symbols[0]]).Items));
    }

    private sealed class Clock : TimeProvider
    {
        private DateTimeOffset _now = DateTimeOffset.UnixEpoch;

        public void Advance(TimeSpan by) => _now += by;

        public override DateTimeOffset GetUtcNow() => _now;
    }
}
