// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Modules.Library.Catalog;
using Dcad.Modules.Library.PartEditor.Editing;
using Dcad.Modules.Library.PartEditor.Editor;

namespace Dcad.Modules.Library.Tests;

/// <summary>PE-01…PE-04, PE-08 (S4 b): the editor's frame and the New part dialog over the session, no window.</summary>
public sealed class PartEditorViewModelTests
{
    private static (PartEditorViewModel Editor, TestHost Host, FakeLibraryService Library) Editor(Part part, string target, bool isNew = false)
    {
        var library = Samples.Service();
        var host = new TestHost(library);
        var session = new PartEditSession(part, PartEditorOpening.TargetOf(host, target), isNew);
        return (new PartEditorViewModel(host, session, (t, id) => PartEditorOpening.IsTaken(host, t, id)), host, library);
    }

    private static EditorField Field(PartEditorViewModel editor, string key) =>
        editor.Sections.OfType<GeneralSection>().Single().Fields.Concat(editor.Sections.OfType<AdvancedSection>().Single().Fields).Single(f => f.Key == key);

    [Fact]
    public async Task ANewPart_IsDirty_ItsIdFollowsMakerAndNumber_AndSavingMakesItClean()
    {
        var part = PartStarts.All.Single(s => s.Id == "blank").Create(new PartStartInput("ACME", "F-20", ProductGroupId.Fuse));
        var (editor, host, library) = Editor(part, "user.local", isNew: true);
        Assert.Equal("● F-20", editor.Title);

        Field(editor, "mpn").Value = "F-25";
        Assert.Equal(PartId.Parse("acme/f-25"), editor.Session.Draft.Id);
        Assert.Equal("acme/f-25", Field(editor, "id").Value);

        Assert.True(await editor.SaveAsync());
        Assert.Equal("F-25", editor.Title);
        Assert.Equal(PartId.Parse("acme/f-25"), library.SavedParts.Single().Part.Id);
        Assert.Contains(host.Reports, r => r.Contains("F-25", StringComparison.Ordinal));

        Field(editor, "mpn").Value = "F-30"; // saved once: the id stays (Save as gives a new one)
        Assert.Equal(PartId.Parse("acme/f-25"), editor.Session.Draft.Id);
    }

    [Fact]
    public void AFieldEdit_IsAnUndoStep_OfTheEditorsOwnHistory()
    {
        var (editor, _, _) = Editor(Samples.Part("user/horn", "horn-twin", "Bosch", ProductGroupId.Motor), "user.local");
        var raised = 0;
        editor.HistoryChanged += (_, _) => raised++;

        Field(editor, "description").Value = "Twin horn 12 V";

        Assert.True(editor.CanUndo);
        Assert.True(editor.IsDirty);
        Assert.StartsWith("● ", editor.Title, StringComparison.Ordinal);
        editor.Undo();
        Assert.Equal(string.Empty, Field(editor, "description").Value);
        Assert.False(editor.IsDirty);
        Assert.Equal(2, raised);
    }

    [Fact]
    public void TheHeader_ShowsTheGeneratedBox_ForPinsWithoutADrawing_AndTheLibraryPath()
    {
        var (editor, _, _) = Editor(Samples.Part("user/horn", "horn-twin", "Bosch", ProductGroupId.Motor), "user.local");

        Assert.NotNull(editor.Thumbnail); // D-92
        Assert.Equal("horn-twin", editor.HeaderTitle);
        Assert.Equal(3, editor.Breadcrumb.Split("▸").Length);
        Assert.Equal(editor.Checks.Count == 0, editor.IsComplete);
    }

    [Fact]
    public void ABuiltInPart_OpensReadOnly_WithEveryFieldDisabled()
    {
        var (editor, _, _) = Editor(Samples.Part("dcad/fixed", "fixed", "dcad", ProductGroupId.Generic), LibraryIndex.BuiltInId);

        Assert.True(editor.IsReadOnly);
        Assert.All(editor.Sections.OfType<GeneralSection>().Single().Fields, f => Assert.False(f.IsEnabled));
        Assert.False(editor.Actions.Single(a => a.Id == "save").CanRun);
    }

    [Fact]
    public void AClickOnACheck_OpensItsSection_AndAsksForItsField()
    {
        var (editor, _, _) = Editor(Samples.Part("user/horn", "horn-twin", "Bosch", ProductGroupId.Motor), "user.local");
        Field(editor, "mpn").Value = " ";
        var check = editor.Checks.First(c => c.IsError);
        string? focused = null;
        editor.FocusRequested += (_, field) => focused = field;

        editor.GoToCheckCommand.Execute(check);

        Assert.Equal(EditorSelection.Component, editor.Selection);
        Assert.Contains(editor.VisibleSections, s => s is GeneralSection);
        Assert.Equal("mpn", focused);
    }

    [Fact]
    public async Task Place_RunsPlacePart_ByName_AndSavesTheChangesFirst()
    {
        var (editor, host, library) = Editor(Samples.Part("user/horn", "horn-twin", "Bosch", ProductGroupId.Motor), "user.local");
        host.Store = new Dcad.Core.Commands.DocumentStore(Dcad.Core.Model.ProjectDocument.Create("t", DateTimeOffset.UnixEpoch), Dcad.Core.Commands.CommandContext.Default);

        Assert.True(editor.CanPlace);
        Assert.Equal(LibraryStrings.ActionPlaceToTry, editor.PlaceText);
        await editor.PlaceAsync();
        Assert.Contains("run PLACEPART user/horn", host.Reports);

        host.Reports.Clear();
        Field(editor, "description").Value = "changed";
        Assert.True(editor.CanPlace); // D-100: Save and place
        Assert.Equal(LibraryStrings.ActionSaveAndPlace, editor.PlaceText);
        await editor.PlaceAsync();
        Assert.False(editor.Session.IsDirty);
        Assert.Contains("run PLACEPART user/horn", host.Reports);

        Field(editor, "mpn").Value = " "; // a change that cannot be saved is not placed
        host.Reports.Clear();
        await editor.PlaceAsync();
        Assert.DoesNotContain(host.Reports, r => r.StartsWith("run PLACEPART", StringComparison.Ordinal));
    }

    [Fact]
    public async Task D93_Changes_ListTheStepsSinceTheSave_AndThePins()
    {
        var (editor, _, _) = Editor(Samples.Part("user/horn", "horn-twin", "Bosch", ProductGroupId.Motor), "user.local");
        Assert.True(editor.HasNoChanges);

        Field(editor, "description").Value = "changed";
        Assert.True(editor.Session.Apply(PinEdits.AddPins(editor.Session.Draft.ConnectionPoints[0].Id, ["99"])));
        Assert.Equal(2, editor.ChangeCount);
        Assert.Contains(editor.Changes, c => c.StartsWith(LibraryStrings.Format(LibraryStrings.ChangesPinsAdded, string.Empty), StringComparison.Ordinal));

        editor.Undo();
        Assert.Equal(1, editor.ChangeCount);
        Assert.True(await editor.SaveAsync());
        Assert.True(editor.HasNoChanges); // the history stays for Undo, the changes start again

        editor.Undo(); // back past the save: the step taken back is the change, not the saved steps before it
        Assert.Equal([LibraryStrings.Format(LibraryStrings.ChangeUndone, editor.Session.RedoDescription!)], editor.Session.ChangesSinceSave);
        editor.Redo();
        Assert.True(editor.HasNoChanges);
    }

    [Fact]
    public void EditPart_OpensTheTargetThatHoldsIt_AndSaysAnUnknownId()
    {
        var host = new TestHost(Samples.Service());

        Assert.True(PartEditorOpening.EditPart(host, "user/horn"));
        Assert.False(PartEditorOpening.EditPart(host, "nobody/none"));

        Assert.Equal(["library.part:user.local|user/horn"], host.Opened);
        Assert.Contains(LibraryStrings.Format(LibraryStrings.EditPartUnknown, "nobody/none"), host.Reports);
    }

    [Fact]
    public void NewPart_OffersTheWritableLibraries_SaysATakenId_AndRemembersTheTarget()
    {
        var library = Samples.Service();
        library.Holders[PartId.Parse("bosch/horn-twin")] = ["user.local"];
        var host = new TestHost(library);
        var dialog = new NewPartViewModel(host);

        Assert.Equal(["user.local"], dialog.Targets.Select(t => t.Value)); // the read-only and the bundled ones are not offered
        dialog.Maker = "Bosch";
        dialog.PartNumber = "horn twin";
        Assert.Equal("bosch/horn-twin", dialog.IdText);
        Assert.True(dialog.HasIdError);
        Assert.False(dialog.CreateCommand.CanExecute(null));

        dialog.PartNumber = "horn-single";
        dialog.CreateCommand.Execute(null);

        Assert.Equal((PartId.Parse("bosch/horn-single"), "user.local"), (dialog.Result!.Value.Part.Id, dialog.Result.Value.Target));
        Assert.Equal("user.local", host.Settings.Read(NewPartViewModel.LastTargetKey));
    }

    [Fact]
    public void NewPart_FromASymbol_NeedsTheSymbol_AndTakesItsCategory()
    {
        var library = Samples.Service();
        var symbol = new LibrarySymbol { Id = SymbolRef.Parse("dcad.iec/fuse"), Function = FunctionTypeId.Parse("dcad/fuse"), Pins = [new LibrarySymbolPin("1", new Point2(0, 0), Direction.Left)] };
        library.Catalog = new InMemoryPartCatalog(library.Catalog.Parts, [symbol], functionTypes: Samples.Blocks, productGroups: [new ProductGroup { Id = ProductGroupId.Fuse, Functions = [FunctionTypeId.Parse("dcad/fuse")] }]);
        var dialog = new NewPartViewModel(new TestHost(library));
        dialog.Starts.Single(s => s.Start.Id == "symbol").IsSelected = true;
        dialog.Maker = "ACME";
        dialog.PartNumber = "F-20";

        Assert.True(dialog.NeedsSymbol);
        Assert.False(dialog.CreateCommand.CanExecute(null));
        dialog.SelectedSymbol = dialog.Symbols.Single();
        Assert.Equal(ProductGroupId.Fuse.Value, dialog.SelectedCategory?.Value);
        dialog.CreateCommand.Execute(null);

        Assert.Equal("P", dialog.Result!.Value.Part.ConnectionPoints.Single().Id);
    }
}
