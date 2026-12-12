// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Modules.Library.Catalog;
using Dcad.Modules.Library.PartEditor.Editing;
using Dcad.Modules.Library.PartEditor.Editor;

namespace Dcad.Modules.Library.Tests;

/// <summary>CR-14 slice S4 c: a part and the symbols it draws in one draft (D-82, D-90), functions and shared drawings
/// (D-86), the editor's one selection (D-83).</summary>
public sealed class ComponentEditorTests
{
    private static readonly SymbolRef Lamp = SymbolRef.Parse("dcad.iec/lamp");

    private static LibrarySymbol Symbol(SymbolRef id, string? source, params string[] pins) => new()
    {
        Id = id,
        SourceLibrary = source,
        Graphics = [new CirclePrimitive(new Point2(0, 0), 3)],
        Pins = [.. pins.Select((p, i) => new LibrarySymbolPin(p, new Point2(0, (i * 10) - 5), i == 0 ? Direction.Up : Direction.Down))],
    };

    /// <summary>A 2-pin lamp part drawn by the bundled lamp symbol (pins 1, 2 mapped to P.1, P.2).</summary>
    private static (FakeLibraryService Library, TestHost Host, Part Part) LampSetup()
    {
        var library = Samples.Service();
        var symbol = Symbol(Lamp, "dcad.base", "1", "2");
        var part = Samples.Part("user/lamp-h4", "H4", "Osram", ProductGroupId.Lamp, source: "user.local") with
        {
            Functions = [new PartFunction { Id = "lamp", Type = FunctionTypes.BlackBox, Symbol = Lamp, Points = Dcad.Core.Collections.ValueDictionary.Create([
                new KeyValuePair<string, LocalPinRef>("1", new("P", "1")), new KeyValuePair<string, LocalPinRef>("2", new("P", "2"))]) }],
        };
        library.Catalog = new InMemoryPartCatalog([.. library.Catalog.Parts, part], [symbol]);
        return (library, new TestHost(library), part);
    }

    private static PartEditorViewModel Editor(TestHost host, Part part, string target = "user.local", bool isNew = false)
    {
        var session = new PartEditSession(part, PartEditorOpening.TargetOf(host, target), isNew);
        return new PartEditorViewModel(host, session, (t, id) => PartEditorOpening.IsTaken(host, t, id));
    }

    [Fact]
    public void DrawNew_AddsAnOwnSymbolAndItsRole_InOneStep_ThatUndoRemoves()
    {
        var (_, host, part) = LampSetup();
        var session = new PartEditSession(part with { Functions = [] }, PartEditorOpening.TargetOf(host, "user.local"));
        var id = FunctionEdits.OwnSymbolId(session.Draft, "symbol");

        Assert.True(session.Apply(FunctionEdits.DrawNew("symbol", id, "Lamp")));

        Assert.Equal(SymbolRef.Parse("user.sym/h4"), id);
        Assert.Equal(id, session.Draft.Functions.Single().Symbol);
        Assert.True(session.Symbols.ContainsKey(id));
        session.Undo();
        Assert.Empty(session.Draft.Functions);
        Assert.Empty(session.Symbols);
    }

    [Fact]
    public async Task APartWithAnOwnSymbol_SavesTheSymbolFirst_ToItsLibrary_AndOnlyWhenItChanged()
    {
        var (library, host, part) = LampSetup();
        var session = new PartEditSession(part with { Functions = [] }, PartEditorOpening.TargetOf(host, "user.local"));
        var id = FunctionEdits.OwnSymbolId(session.Draft, "symbol");
        session.Apply(FunctionEdits.DrawNew("symbol", id, "Lamp"));

        var first = await session.SaveAsync();
        session.Apply(PartEdits.Description("Headlamp"));
        await session.SaveAsync();

        Assert.True(first.Succeeded);
        Assert.Equal(1, first.SymbolCount);
        Assert.Equal([("user.local", id)], library.SavedSymbols);
        Assert.Equal(2, library.SavedParts.Count);
        Assert.False(session.IsDirty);
    }

    [Fact]
    public async Task APartWithAnOwnSymbol_SavedToTheProject_IsOneUndoStepOfTheProject()
    {
        var (_, host, part) = LampSetup();
        host.Store = new DocumentStore(ProjectDocument.Create("t", DateTimeOffset.UnixEpoch), CommandContext.Default);
        var session = new PartEditSession(part with { Functions = [] }, PartEditorOpening.TargetOf(host, LibraryIndex.ProjectId), isNew: true);
        var id = FunctionEdits.OwnSymbolId(session.Draft, "symbol");
        session.Apply(FunctionEdits.DrawNew("symbol", id, "Lamp"));

        Assert.True((await session.SaveAsync()).Succeeded);

        Assert.True(host.Store.Current.LocalSymbols.ContainsKey(id));
        Assert.True(host.Store.Current.LocalParts.ContainsKey(part.Id));
        host.Store.Undo();
        Assert.False(host.Store.Current.LocalSymbols.ContainsKey(id));
        Assert.False(host.Store.Current.LocalParts.ContainsKey(part.Id));
    }

    [Fact]
    public void AReadOnlySymbol_ShowsACalmChip_AndMakeAnOwnCopy_GivesThePartItsOwnDrawing_WithTheMapKept()
    {
        var (_, host, part) = LampSetup();
        var editor = Editor(host, part);
        var function = Assert.Single(editor.Functions);
        Assert.Equal(DrawingSource.ReadOnly, function.Source);
        Assert.False(editor.HasBar); // D-96: the normal case is no warning
        Assert.True(editor.HasDrawingChip);
        Assert.True(editor.CanDraw); // the first edit copies it
        Assert.True(Assert.Single(editor.DrawingCards).CanCopy);

        editor.CopyDrawingCommand.Execute(editor.DrawingCards.Single());

        var own = Assert.Single(editor.Functions);
        Assert.Equal(DrawingSource.Own, own.Source);
        Assert.Equal(SymbolRef.Parse("user.sym/h4.lamp"), own.SymbolId);
        Assert.Equal(function.Map.Points, own.Map.Points);
        Assert.False(editor.HasDrawingChip);
        editor.Undo();
        Assert.Equal(Lamp, Assert.Single(editor.Functions).SymbolId);
    }

    [Fact]
    public void APartWithNoFunction_SaysSo_AndTheBarDrawsAFirstOne()
    {
        var (_, host, part) = LampSetup();
        var withPins = Editor(host, part with { Functions = [] });
        Assert.Equal(LibraryStrings.Format(LibraryStrings.BarPinsNoDrawing, 2), withPins.BarText); // D-97: its pins are offered first
        Assert.Equal(LibraryStrings.ActionDrawPinsOneBox, withPins.BarActions[0].Label);

        var editor = Editor(host, part with { Functions = [], ConnectionPoints = [] });
        Assert.Equal(LibraryStrings.BarNoFunction, editor.BarText);

        Assert.Equal([LibraryStrings.ActionDrawNewFunction, LibraryStrings.ActionAddFromSymbol], editor.BarActions.Select(a => a.Label));
        editor.BarActions[0].Command.Execute(null);

        Assert.Equal("symbol", Assert.Single(editor.Functions).Role);
        Assert.Equal(LibraryStrings.BarNoDrawing, editor.BarText);
    }

    [Fact]
    public void APinRow_SelectsThePinWhereItIsDrawn_AndItsPropertiesEditThePart()
    {
        var (_, host, part) = LampSetup();
        var editor = Editor(host, part);

        editor.SelectedPinRow = editor.Pins.Single(r => r.Pin == "2");

        Assert.Equal(EditorSelection.OfPin(new LocalPinRef("P", "2"), "lamp"), editor.Selection);
        var section = Assert.IsType<PinSection>(editor.VisibleSections[0]);
        Assert.Equal([typeof(PinSection), typeof(GeneralSection), typeof(AttributesSection), typeof(ShownTextsSection), typeof(TextStylesSection), typeof(AdvancedSection), typeof(TemplateSection)],
            editor.VisibleSections.Select(v => v.GetType())); // D-99: the selection's card, then the component's
        Assert.False(editor.VisibleSections.OfType<AdvancedSection>().Single().IsExpanded);
        Assert.Contains(ComponentItems.Pin("2"), editor.Interaction.Selected);
        section.Fields.Single(f => f.Key == "pinName").Value = "minus";
        Assert.Equal("minus", editor.Session.Draft.ConnectionPoints[0].Pins[1].Name);
        Assert.Equal(editor.Pins.Single(r => r.Pin == "2"), editor.SelectedPinRow); // the selection outlives the edit
    }

    [Fact]
    public void AClickOnAConnectionPoint_SelectsItsPartPin_ElseTheFunction()
    {
        var (_, host, part) = LampSetup();
        var editor = Editor(host, part);

        editor.CanvasClicked(new Point2(0, 5), tolerance: 0.5);
        Assert.Equal(new LocalPinRef("P", "2"), editor.Selection.Pin);

        editor.CanvasClicked(new Point2(40, 40), tolerance: 0.5);
        Assert.Equal(EditorSelection.Function("lamp"), editor.Selection);
        Assert.IsType<FunctionSection>(editor.VisibleSections[0]);
    }

    [Fact]
    public void AutoMap_TakesEqualIdsFirst_ThenThePartPinsLeft_InOrder()
    {
        var coil = Symbol(SymbolRef.Parse("dcad.iec/relay-coil"), "dcad.base", "A1", "86");
        var relay = Samples.Part("acme/r", "R", "ACME", ProductGroupId.Relay, 0) with
        {
            ConnectionPoints = [new PortDef { Id = "P", Pins = [new PinDef { Id = "85" }, new PinDef { Id = "86" }] }],
        };
        var session = new PartEditSession(relay, new ReadWriteTarget());

        session.Apply(FunctionEdits.UseSymbol("coil", coil));

        var map = session.Draft.Functions.Single().Points;
        Assert.Equal(new LocalPinRef("P", "86"), map["86"]);
        Assert.Equal(new LocalPinRef("P", "85"), map["A1"]);
    }

    [Fact]
    public void ANewOwnSymbol_NeverTakesAnIdAnotherSymbolHolds()
    {
        var (library, host, part) = LampSetup();
        var other = Symbol(SymbolRef.Parse("user.sym/h4"), "user.local", "1"); // another maker's H4 drew it first
        library.Catalog = new InMemoryPartCatalog(library.Catalog.Parts, [.. library.Catalog.Symbols, other]);
        var editor = Editor(host, part with { Functions = [] });

        editor.Run("drawnew");

        Assert.Equal(SymbolRef.Parse("user.sym/h4-2"), editor.Session.Draft.Functions.Single().Symbol);
    }

    [Fact]
    public void SaveAs_GivesTheCopy_ItsOwnCopiesOfTheOwnDrawings_UnderItsIds()
    {
        var (_, host, part) = LampSetup();
        var editor = Editor(host, part with { Functions = [] });
        editor.Run("drawnew");
        var own = editor.Session.Draft.Functions.Single().Drawn();
        editor.Session.Apply(SymbolEdits.Add(editor.Session.Symbols[own], new LinePrimitive(new Point2(0, 0), new Point2(5, 0)), "line"));
        var copy = editor.Session.Draft with { Id = PartId.Parse("user/h4-copy"), Mpn = "H4-copy" };

        var draft = FunctionEdits.OwnCopies(copy, editor.Functions, new HostSymbolLookup(host, editor.Session.Target));

        var map = Assert.Single(draft.Part.Functions);
        Assert.Equal(SymbolRef.Parse("user.sym/h4-copy"), map.Symbol);
        Assert.Equal(editor.Session.Symbols[own].Graphics, draft.Symbols[map.Drawn()].Graphics);
        Assert.Null(draft.Symbols[map.Drawn()].SourceLibrary);
    }

    private sealed class ReadWriteTarget : IPartSaveTarget
    {
        public string Name => "test";

        public bool IsReadOnly => false;

        public PartSaveOutcome Save(Part part, Part? previous, IReadOnlyList<LibrarySymbol> symbols) => new(true, null, part);
    }
}
