// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Modules.Library.PartEditor.Editing;
using Dcad.Modules.Library.PartEditor.Editor;

namespace Dcad.Modules.Library.Tests;

/// <summary>D-98 (step R5): the pin grid - cells that make named edits, filter, grouping by drawing, drag a pin onto the
/// drawing.</summary>
public sealed class PinGridTests
{
    private static PartEditorViewModel Editor(Part part)
    {
        var host = new TestHost(Samples.Service());
        return new PartEditorViewModel(host, new PartEditSession(part, PartEditorOpening.TargetOf(host, "user.local")));
    }

    private static Part Horn() => Samples.Part("user/horn", "horn-twin", "ACME", ProductGroupId.Motor);

    [Fact]
    public void ACell_IsOneNamedEdit_AndTheRowStaysTheSameObject()
    {
        var editor = Editor(Horn());
        var row = editor.Pins[0];

        row.NameCell = "plus";
        row.FunctionChoice = PinCells.Functions.Single(c => c.Value == nameof(PinFunction.Power));
        row.IoChoice = PinCells.IoKindChoices.Single(c => c.Value == "HS");

        var pin = editor.Session.Draft.ConnectionPoints[0].Pins[0];
        Assert.Equal(("plus", PinFunction.Power, IoKind.HighSideOut), (pin.Name, pin.Function, pin.Io!.Kind));
        Assert.Same(row, editor.Pins[0]); // updated in place: a cell keeps its focus
        Assert.Equal(("plus", "HS"), (row.Name, row.Io));
        editor.Undo();
        Assert.Null(editor.Session.Draft.ConnectionPoints[0].Pins[0].Io);
        Assert.Equal(string.Empty, row.Io);
    }

    [Fact]
    public void ABadNumber_IsRefusedWithAMessage_AndTheCellReadsBack()
    {
        var editor = Editor(Horn());
        var row = editor.Pins[0];

        row.MaxCurrentCell = "ten";

        Assert.True(editor.IsError);
        Assert.Contains("ten", editor.Message, StringComparison.Ordinal);
        Assert.Equal(string.Empty, row.MaxCurrentCell);
        Assert.False(editor.IsDirty);
    }

    [Fact]
    public void TheGrid_Filters_AndGroupsByDrawing_WithThePinsDrawnNowhereLast()
    {
        static PinRow Row(string pin, string name, string drawnIn, bool notDrawn)
        {
            var row = new PinRow("P", pin);
            row.Update(new PinDef { Id = pin, Name = name }, drawnIn, "–", notDrawn);
            return row;
        }

        var rows = new[] { Row("30", "common", "contact", false), Row("85", "coil-", "coil", false), Row("99", "spare", "not drawn", true), Row("86", "coil+", "coil", false) };

        var grouped = PinGrid.Items(rows, null, grouped: true);
        Assert.Equal(["contact · 1", "30", "coil · 2", "85", "86", LibraryStrings.Format(LibraryStrings.PinGroupHeader, LibraryStrings.NotDrawn, 1), "99"],
            grouped.Select(i => i is PinGroupHeader h ? h.Text : ((PinRow)i).Pin));
        Assert.Equal(["85", "86"], PinGrid.Items(rows, "COIL", grouped: false).Cast<PinRow>().Select(r => r.Pin));
    }

    [Fact]
    public void APinDraggedOntoTheDrawing_IsDrawnThereAsThatPin_OnceOnly()
    {
        var editor = Editor(Horn());
        editor.Run("drawnew");
        Assert.True(editor.Pins.All(r => r.NotDrawn));

        Assert.True(editor.PlacePartPinAt(new LocalPinRef("P", "2"), new Point2(10.4, 0.2)));

        var symbol = editor.CurrentFunction!.Symbol!;
        var placed = Assert.Single(symbol.Pins);
        Assert.Equal(("2", new Point2(10, 0)), (placed.Id, placed.Position)); // snapped to the pin grid
        Assert.Equal(new LocalPinRef("P", "2"), editor.CurrentFunction.PartPinOf("2"));
        Assert.Contains(symbol.Graphics, g => g is LinePrimitive { Pin: "2" }); // its stub
        Assert.False(editor.Pins.Single(r => r.Pin == "2").NotDrawn);
        Assert.False(editor.PlacePartPinAt(new LocalPinRef("P", "2"), new Point2(-10, 0))); // drawn already
    }

    [Fact]
    public void ADraggedRow_CarriesItsPin_AndOtherTextIsNoPin()
    {
        var pin = new LocalPinRef("X1", "A.3");

        Assert.Equal(pin, PinDrag.Read(PinDrag.Text(pin)));
        Assert.Null(PinDrag.Read("K1.coil"));
        Assert.Null(PinDrag.Read(null));
    }
}
