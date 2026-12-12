// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Modules.Library.PartEditor.Editing;
using Dcad.Modules.Library.PartEditor.Editor;

namespace Dcad.Modules.Library.Tests;

/// <summary>D-97 (step R7): a part with pins and no drawing is offered its drawings - one box, one per I/O group, one per
/// port - each a function of its own, in one step.</summary>
public sealed class PinGroupDrawingTests
{
    /// <summary>A small controller: supply and ground, three inputs, three outputs, a CAN pair, one pin not connected,
    /// one plain signal; the bus pair on a second port.</summary>
    private static Part Controller()
    {
        // A pin's group is its role and direction (an ECU's channel kinds are its functions', ADR 0023 §8).
        static PinDef Pin(string id, PinRole function = PinRole.Signal, PinDirection direction = PinDirection.Passive) =>
            new() { Id = id, Role = function, Direction = direction };

        return Samples.Part("acme/ecu-12", "ECU-12", "ACME", ProductGroupId.Parse("controller"), pins: 0) with
        {
            ConnectionPoints =
            [
                new PortDef
                {
                    Id = "A",
                    Pins =
                    [
                        Pin("1", PinRole.Power), Pin("2", PinRole.Ground),
                        Pin("3", direction: PinDirection.In), Pin("4", direction: PinDirection.In), Pin("5", direction: PinDirection.In),
                        Pin("6", direction: PinDirection.Out), Pin("7", direction: PinDirection.Out), Pin("8", direction: PinDirection.Out),
                        Pin("9", PinRole.NotConnected), Pin("10"),
                    ],
                },
                new PortDef { Id = "B", Pins = [Pin("1", PinRole.CanH), Pin("2", PinRole.CanL)] },
            ],
        };
    }

    private static PartEditorViewModel Editor(Part part)
    {
        var host = new TestHost(Samples.Service());
        return new PartEditorViewModel(host, new PartEditSession(part, PartEditorOpening.TargetOf(host, "user.local")));
    }

    [Fact]
    public void D97_APinMovesBetweenGeneratedDrawings_BothBoxesRedrawn_InOneStep()
    {
        var editor = Editor(Controller());
        editor.DrawPins(PinGrouping.ByIoGroup);
        var plain = new LocalPinRef("A", "10"); // in "other"
        editor.SelectedGridItem = editor.Pins.Single(p => p.Ref == plain);
        Assert.Contains(editor.MoveTargets, t => t.Label == "inputs");
        Assert.DoesNotContain(editor.MoveTargets, t => t.Label == "other");

        editor.MovePinTo(plain, "inputs");

        var maps = editor.Session.State.Part.Functions.ToDictionary(m => m.Id);
        Assert.Contains(plain, maps["inputs"].Points.Values);
        Assert.Empty(maps["other"].Points);
        var inputs = editor.Session.State.Symbols[maps["inputs"].Drawn()];
        Assert.True(BoxDrawing.IsBox(editor.Session.State, maps["inputs"]));
        Assert.Equal(4, inputs.Pins.Count);
        Assert.Equal(4, inputs.Graphics.OfType<TextPrimitive>().Count());

        editor.Undo(); // one step
        Assert.Contains(plain, editor.Session.State.Part.Functions.Single(m => m.Id == "other").Points.Values);
    }

    [Fact]
    public void D97_ABoxTheUserDrewOn_KeepsWhatWasAdded_WhenAPinMoves()
    {
        var editor = Editor(Controller());
        editor.DrawPins(PinGrouping.ByIoGroup);
        var maps = editor.Session.State.Part.Functions.ToDictionary(m => m.Id);
        var other = editor.Session.State.Symbols[maps["other"].Drawn()];
        var logo = new TextPrimitive(new Point2(0, 20), "LOGO", 2.5);
        Assert.True(editor.Session.Apply(new ComponentEdit("logo", d => d.WithSymbol(other with { Graphics = [.. other.Graphics, logo] }))));
        Assert.False(BoxDrawing.IsBox(editor.Session.State, maps["other"]));

        editor.MovePinTo(new LocalPinRef("A", "10"), "inputs");

        var after = editor.Session.State.Symbols[maps["other"].Drawn()];
        Assert.Contains(logo, after.Graphics); // not drawn again: only the point and its stub went
        Assert.DoesNotContain(new LocalPinRef("A", "10"), editor.Session.State.Part.Functions.Single(m => m.Id == "other").Points.Values);
    }

    [Fact]
    public void D97_ADrawingTwoRolesShare_TakesNoMovedPin()
    {
        var editor = Editor(Controller());
        editor.DrawPins(PinGrouping.ByIoGroup);
        var other = editor.Session.State.Part.Functions.Single(m => m.Id == "other");
        Assert.True(editor.Session.Apply(new ComponentEdit("share", d => FunctionEdits.WithMap(d, other with { Id = "other-copy" }))));
        var plain = new LocalPinRef("A", "10");
        editor.SelectedGridItem = editor.Pins.Single(p => p.Ref == plain);
        Assert.Empty(editor.MoveTargets); // its drawing is drawn by two roles

        var before = editor.Session.State;
        Assert.False(editor.Session.Apply(BoxDrawing.MovePin(plain, "inputs")));
        Assert.Same(before, editor.Session.State);
    }

    [Fact]
    public void ByIoGroup_GivesPowerInputsOutputsBusAndOther_AndLeavesThePinNotConnectedOut()
    {
        var groups = BoxDrawing.Groups(Controller(), PinGrouping.ByIoGroup);

        Assert.Equal(["power", "inputs", "outputs", "bus", "other"], groups.Select(g => g.Role));
        Assert.Equal([2, 3, 3, 2, 1], groups.Select(g => g.Pins.Count));
        Assert.DoesNotContain(groups.SelectMany(g => g.Pins), p => p.Ref == new LocalPinRef("A", "9"));
        Assert.Equal(["A", "B"], BoxDrawing.Groups(Controller(), PinGrouping.ByPort).Select(g => g.Role));
        Assert.Equal(12, Assert.Single(BoxDrawing.Groups(Controller(), PinGrouping.OneBox)).Pins.Count);
    }

    [Fact]
    public void DrawPins_ByIoGroup_MakesOneOwnDrawingPerGroup_InOneUndoStep()
    {
        var editor = Editor(Controller());
        Assert.Null(editor.CurrentFunction);
        Assert.True(editor.HasBar); // D-97: the pins are offered a drawing
        Assert.Contains(editor.BarActions, a => a.Label == LibraryStrings.Format(LibraryStrings.ActionDrawPinsByGroup, 5));

        editor.DrawPins(PinGrouping.ByIoGroup);

        Assert.Equal(["power", "inputs", "outputs", "bus", "other"], editor.Functions.Select(f => f.Role));
        Assert.All(editor.Functions, f => Assert.Equal(DrawingSource.Own, f.Source));
        var outputs = editor.Functions.Single(f => f.Role == "outputs");
        Assert.Equal(3, outputs.Symbol!.Pins.Count);
        Assert.All(outputs.Symbol.Pins, p => Assert.Equal(Direction.Right, p.Outward)); // outputs on the right
        Assert.Equal(new LocalPinRef("B", "1"), editor.Functions.Single(f => f.Role == "bus").PartPinOf("B.1")); // pin 1 is on both ports
        Assert.Equal(1, editor.Pins.Count(r => r.NotDrawn)); // only the pin not connected
        Assert.Equal(5, editor.Functions.Select(f => f.SymbolId).Distinct().Count());

        editor.Undo();
        Assert.Empty(editor.Functions);
    }

    [Fact]
    public void DrawPins_OneBox_IsTheBoxOfEveryPin()
    {
        var editor = Editor(Controller());

        editor.DrawPins(PinGrouping.OneBox);

        var box = Assert.Single(editor.Functions);
        Assert.Equal(12, box.Symbol!.Pins.Count);
        Assert.DoesNotContain(editor.Pins, r => r.NotDrawn);
    }
}
