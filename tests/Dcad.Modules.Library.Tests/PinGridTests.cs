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
        row.FunctionChoice = PinCells.Functions.Single(c => c.Value == nameof(PinRole.Power));

        var pin = editor.Session.Draft.ConnectionPoints[0].Pins[0];
        Assert.Equal(("plus", PinRole.Power), (pin.Name, pin.Role));
        Assert.Same(row, editor.Pins[0]); // updated in place: a cell keeps its focus
        Assert.Equal("plus", row.Name);
        editor.Undo();
        Assert.Equal(PinRole.Signal, editor.Session.Draft.ConnectionPoints[0].Pins[0].Role);
        Assert.Equal("plus", row.Name);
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

}
