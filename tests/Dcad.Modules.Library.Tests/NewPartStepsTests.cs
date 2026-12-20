// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Modules.Library.Catalog;
using Dcad.Modules.Library.PartEditor.Editor;

namespace Dcad.Modules.Library.Tests;

/// <summary>CR-52 c: New part in three steps - the kind, its pieces with their drawings and pins, its number and library.</summary>
public sealed class NewPartStepsTests
{
    private static readonly FunctionTypeId CoilType = FunctionTypeId.Parse("dcad/coil");

    private static readonly FunctionTypeId ChangeoverType = FunctionTypeId.Parse("dcad/contact-co");

    private static readonly FunctionDefinition Battery = new() { Id = FunctionTypeId.Parse("dcad/battery"), Points = ["+", "-"], Names = ValueDictionary<string, string>.Empty.SetItem("en", "Battery") };

    private static LibrarySymbol Symbol(string id, FunctionTypeId type, params string[] pins) => new()
    {
        Id = SymbolRef.Parse(id),
        Function = type,
        Pins = [.. pins.Select((p, i) => new LibrarySymbolPin(p, new Point2(10 * i, 0), Direction.Left))],
    };

    private static (TestHost Host, FakeLibraryService Library) Host()
    {
        var library = Samples.Service();
        library.Catalog = new InMemoryPartCatalog(
            library.Catalog.Parts,
            [
                Symbol("dcad.iec/relay-coil", CoilType, "A1", "A2"), Symbol("dcad.iec/relay-coil-diode", CoilType, "A1", "A2"),
                Symbol("user.sym/coil-half", CoilType, "A1"), Symbol("dcad.iec/contact-changeover", ChangeoverType, "11", "12", "14"),
            ],
            functionTypes: [.. Samples.Blocks, Battery],
            productGroups:
            [
                new ProductGroup { Id = ProductGroupId.Parse("electrical"), Kind = PartKind.Device },
                new ProductGroup { Id = ProductGroupId.Relay, Functions = [CoilType, ChangeoverType] },
                new ProductGroup { Id = ProductGroupId.Parse("electrical/supply/battery"), Functions = [Battery.Id], Names = ValueDictionary<string, string>.Empty.SetItem("en", "Battery").SetItem("vi", "Ắc quy") },
            ]);
        library.AttributeDefs = [new AttributeDef("coilVoltage", AttributeKind.Number) { Quantity = Quantities.Voltage.Id }];
        return (new TestHost(library), library);
    }

    private static NewPartViewModel Relay(TestHost host)
    {
        var dialog = new NewPartViewModel(host);
        dialog.ChooseKindCommand.Execute(dialog.Kinds.Single(k => k.Start.Id == "relay"));
        dialog.NextCommand.Execute(null);
        return dialog;
    }

    private static void Number(NewPartViewModel dialog, string maker = "Bosch", string number = "0 332 209 150")
    {
        dialog.NextCommand.Execute(null);
        Assert.Equal(NewPartStep.Number, dialog.Step);
        dialog.Maker = maker;
        dialog.PartNumber = number;
    }

    private static PointPinViewModel Point(NewPartViewModel dialog, string point) => dialog.Pieces.SelectMany(p => p.Points).Single(p => p.Point == point);

    [Fact]
    public void StepOne_AsksTheKind_AndFindsAnyProductGroup()
    {
        var (host, _) = Host();
        var dialog = new NewPartViewModel(host);

        Assert.Equal(LibraryStrings.PartToDoKind, dialog.ToDo);
        Assert.False(dialog.NextCommand.CanExecute(null));
        Assert.DoesNotContain(dialog.Kinds, k => k.Start.Id == "electrical/supply/battery");

        dialog.KindSearch = "batt";
        dialog.ChooseKindCommand.Execute(Assert.Single(dialog.Kinds));
        dialog.NextCommand.Execute(null);

        Assert.Equal([("+", "1"), ("-", "2")], Assert.Single(dialog.Pieces).Points.Select(p => (p.Point, p.Pin)));
        Assert.Equal("electrical/supply/battery", dialog.SelectedCategory!.Value);
    }

    [Fact]
    public void StepTwo_ARelaysPieces_WithThePinsOfItsKind_AndTheSymbolsOfEachType()
    {
        var (host, _) = Host();
        var dialog = Relay(host);

        Assert.Equal([CoilType, ChangeoverType], dialog.Pieces.Select(p => p.TypeId));
        Assert.Equal([("A1", "86"), ("A2", "85")], dialog.Pieces[0].Points.Select(p => (p.Point, p.Pin)));
        Assert.Equal(["dcad.iec/relay-coil", "dcad.iec/relay-coil-diode"], dialog.Pieces[0].Drawings.Select(d => d.Symbol.Id.Value)); // not the unfinished one
        Assert.Equal("dcad.iec/relay-coil", dialog.Pieces[0].SelectedDrawing!.Symbol.Id.Value);
    }

    [Fact]
    public async Task ARelay_IsSavedFromTheDialog_WithItsPinsItsDrawingAndItsVoltage()
    {
        var (host, library) = Host();
        var dialog = Relay(host);
        dialog.Pieces[0].ChooseCommand.Execute(null);
        dialog.Pieces[0].SelectedDrawing = dialog.Pieces[0].Drawings[1];
        Assert.False(dialog.Pieces[0].IsChoosing); // chosen: the pictures fold away
        Point(dialog, "12").Pin = "88";
        Number(dialog);
        dialog.Values.Single(v => v.Definition.Key == "coilVoltage").Text = "12 V";

        await dialog.SaveCommand.ExecuteAsync(null);

        var (source, part) = Assert.Single(library.SavedParts);
        Assert.Equal(("user.local", PartId.Parse("bosch/0-332-209-150"), ProductGroupId.Relay), (source, part.Id, part.Group));
        Assert.Equal(["30", "85", "86", "87", "88"], part.ConnectionPoints.Single().Pins.Select(p => p.Id));
        Assert.Equal(LibraryStrings.PinNormallyClosed, part.ConnectionPoints.Single().Pins[4].Name); // a pin called something else keeps its name
        Assert.Equal("dcad.iec/relay-coil-diode", part.Functions[0].Symbol!.Value.Value);
        Assert.Equal(new LocalPinRef("P", "88"), part.Functions[1].Points["12"]);
        Assert.Equal("12", part.Functions[0].Values["coilVoltage"]);
        Assert.Empty(PartValidator.Validate(part).Errors);
        Assert.True(dialog.IsSaved);
        Assert.Equal("user.local", host.Settings.Read(NewPartViewModel.LastTargetKey));
    }

    [Fact]
    public void StepTwo_SaysAnEmptyPin_AndOneUsedTwice()
    {
        var (host, _) = Host();
        var dialog = Relay(host);

        Point(dialog, "A1").Pin = " ";
        Assert.Equal(LibraryStrings.Format(LibraryStrings.PiecePinEmpty, dialog.Pieces[0].Name, "A1"), dialog.ToDo);
        Point(dialog, "A1").Pin = "30";
        Assert.Equal(LibraryStrings.Format(LibraryStrings.PiecePinTwice, "30"), dialog.ToDo);
        Assert.False(dialog.NextCommand.CanExecute(null));
        Point(dialog, "A1").Pin = "86";
        Assert.Null(dialog.ToDo);
    }

    [Fact]
    public void APieceIsAdded_OnFreePins_AndTakenAway()
    {
        var (host, _) = Host();
        var dialog = Relay(host);

        dialog.ToggleAddingCommand.Execute(null);
        Assert.Equal([CoilType, ChangeoverType], dialog.PieceTypes.Take(2).Select(t => t.Type.Id).Order()); // the kind's own first
        dialog.AddedType = dialog.PieceTypes.First(t => t.Type.Id == ChangeoverType);

        Assert.False(dialog.IsAdding);
        Assert.Equal(3, dialog.Pieces.Count);
        Assert.Equal(["88", "89", "90"], dialog.Pieces[2].Points.Select(p => p.Pin));
        Assert.Null(dialog.ToDo);
        dialog.Pieces[2].RemoveCommand.Execute(null);
        Assert.Equal(2, dialog.Pieces.Count);
    }

    [Fact]
    public void GoingBack_KeepsWhatWasTyped_AnotherKindStartsAgain()
    {
        var (host, _) = Host();
        var dialog = Relay(host);
        Point(dialog, "A1").Pin = "1";
        dialog.BackCommand.Execute(null);
        dialog.NextCommand.Execute(null);
        Assert.Equal("1", Point(dialog, "A1").Pin);

        dialog.BackCommand.Execute(null);
        dialog.ChooseKindCommand.Execute(dialog.Kinds.Single(k => k.Start.Id == "fuse"));
        dialog.NextCommand.Execute(null);
        Assert.Single(dialog.Pieces);
    }

    [Fact]
    public void DrawingANewSymbol_LeavesTheDialog_AndComesBackToTheSameStep_WithIt()
    {
        var (host, _) = Host();
        var dialog = Relay(host);
        Point(dialog, "A2").Pin = "2";
        var closed = 0;
        dialog.Closed += (_, _) => closed++;

        dialog.Pieces[0].DrawNewCommand.Execute(null);
        Assert.Equal((1, dialog.Pieces[0]), (closed, dialog.DrawFor));

        dialog.Resume(Symbol("user.sym/my-coil", CoilType, "A1", "A2"));

        Assert.Equal(NewPartStep.Pieces, dialog.Step);
        Assert.Equal("user.sym/my-coil", dialog.Pieces[0].SelectedDrawing!.Symbol.Id.Value);
        Assert.Equal("2", Point(dialog, "A2").Pin);
        Assert.Null(dialog.ToDo);

        // Given up, or drawn as something else: the piece stays as it was, and the second is said.
        dialog.Pieces[0].DrawNewCommand.Execute(null);
        dialog.Resume(Symbol("user.sym/other", ChangeoverType, "11"));
        Assert.Equal("user.sym/my-coil", dialog.Pieces[0].SelectedDrawing!.Symbol.Id.Value);
        Assert.NotNull(dialog.Error);

        // Half drawn: used, and said.
        dialog.Pieces[0].DrawNewCommand.Execute(null);
        dialog.Resume(Symbol("user.sym/half", CoilType, "A1"));
        Assert.Equal(LibraryStrings.Format(LibraryStrings.PieceDrawingUnfinished, dialog.Pieces[0].Name, "half"), dialog.ToDo);
    }

    [Fact]
    public void AConnector_OpensOnItsSecondStep_ItsGridGivesThePins_ABadPatternStopsIt()
    {
        var (host, _) = Host();
        var dialog = new NewPartViewModel(host, startId: "connector");

        Assert.Equal(NewPartStep.Pieces, dialog.Step);
        Assert.Equal(12, dialog.PinsText.Split(',').Length);
        dialog.Options.Single(o => o.Option.Key == "pattern").Value = "X";
        Assert.Equal(LibraryStrings.ConnectorPatternRepeats, dialog.ToDo);
        dialog.Options.Single(o => o.Option.Key == "pattern").Value = "A{n}";
        Assert.StartsWith("A1, A2", dialog.PinsText, StringComparison.Ordinal);
        Assert.Null(dialog.ToDo);
    }

    [Fact]
    public async Task AModule_TakesItsPinsAsARow()
    {
        var (host, library) = Host();
        var dialog = new NewPartViewModel(host, startId: "module");
        Assert.Equal(LibraryStrings.PartToDoPins, dialog.ToDo);

        dialog.PinsText = "1..48, GND";
        Number(dialog, "Bosch", "ME7");
        await dialog.SaveCommand.ExecuteAsync(null);

        var port = library.SavedParts.Single().Part.ConnectionPoints.Single();
        Assert.Equal(("X1", 49, "GND"), (port.Id, port.Pins.Count, port.Pins[48].Id));
    }

    [Fact]
    public void StepThree_SaysWhatIsMissing_ATakenId_AndAValueThatIsNone()
    {
        var (host, library) = Host();
        library.Holders[PartId.Parse("bosch/k1")] = ["user.local"];
        var dialog = Relay(host);
        dialog.NextCommand.Execute(null);

        Assert.Equal(["user.local"], dialog.Targets.Select(t => t.Value)); // only what can be written
        Assert.Equal(LibraryStrings.PartToDoMaker, dialog.ToDo);
        dialog.Maker = "Bosch";
        Assert.Equal(LibraryStrings.PartToDoNumber, dialog.ToDo);
        dialog.PartNumber = "K1";
        Assert.Equal(LibraryStrings.Format(LibraryStrings.IdTaken, "bosch/k1", "My library"), dialog.ToDo);
        dialog.PartNumber = "K2";
        Assert.Null(dialog.ToDo);
        dialog.Values.Single().Text = "much";
        Assert.NotNull(dialog.ToDo);
        Assert.False(dialog.SaveCommand.CanExecute(null));
        Assert.False(dialog.SaveAndPlaceCommand.CanExecute(null));
    }

    [Fact]
    public void ACopy_OpensOnTheLastStep_AndItsPinsCanBeChanged()
    {
        var (host, _) = Host();
        var source = Samples.Part("acme/k1", "K1", "ACME", ProductGroupId.Relay, 2, "Coil only") with
        {
            Functions =
            [
                new PartFunction
                {
                    Id = "coil", Type = CoilType, Points = ValueDictionary<string, LocalPinRef>.Empty.SetItem("A1", new("P", "1")).SetItem("A2", new("P", "2")),
                    Values = ValueDictionary<string, string>.Empty.SetItem("coilVoltage", "24"),
                },
            ],
        };
        var dialog = new NewPartViewModel(host, source);

        Assert.Equal((NewPartStep.Number, "ACME", "K1-copy"), (dialog.Step, dialog.Maker, dialog.PartNumber));
        Assert.Equal("24 V", dialog.Values.Single().Text);
        dialog.BackCommand.Execute(null);
        Assert.False(dialog.BackCommand.CanExecute(null)); // what it copies is settled
        Point(dialog, "A1").Pin = "85";
        dialog.NextCommand.Execute(null);
        dialog.OpenEditorCommand.Execute(null);

        var part = dialog.Result!.Value.Part;
        Assert.False(dialog.IsSaved); // the full editor opens on it, unsaved
        Assert.Equal((new LocalPinRef("P", "85"), "24"), (part.Functions[0].Points["A1"], part.Functions[0].Values["coilVoltage"]));
        Assert.Equal("copy", part.Provenance?.Source);
    }

    [Fact]
    public async Task SavedToTheProject_ItIsOneProjectStep()
    {
        var (host, library) = Host();
        var store = new DocumentStore(ProjectDocument.Create("p", DateTimeOffset.UnixEpoch), new CommandContext(library.Catalog));
        host.Store = store;
        var dialog = Relay(host);
        Number(dialog);
        dialog.SelectedTarget = dialog.Targets.Single(t => t.Value == LibraryIndex.ProjectId);
        await dialog.SaveAndPlaceCommand.ExecuteAsync(null);

        Assert.True(dialog.PlaceAfter);
        Assert.Single(store.Current.LocalParts);
        store.Undo(1);
        Assert.Empty(store.Current.LocalParts);
    }
}
