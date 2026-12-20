// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Drawing;
using Dcad.Modules.Library.PartEditor.Editing;
using Dcad.Modules.Library.PartEditor.Editor;

namespace Dcad.Modules.Library.Tests;

/// <summary>CR-52 b: the New symbol dialog, the points a symbol's type needs, and the type that can be changed.</summary>
public sealed class NewSymbolTests
{
    private static readonly FunctionDefinition Coil = Samples.Blocks[0];

    private static readonly FunctionDefinition Changeover = Samples.Blocks[1];

    private static readonly FunctionDefinition Supply = new() { Id = FunctionTypeId.Parse("acme/supply"), Points = ["L+", "M", "PE"], Optional = ["PE"] };

    private static readonly LibrarySymbol CoilSymbol = new()
    {
        Id = SymbolRef.Parse("dcad.iec/relay-coil"),
        Function = Coil.Id,
        Names = ValueDictionary<string, string>.Empty.SetItem("en", "Relay coil"),
        Graphics = [new RectanglePrimitive(new Point2(2.5, -2.5), new Point2(12.5, 2.5)), new LinePrimitive(new Point2(0, 0), new Point2(2.5, 0)) { Pin = "A1" }],
        Pins = [new LibrarySymbolPin("A1", new Point2(0, 0), Direction.Left), new LibrarySymbolPin("A2", new Point2(15, 0), Direction.Right)],
    };

    private static (TestHost Host, FakeLibraryService Library) Host()
    {
        var library = Samples.Service();
        library.Catalog = new InMemoryPartCatalog(library.Catalog.Parts, [CoilSymbol], functionTypes: [.. Samples.Blocks, Supply]);
        return (new TestHost(library), library);
    }

    private static SymbolStartCard Card(NewSymbolViewModel dialog, SymbolStart start) => dialog.Starts.Single(c => c.Start == start);

    private static PartEditorViewModel Editor(TestHost host, LibrarySymbol symbol, string target = "user.local") =>
        new(host, SymbolMode.Session(symbol, PartEditorOpening.SymbolTargetOf(host, target), id => FunctionTypes.Find(host.Library.Catalog, id), isNew: true))
        {
            ConfirmSave = _ => Task.FromResult(true),
        };

    private static void Click(PartEditorViewModel editor, double x, double y)
    {
        editor.PointerPressed(new Point2(x, y), ToolModifiers.None, 1, 0.5);
        editor.PointerReleased(new Point2(x, y), ToolModifiers.None);
    }

    private static LibrarySymbol Drawn(PartEditorViewModel editor) => editor.CurrentFunction!.Symbol!;

    [Fact]
    public void Dialog_AsksWhatTheSymbolDraws_AndOffersTheSymbolsOfThatType()
    {
        var (host, _) = Host();
        var dialog = new NewSymbolViewModel(host) { Name = "Hydraulic valve" };

        Assert.Null(dialog.SelectedType);
        Assert.Equal(LibraryStrings.SymbolToDoType, dialog.ToDo);
        Assert.False(dialog.DrawCommand.CanExecute(null));

        dialog.SelectedType = dialog.Types.Single(t => t.Type.Id == Coil.Id);
        Assert.Equal(SymbolStart.Symbol, dialog.Start);
        Assert.Equal(CoilSymbol.Id, Assert.Single(dialog.Drawings).Symbol.Id);
        Assert.Null(dialog.ToDo);
        Assert.NotNull(dialog.Preview);

        // A type no symbol draws yet starts as a box with its points.
        dialog.SelectedType = dialog.Types.Single(t => t.Type.Id == Changeover.Id);
        Assert.Equal(SymbolStart.Box, dialog.Start);
        Assert.Empty(dialog.Drawings);
    }

    [Fact]
    public void Dialog_MakesTheSymbolOfTheChosenType_WithAnIdFromItsName_ForTheEditorToOpen()
    {
        var (host, _) = Host();
        var dialog = new NewSymbolViewModel(host) { Name = "Van điện từ thuỷ lực" };
        dialog.SelectedType = dialog.Types.Single(t => t.Type.Id == Coil.Id);
        Assert.Equal("user.sym/van-dien-tu-thuy-luc", dialog.IdText);

        dialog.DrawCommand.Execute(null);

        var (symbol, target) = dialog.Result!.Value;
        Assert.Equal("user.local", target);
        Assert.Equal(Coil.Id, symbol.Function);
        Assert.Equal("Van điện từ thuỷ lực", symbol.Names.Values.Single());
        Assert.Equal(CoilSymbol.Graphics, symbol.Graphics);
        Assert.Equal(["A1", "A2"], symbol.Pins.Select(p => p.Id));
    }

    [Fact]
    public void IdFromAName_IsFree_AndNeverEmpty()
    {
        Assert.Equal("user.sym/coil-3", SymbolStarts.IdFor(" Coil ", id => id.Value is "user.sym/coil" or "user.sym/coil-2")!.Value.Value);
        Assert.Null(SymbolStarts.IdFor(" … ", _ => false));
    }

    [Fact]
    public async Task Dialog_TakesADrawingOfAnotherType_AndGivesItsPinsTheNamesOfThisOne()
    {
        var (host, _) = Host();
        var dialog = new NewSymbolViewModel(host) { Name = "Supply", PickSymbol = _ => Task.FromResult<LibrarySymbol?>(CoilSymbol) };
        dialog.SelectedType = dialog.Types.Single(t => t.Type.Id == Supply.Id);
        dialog.ChooseStartCommand.Execute(Card(dialog, SymbolStart.Symbol));
        Assert.Equal(LibraryStrings.SymbolToDoDrawing, dialog.ToDo);

        await dialog.ChooseOtherCommand.ExecuteAsync(null);
        dialog.DrawCommand.Execute(null);

        var symbol = dialog.Result!.Value.Symbol;
        Assert.Equal(["L+", "M"], symbol.Pins.Select(p => p.Id));
        Assert.Equal("L+", symbol.Graphics.Single(g => g.Pin is not null).Pin); // the stub goes with its pin
    }

    [Fact]
    public void Dialog_StartsFromAFile_OnceItIsRead()
    {
        var (host, _) = Host();
        var dialog = new NewSymbolViewModel(host) { Name = "Logo valve" };
        dialog.SelectedType = dialog.Types.Single(t => t.Type.Id == Coil.Id);
        dialog.ChooseStartCommand.Execute(Card(dialog, SymbolStart.File));
        Assert.Equal(LibraryStrings.SymbolToDoFile, dialog.ToDo);

        dialog.UseFile("a.svg", Encoding.UTF8.GetBytes("<svg xmlns='http://www.w3.org/2000/svg'><rect x='0' y='0' width='20' height='10'/></svg>"));

        Assert.Null(dialog.ToDo);
        dialog.DrawCommand.Execute(null);
        Assert.Single(dialog.Result!.Value.Symbol.Graphics);
        Assert.Empty(dialog.Result!.Value.Symbol.Pins);
    }

    [Fact]
    public void Dialog_DuplicatingASymbol_KeepsItsTypeNameAndDrawing_UnderAFreeId()
    {
        var (host, _) = Host();
        var dialog = new NewSymbolViewModel(host, CoilSymbol);

        Assert.Equal(Coil.Id, dialog.SelectedType!.Type.Id);
        Assert.Equal("user.sym/relay-coil", dialog.IdText);
        Assert.True(dialog.DrawCommand.CanExecute(null));
    }

    [Fact]
    public void Box_HasTheTypesPointsOnTheGrid_HalfOnEachSide()
    {
        var blank = SymbolStarts.Blank(SymbolRef.Parse("user.sym/x"), "en", "X", Supply);

        var box = SymbolStarts.Box(blank, Supply, pins: 9);
        var free = SymbolStarts.Box(blank, FunctionTypes.BuiltIn.Single(t => t.Id == FunctionTypes.BlackBox), pins: 5);

        Assert.Equal(["L+", "M", "PE"], box.Pins.Select(p => p.Id));
        Assert.Equal([Direction.Left, Direction.Left, Direction.Right], box.Pins.Select(p => p.Outward));
        Assert.True(box.Pins.Single(p => p.Id == "PE").Optional);
        Assert.Equal(new Point2(0, 0), box.Pins[0].Position);
        Assert.Equal(5, free.Pins.Count);
        Assert.All(box.Pins.Concat(free.Pins), p => Assert.Equal((0, 0), (p.Position.X % 2.5, p.Position.Y % 2.5)));
        Assert.Empty(SymbolValidator.Validate(box));
    }

    [Fact]
    public void Editor_ListsThePointsTheTypeNeeds_AndThePinToolGivesTheirNames_UntilAllAreDrawn()
    {
        var (host, _) = Host();
        var editor = Editor(host, SymbolStarts.Blank(SymbolRef.Parse("user.sym/valve"), "en", "Valve", Coil));
        Assert.Equal([("A1", SymbolPointState.Missing), ("A2", SymbolPointState.Missing)], editor.Points.Select(p => (p.Name, p.State)));
        Assert.Equal(LibraryStrings.Format(LibraryStrings.PointsMissing, "A1, A2"), editor.PointsStatus);

        editor.ChoosePointCommand.Execute(editor.Points[1]); // A2 first
        Click(editor, 10, 0);
        Assert.Equal(["A2"], Drawn(editor).Pins.Select(p => p.Id));
        Click(editor, -10, 0); // the tool goes on with what is left
        Assert.Equal(["A2", "A1"], Drawn(editor).Pins.Select(p => p.Id));

        Assert.Equal(PartEditorViewModel.SelectTool, editor.ActiveTool);
        Assert.True(editor.ArePointsComplete);
        Assert.Empty(editor.Checks);
        editor.KeyPressed("N", ToolModifiers.None); // a coil has no third point
        Assert.Equal(PartEditorViewModel.SelectTool, editor.ActiveTool);
        Assert.False(editor.CanAddPoint);
    }

    [Fact]
    public void Editor_APointIsDraggedFromTheListOntoTheDrawing()
    {
        var (host, _) = Host();
        var editor = Editor(host, SymbolStarts.Blank(SymbolRef.Parse("user.sym/valve"), "en", "Valve", Coil));
        var text = editor.DragTextOf(editor.Points.Single(p => p.Name == "A2"));

        Assert.True(editor.PointDragOver(text, new Point2(4, 1)));
        Assert.False(editor.PointDragOver("something else", new Point2(4, 1)));
        Assert.True(editor.PointDropped(text, new Point2(5.4, 0.3)));

        Assert.Equal(new Point2(5, 0), Assert.Single(Drawn(editor).Pins).Position);
        Assert.Null(editor.DragTextOf(editor.Points.Single(p => p.Name == "A2"))); // drawn: nothing to drag
        Assert.False(editor.PointDropped(text, new Point2(0, 0)));
    }

    [Fact]
    public void Editor_ChangesWhatTheSymbolDraws_ThePinsTakeTheNewNames_InOneStep()
    {
        var (host, _) = Host();
        var black = CoilSymbol with
        {
            Id = SymbolRef.Parse("user.sym/valve"),
            Function = null,
            Pins = [new LibrarySymbolPin("1", new Point2(0, 0), Direction.Left), new LibrarySymbolPin("2", new Point2(15, 0), Direction.Right)],
            Graphics = [new LinePrimitive(new Point2(0, 0), new Point2(2.5, 0)) { Pin = "1" }],
        };
        var editor = Editor(host, black);
        var type = editor.VisibleSections.OfType<SymbolSection>().Single().Fields.Single(f => f.Key == "functionType");
        Assert.True(type.IsChoice);

        type.SelectedChoice = type.Choices!.Single(c => c.Value == "dcad/coil");

        Assert.Equal(Coil.Id, Drawn(editor).Function);
        Assert.Equal(["A1", "A2"], Drawn(editor).Pins.Select(p => p.Id));
        Assert.Equal("A1", Drawn(editor).Graphics[0].Pin);
        Assert.Equal(["A1", "A2"], editor.Functions[0].Map.Points.Keys.Order());
        Assert.True(editor.ArePointsComplete);

        editor.Undo();
        Assert.Null(Drawn(editor).Function);
        Assert.Equal(["1", "2"], Drawn(editor).Pins.Select(p => p.Id));
    }

    [Fact]
    public async Task Editor_WillNotSaveAnotherType_WhileAPartDrawsTheOldOneWithIt()
    {
        var (host, library) = Host();
        var mine = CoilSymbol with { Id = SymbolRef.Parse("user.sym/coil"), SourceLibrary = "user.local" };
        var part = Samples.Part("acme/k1", "K1", "ACME", ProductGroupId.Relay, source: "user.local") with
        {
            Functions =
            [
                new PartFunction
                {
                    Id = "coil", Type = Coil.Id, Symbol = mine.Id,
                    Points = ValueDictionary<string, LocalPinRef>.Empty.SetItem("A1", new("P", "1")).SetItem("A2", new("P", "2")),
                },
            ],
        };
        library.Catalog = new InMemoryPartCatalog([part], [mine], functionTypes: [.. Samples.Blocks, Supply]);
        var editor = new PartEditorViewModel(host, PartEditorOpening.OpenSymbol(host, "user.local|user.sym/coil")) { ConfirmSave = _ => Task.FromResult(true) };

        editor.Session.Apply(SymbolEdits.Type(Supply));

        Assert.False(await editor.SaveAsync());
        Assert.Equal(LibraryStrings.Format(LibraryStrings.SymbolTypeUsed, "K1"), editor.Message);
        Assert.Empty(library.SavedSymbols);
    }

    [Fact]
    public void Editor_APinsFields_SayWhichPointItIs_AndAPointTakenAlreadyChangesPlaces()
    {
        var (host, _) = Host();
        var editor = Editor(host, CoilSymbol with { Id = SymbolRef.Parse("user.sym/coil") });
        Click(editor, 0, 0);
        var fields = editor.VisibleSections.OfType<SymbolPointSection>().Single().Fields;

        fields.Single(f => f.Key == "pins").Value = "A2";

        Assert.Equal(["A2", "A1"], Drawn(editor).Pins.Select(p => p.Id));
        Assert.Equal("A2", Drawn(editor).Graphics[1].Pin);
        fields = editor.VisibleSections.OfType<SymbolPointSection>().Single().Fields; // it stays selected
        fields.Single(f => f.Key == "direction").Value = nameof(Direction.Up);
        Assert.Equal(Direction.Up, Drawn(editor).Pins[0].Outward);
        Assert.Equal(new Point2(0, -2.5), Assert.IsType<LinePrimitive>(Drawn(editor).Graphics[1]).To); // the stub turned with it
        fields.Single(f => f.Key == "x").Value = "4,9";
        Assert.Equal(new Point2(5, 0), Drawn(editor).Pins[0].Position);
    }

    [Fact]
    public async Task AHalfDrawnSymbol_IsSaved_AndSaysWhatIsMissing()
    {
        var (host, library) = Host();
        var editor = Editor(host, SymbolStarts.Blank(SymbolRef.Parse("user.sym/valve"), "en", "Valve", Coil));
        editor.ChoosePointCommand.Execute(editor.Points[0]);
        Click(editor, 0, 0);

        Assert.Equal(LibraryStrings.Format(LibraryStrings.CheckPointsMissing, "A2"), Assert.Single(editor.Checks).Message);
        Assert.True(await editor.SaveAsync());
        Assert.Single(library.SavedSymbols);
    }

    [Fact]
    public void ThePinRow_StopsAtTheLastPoint()
    {
        var symbol = SymbolStarts.Blank(SymbolRef.Parse("user.sym/valve"), "en", "Valve", Supply);

        Assert.Equal([("L+", false), ("M", false), ("PE", true)], SymbolPoints.NextMany(symbol, Supply, 9));
    }
}
