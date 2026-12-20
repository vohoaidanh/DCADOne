// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Model;
using Dcad.Modules.Library.PlotFrames;
using Dcad.Modules.Library.PlotFrames.Creation;
using Dcad.Modules.Library.PlotFrames.Editor;
using Dcad.Sdk.Library;

namespace Dcad.Modules.Library.Tests;

/// <summary>CR-34 T3: the page of frames - what it lists, what the form makes, what its actions do to the project and the libraries.</summary>
public sealed class PlotFramesTests
{
    private static PlotFrame Revisions(string id = "acme/a3-revisions", string source = "user.local") =>
        PlotFrameDefaults.Shipped[PlotFrameDefaults.DcadA3LandscapeId] with
        {
            Id = id,
            SourceLibrary = source,
            Names = ValueDictionary.Create([new KeyValuePair<string, string>("en", "A3 revisions"), new KeyValuePair<string, string>("vi", "A3 sửa đổi")]),
            TitleBlocks = RevisionBlocks(),
        };

    private static ValueList<TitleBlockPlacement> RevisionBlocks()
    {
        var draft = PlotFrameDraft.Blank();
        draft.Id = "x/y";
        draft.RevisionTable = true;
        return draft.ToPlotFrame().TitleBlocks;
    }

    /// <summary>CR-52: the block with the history is the first choice, in the size of the page; another page takes its own.</summary>
    [Fact]
    public void ANewFrame_StartsOnTheTitleBlockWithTheHistory_OfItsPageSize()
    {
        var (host, library, _) = Project();
        library.TitleBlockList.AddRange([StandardTitleBlock.Create(), .. RevisionTitleBlock.Shipped]);
        var wizard = Wizard(host);

        Assert.Equal(RevisionTitleBlock.Id, wizard.SelectedTitleBlock?.Block?.Id);
        wizard.SelectedStart = wizard.Starts.First(s => s is { IsBlank: true, Frame.Format: { Paper: "A4", Orientation: PaperOrientation.Landscape } });
        Assert.Equal(RevisionTitleBlock.A4Id, wizard.SelectedTitleBlock?.Block?.Id);
        Assert.DoesNotContain(wizard.TitleBlocks, t => t.Block?.Id == RevisionTitleBlock.Id); // too wide for the page
        wizard.SelectedStart = wizard.Starts.First(s => s is { IsBlank: true, Frame.Format.Paper: "A3" });
        Assert.Equal(RevisionTitleBlock.Id, wizard.SelectedTitleBlock?.Block?.Id);
    }

    private static (TestHost Host, FakeLibraryService Library, DocumentStore Store) Project()
    {
        var library = Samples.Service();
        var host = new TestHost(library);
        var store = new DocumentStore(ProjectDocument.Create("Harness", DateTimeOffset.UnixEpoch), new CommandContext(library.Catalog));
        host.Store = store;
        return (host, library, store);
    }

    private static Avalonia.Media.Imaging.Bitmap? NoPicture(PlotFrame frame, ProjectDocument? document, int width, string language) => null;

    // The catalog ---------------------------------------------------------------------------------------------------------------

    [Fact]
    public void TheCatalog_ListsEveryTemplateOnce_FromTheProjectTheLibrariesAndDcad()
    {
        var (_, library, store) = Project();
        library.PlotFrameList.Add(Revisions());
        Assert.True(store.Execute(new Dcad.Core.Commands.Project.SetPlotFrame(Revisions() with { SourceLibrary = null })).Succeeded);

        var entries = PlotFrameCatalog.Build(store.Current, library.PlotFrames, "en");

        Assert.Equal(entries.Count, entries.Select(e => e.Id).Distinct().Count());
        var ours = entries.Single(e => e.Id == "acme/a3-revisions");
        Assert.Equal(PlotFrameOrigin.Project | PlotFrameOrigin.Library, ours.Origins);
        Assert.Equal("user.local", ours.SourceId);
        Assert.Contains(entries, e => e.Id == PlotFrameDefaults.A3LandscapeId && e.Origins.HasFlag(PlotFrameOrigin.Shipped));
        Assert.True(ours.HasRevisionTable);
    }

    [Fact]
    public void TheDefaultComesFirst_ThenByName_AndTheCountsAreThePagesUsingEach()
    {
        var (_, library, store) = Project();
        var page = new Sheet { Id = SheetId.New(), Number = 1, PlotFrameId = PlotFrameDefaults.A4LandscapeId };
        Assert.True(store.Execute(new AddSheet(page)).Succeeded);

        var entries = PlotFrameCatalog.Build(store.Current, library.PlotFrames, "en");

        Assert.True(entries[0].IsDefault);
        Assert.Equal(store.Current.Settings.DefaultPlotFrameId, entries[0].Id);
        Assert.Equal(1, entries.Single(e => e.Id == PlotFrameDefaults.A4LandscapeId).PagesUsing);
    }

    [Fact]
    public void AProjectCopyThatDiffersFromTheLibrary_IsFlagged_AndSearchFindsByNameIdOrPaper()
    {
        var (_, library, store) = Project();
        library.PlotFrameList.Add(Revisions());
        Assert.True(store.Execute(new Dcad.Core.Commands.Project.SetPlotFrame(Revisions() with { SourceLibrary = null, Description = "older" })).Succeeded);

        var entries = PlotFrameCatalog.Build(store.Current, library.PlotFrames, "en");

        Assert.True(entries.Single(e => e.Id == "acme/a3-revisions").ProjectCopyDiffers);
        Assert.Equal(["acme/a3-revisions"], PlotFrameCatalog.Search(entries, "A3 revisions", "en").Select(e => e.Id));
        Assert.Equal(["acme/a3-revisions"], PlotFrameCatalog.Search(entries, "ACME/a3", "en").Select(e => e.Id));
        Assert.Contains(PlotFrameCatalog.Search(entries, "a1 landscape", "en"), e => e.Id == PlotFrameDefaults.A1LandscapeId);
        Assert.Equal("A3 sửa đổi", entries.Single(e => e.Id == "acme/a3-revisions").Frame.NameFor("vi"));
    }

    [Fact]
    public void ATemplateAPageUsesOrTheDefault_CannotBeTakenOutOfTheProject()
    {
        var (_, library, store) = Project();
        Assert.True(store.Execute(new AddSheet(new Sheet { Id = SheetId.New(), Number = 1, PlotFrameId = PlotFrameDefaults.A3LandscapeId })).Succeeded);
        var entries = PlotFrameCatalog.Build(store.Current, library.PlotFrames, "en");

        Assert.Equal(PlotFrameRemovalBlock.Used, PlotFrameCatalog.WhyNotRemovedFromProject(entries.Single(e => e.Id == PlotFrameDefaults.A3LandscapeId)));
        Assert.Null(PlotFrameCatalog.WhyNotRemovedFromProject(entries.Single(e => e.Id == PlotFrameDefaults.A2LandscapeId)));
    }

    // The form's data ----------------------------------------------------------------------------------------------------------

    [Fact]
    public void ABlankDraft_IsAnA3WithTheStandardTitleBlock_AndNothingElse()
    {
        var draft = PlotFrameDraft.Blank();
        draft.Id = "acme/blank";

        var frame = draft.ToPlotFrame();

        Assert.Equal(("A3", 420.0, 297.0), (frame.Format.Paper, frame.Format.WidthMm, frame.Format.HeightMm));
        Assert.Equal([StandardTitleBlock.Id], frame.TitleBlocks.Select(p => p.Block.Id));
        Assert.Empty(frame.Elements);
        Assert.Empty(draft.Errors(forLibrary: true));
    }

    [Fact]
    public void TheRevisionHistory_MakesTheTitleBlockAndAHistoryAboveIt_AndReadsBackAsTheSameForm()
    {
        var draft = PlotFrameDraft.Blank();
        draft.Id = "acme/with-revisions";
        draft.RevisionTable = true;
        draft.RevisionRows = 7;

        var frame = draft.ToPlotFrame();
        var history = frame.TitleBlocks.Single(p => RevisionHistoryBlock.IsRevisionHistory(p.Block.Id));

        Assert.Equal(2, frame.TitleBlocks.Count);
        Assert.Equal((40.0, 180.0), (history.OffsetYMm, history.Block.WidthMm));
        Assert.Equal(RevisionHistoryBlock.HeaderHeightMm + (7 * RevisionHistoryBlock.RowHeightMm), history.Block.HeightMm);
        var again = PlotFrameDraft.From(frame);
        Assert.True(again.OwnsTitleBlocks);
        Assert.Equal((true, 7), (again.RevisionTable, again.RevisionRows));
        Assert.Equal(frame, again.ToPlotFrame());
    }

    [Fact]
    public void AFrameWithMoreThanTheFormCanSay_KeepsItWhenOnlyThePaperChanges()
    {
        var custom = PlotFrameDefaults.Shipped[PlotFrameDefaults.A3LandscapeId] with
        {
            Id = "acme/own",
            TitleBlocks = [new TitleBlockPlacement { Block = new TitleBlock { Id = "acme/own", WidthMm = 100, HeightMm = 20 } }],
            Elements = [new TextElement { Id = "note", X = 30, Y = 100, Text = "CONFIDENTIAL" }],
        };

        var draft = PlotFrameDraft.From(custom);
        draft.MarginLeftMm = 30;
        draft.HasTitleBlock = true;
        draft.RevisionTable = true; // the form cannot touch what it does not own

        var made = draft.ToPlotFrame();

        Assert.False(draft.OwnsTitleBlocks);
        Assert.Equal(custom.TitleBlocks, made.TitleBlocks);
        Assert.Equal(custom.Elements, made.Elements);
        Assert.Equal(30, made.Format.MarginLeftMm);
    }

    [Fact]
    public void ThePaperChoice_SetsTheSizeAndTheZoneGrid_ForTheOrientation()
    {
        var draft = PlotFrameDraft.Blank();

        draft.UsePaper("A4", PaperOrientation.Portrait);

        Assert.Equal((210.0, 297.0, 4, 6), (draft.WidthMm, draft.HeightMm, draft.ZoneColumns, draft.ZoneRows));
        draft.Orientation = PaperOrientation.Landscape; // changing the orientation turns the same paper
        Assert.Equal((297.0, 210.0, 6, 4), (draft.WidthMm, draft.HeightMm, draft.ZoneColumns, draft.ZoneRows));
    }

    [Fact]
    public void TheDraft_SaysWhatIsWrong_InWords()
    {
        var draft = PlotFrameDraft.Blank();

        Assert.Equal([PlotFrameStrings.FormIdEmpty], draft.Errors(forLibrary: true));
        draft.Id = "No Namespace";
        Assert.Contains(PlotFrameStrings.FormIdInvalid, draft.Errors(forLibrary: true));
        Assert.DoesNotContain(PlotFrameStrings.FormIdInvalid, draft.Errors(forLibrary: false)); // a project id may be anything
        draft.Id = "acme/ok";
        draft.RevisionTable = true;
        draft.RevisionRows = 0;
        Assert.Contains(PlotFrameStrings.FormRevisionRowsInvalid, draft.Errors(forLibrary: true));
        draft.RevisionRows = 3;
        draft.MarginLeftMm = 500;
        Assert.NotEmpty(draft.Errors(forLibrary: true)); // no room to draw on
    }

    // The actions ---------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Save_GoesToTheChosenLibrary_OrIntoTheProject()
    {
        var (host, library, store) = Project();
        var draft = PlotFrameDraft.Blank();
        draft.Id = "acme/new";

        Assert.Null(PlotFrameOperations.Save(host, draft.ToPlotFrame(), new PlotFrameTarget("user.local", "My library")));
        Assert.Contains(library.PlotFrames, t => t.Id == "acme/new" && t.SourceLibrary == "user.local");
        Assert.NotNull(PlotFrameOperations.Save(host, draft.ToPlotFrame(), new PlotFrameTarget("acme", "ACME"))); // read-only

        var steps = store.UndoSteps.Count;
        Assert.Null(PlotFrameOperations.Save(host, draft.ToPlotFrame(), new PlotFrameTarget(null, "This project only")));
        Assert.True(store.Current.PlotFrames.ContainsKey("acme/new"));
        Assert.Equal(steps + 1, store.UndoSteps.Count);
    }

    [Fact]
    public void SetDefault_PutsACopyIntoTheProject_AndMakesItTheDefault_InOneUndoStep()
    {
        var (host, library, store) = Project();
        library.PlotFrameList.Add(Revisions());
        var entry = PlotFrameCatalog.Build(store.Current, library.PlotFrames, "en").Single(e => e.Id == "acme/a3-revisions");
        var steps = store.UndoSteps.Count;

        Assert.Null(PlotFrameOperations.SetDefault(host, entry));

        Assert.Equal("acme/a3-revisions", store.Current.Settings.DefaultPlotFrameId);
        Assert.True(store.Current.PlotFrames.ContainsKey("acme/a3-revisions"));
        Assert.Equal(steps + 1, store.UndoSteps.Count);
        store.Undo();
        Assert.False(store.Current.PlotFrames.ContainsKey("acme/a3-revisions"));
        Assert.Equal(PlotFrameDefaults.A3LandscapeId, store.Current.Settings.DefaultPlotFrameId);
    }

    [Fact]
    public void RemoveFromProject_IsRefusedWhilePagesUseIt_AndSaysHowMany()
    {
        var (host, library, store) = Project();
        Assert.True(store.Execute(new Dcad.Core.Commands.Project.SetPlotFrame(Revisions() with { SourceLibrary = null })).Succeeded);
        Assert.True(store.Execute(new AddSheet(new Sheet { Id = SheetId.New(), Number = 1, PlotFrameId = "acme/a3-revisions" })).Succeeded);
        Assert.True(store.Execute(new AddSheet(new Sheet { Id = SheetId.New(), Number = 2, PlotFrameId = "acme/a3-revisions" })).Succeeded);

        var entry = PlotFrameCatalog.Build(store.Current, library.PlotFrames, "en").Single(e => e.Id == "acme/a3-revisions");
        var refused = PlotFrameOperations.RemoveFromProject(host, entry);

        Assert.Equal(PlotFrameStrings.Format(PlotFrameStrings.BlockedUsed, "acme/a3-revisions", 2), refused);
        Assert.True(store.Current.PlotFrames.ContainsKey("acme/a3-revisions"));
    }

    [Fact]
    public void RemoveFromProject_TakesAnUnusedCopyOut_AndTheDefaultIsRefused()
    {
        var (host, library, store) = Project();
        Assert.True(store.Execute(new Dcad.Core.Commands.Project.SetPlotFrame(Revisions() with { SourceLibrary = null })).Succeeded);
        var entries = PlotFrameCatalog.Build(store.Current, library.PlotFrames, "en");

        Assert.Null(PlotFrameOperations.RemoveFromProject(host, entries.Single(e => e.Id == "acme/a3-revisions")));
        Assert.False(store.Current.PlotFrames.ContainsKey("acme/a3-revisions"));
        Assert.Equal(
            PlotFrameStrings.Format(PlotFrameStrings.BlockedDefault, PlotFrameDefaults.A3LandscapeId),
            PlotFrameOperations.RemoveFromProject(host, entries.Single(e => e.IsDefault)));
    }

    [Fact]
    public void DeleteFromLibrary_RemovesTheLibraryFile_AndTheProjectKeepsItsCopy()
    {
        var (host, library, store) = Project();
        library.PlotFrameList.Add(Revisions());
        Assert.True(store.Execute(new Dcad.Core.Commands.Project.SetPlotFrame(Revisions() with { SourceLibrary = null })).Succeeded);
        var entry = PlotFrameCatalog.Build(store.Current, library.PlotFrames, "en").Single(e => e.Id == "acme/a3-revisions");

        Assert.Null(PlotFrameOperations.DeleteFromLibrary(host, entry));

        Assert.DoesNotContain(library.PlotFrames, t => t.Id == "acme/a3-revisions");
        Assert.True(store.Current.PlotFrames.ContainsKey("acme/a3-revisions"));
    }

    [Fact]
    public void UseLibraryVersion_ReplacesTheProjectsCopy_WithTheLibrarys()
    {
        var (host, library, store) = Project();
        library.PlotFrameList.Add(Revisions() with { Description = "newer" });
        Assert.True(store.Execute(new Dcad.Core.Commands.Project.SetPlotFrame(Revisions() with { SourceLibrary = null, Description = "older" })).Succeeded);
        var entry = PlotFrameCatalog.Build(store.Current, library.PlotFrames, "en").Single(e => e.Id == "acme/a3-revisions");

        Assert.Null(PlotFrameOperations.UseLibraryVersion(host, entry));

        Assert.Equal("newer", store.Current.PlotFrames["acme/a3-revisions"].Description);
    }

    /// <summary>CR-46: a frame only dcad ships is brought up to date too - a project made before the title block was drawn again.</summary>
    [Fact]
    public void ACopyOfAShippedFrame_ThatIsOlder_IsFlagged_AndUpdated()
    {
        var (host, library, store) = Project();
        Assert.All(PlotFrameCatalog.Build(store.Current, library.PlotFrames, "en"), e => Assert.False(e.ProjectCopyDiffers)); // a new project has nothing old
        var now = store.Current.PlotFrames[PlotFrameDefaults.A3LandscapeId];
        Assert.True(store.Execute(new Dcad.Core.Commands.Project.SetPlotFrame(now with { TitleBlocks = [] })).Succeeded);
        var entry = PlotFrameCatalog.Build(store.Current, library.PlotFrames, "en").Single(e => e.Id == now.Id);
        Assert.True(entry.ProjectCopyDiffers);

        Assert.Null(PlotFrameOperations.UseLibraryVersion(host, entry));

        Assert.Equal(now, store.Current.PlotFrames[now.Id]);
    }

    [Fact]
    public void ExportThenImport_BringsATemplateBack_ButNotOverOneThatIsThere()
    {
        var (host, library, _) = Project();
        var target = new PlotFrameTarget("user.local", "My library");
        var file = library.WritePlotFrameFile(Revisions("acme/exported"));

        var (imported, error) = PlotFrameOperations.Import(host, file, target);
        Assert.Null(error);
        Assert.Equal("acme/exported", imported!.Id);
        Assert.Contains(library.PlotFrames, t => t.Id == "acme/exported");

        var (again, refusal) = PlotFrameOperations.Import(host, file, target);
        Assert.Null(again);
        Assert.Equal(PlotFrameStrings.Format(PlotFrameStrings.ImportExists, "acme/exported", "My library"), refusal);
        Assert.Null(PlotFrameOperations.Import(host, [1, 2, 3], target).Frame);
    }

    [Fact]
    public void TheTargets_AreTheWritableSources_ThenTheProject()
    {
        var (host, _, _) = Project();

        Assert.Equal(["user.local", null], PlotFrameOperations.Targets(host).Select(t => t.SourceId));
        host.Store = null;
        Assert.Equal(["user.local"], PlotFrameOperations.Targets(host).Select(t => t.SourceId));
    }

    // The page -----------------------------------------------------------------------------------------------------------------

    [Fact]
    public void ThePage_ListsTheCards_FiltersThem_AndFollowsTheLibraries()
    {
        var (host, library, _) = Project();
        using var page = new PlotFramesViewModel(host, "en");
        var all = page.Cards.Count;

        page.ShowLibraryCommand.Execute(null);
        Assert.Empty(page.Cards);
        library.PlotFrameList.Add(Revisions());
        library.Raise();
        Assert.Equal(["acme/a3-revisions"], page.Cards.Select(c => c.Id));

        page.ShowAllCommand.Execute(null);
        Assert.Equal(all + 1, page.Cards.Count);
        page.Search = "revisions";
        Assert.Equal(["acme/a3-revisions"], page.Cards.Select(c => c.Id));
    }

    [Fact]
    public void ThePage_SetsADefault_AndAsksBeforeDeleting()
    {
        var (host, library, store) = Project();
        library.PlotFrameList.Add(Revisions());
        using var page = new PlotFramesViewModel(host, "en");
        page.Selected = page.Cards.Single(c => c.Id == "acme/a3-revisions");

        page.SetDefaultCommand.Execute(null);
        Assert.Equal("acme/a3-revisions", store.Current.Settings.DefaultPlotFrameId);
        Assert.True(page.Cards[0].IsDefault);

        page.Selected = page.Cards.Single(c => c.Id == "acme/a3-revisions");
        page.DeleteFromLibraryCommand.Execute(null);
        Assert.True(page.HasPendingDelete);
        Assert.Contains("My library", page.DeleteQuestion, StringComparison.Ordinal);
        Assert.Contains(library.PlotFrames, t => t.Id == "acme/a3-revisions"); // nothing is deleted until it is confirmed
        page.CancelDeleteCommand.Execute(null);
        Assert.False(page.HasPendingDelete);
        page.DeleteFromLibraryCommand.Execute(null);
        page.ConfirmDeleteCommand.Execute(null);
        Assert.DoesNotContain(library.PlotFrames, t => t.Id == "acme/a3-revisions");
    }

    [Fact]
    public void ABuiltInTemplate_CannotBeEdited_OrDeleted_ButCanBeMadeTheDefault()
    {
        var (host, _, _) = Project();
        using var page = new PlotFramesViewModel(host, "en");
        page.Selected = page.Cards.Single(c => c.Id == PlotFrameDefaults.A4PortraitId); // shipped, not yet in the project

        Assert.False(page.CanEdit);
        Assert.False(page.CanDeleteFromLibrary);
        Assert.False(page.CanRemoveFromProject);
        Assert.True(page.CanSetDefault);
    }

    private static NewPlotFrameViewModel Wizard(TestHost host, PlotFrame? startFrom = null) => new(host, startFrom, "en", (_, _) => null);

    /// <summary>CR-36 b: a new frame starts on a blank A3 with the standard block, takes an id from its name until one is typed, is saved
    /// to the library (first), and the editor opens on it.</summary>
    [Fact]
    public void ANewFrame_StartsOnBlankA3WithTheStandardBlock_TakesItsIdFromTheName_AndOpensTheEditorWhenCreated()
    {
        var (host, library, _) = Project();
        library.TitleBlockList.Add(StandardTitleBlock.Create() with { SourceLibrary = "dcad.base" });
        var wizard = Wizard(host);

        Assert.True(wizard.SelectedStart is { IsBlank: true, Frame.Format.Paper: "A3" });
        wizard.NextCommand.Execute(null);
        Assert.Equal(NewFrameStep.TitleBlock, wizard.Step);
        Assert.Equal(StandardTitleBlock.Id, wizard.SelectedTitleBlock?.Block?.Id);
        wizard.NextCommand.Execute(null);
        Assert.True(wizard.IsLastStep);

        wizard.Name = "Machine A3";
        Assert.Equal("user/machine-a3", wizard.Id);
        wizard.Id = "acme/mine";
        wizard.Name = "Machine A3 v2";
        Assert.Equal("acme/mine", wizard.Id); // typed by hand: left alone

        wizard.CreateCommand.Execute(null);

        Assert.Null(wizard.Error);
        var saved = Assert.Single(library.PlotFrames, t => t.Id == "acme/mine");
        Assert.Equal("user.local", saved.SourceLibrary);
        Assert.Equal("Machine A3 v2", saved.NameFor("en"));
        Assert.Equal(StandardTitleBlock.Id, Assert.Single(saved.TitleBlocks).Block.Id);
        Assert.Contains(PlotFrameEditorDocumentKind.KindId + ":" + PlotFrameEditorOpening.Key(new PlotFrameTarget("user.local", "My library"), "acme/mine"), host.Opened);
    }

    [Fact]
    public void ANewFrame_RefusesAnIdTheLibraryHas_ABadOne_AndNoName_WithoutSavingAnything()
    {
        var (host, library, _) = Project();
        library.PlotFrameList.Add(Revisions());
        var wizard = Wizard(host);

        wizard.CreateCommand.Execute(null);
        Assert.Equal(PlotFrameStrings.NewNeedName, wizard.Error);
        Assert.True(wizard.IsNameStep);

        wizard.Name = "Ours";
        wizard.Id = "acme/a3-revisions";
        wizard.CreateCommand.Execute(null);
        Assert.Equal(PlotFrameStrings.Format(PlotFrameStrings.FormIdTaken, "acme/a3-revisions", "My library"), wizard.Error);

        wizard.Id = "Bad Id";
        wizard.CreateCommand.Execute(null);
        Assert.Equal(PlotFrameStrings.Format(PlotFrameStrings.NewBadId, "Bad Id"), wizard.Error);
        Assert.Single(library.PlotFrames);
    }

    /// <summary>CR-36 b: *Design a new one* saves a copy of the standard block next to the frame, places it in the chosen corner, and
    /// opens its editor after the frame's.</summary>
    [Fact]
    public void DesignANewTitleBlock_SavesItBesideTheFrame_InTheChosenCorner_AndOpensBothEditors()
    {
        var (host, library, _) = Project();
        var wizard = Wizard(host);
        wizard.NextCommand.Execute(null);
        wizard.SelectedTitleBlock = wizard.TitleBlocks.Single(o => o.Kind == TitleBlockChoiceKind.DesignNew);
        Assert.True(wizard.ShowsCorner);
        wizard.Corner = wizard.Corners.Single(c => c.Corner == PlacementCorner.TopLeft);
        wizard.Name = "Pump skid";

        wizard.CreateCommand.Execute(null);

        Assert.Null(wizard.Error);
        var block = Assert.Single(library.TitleBlocks);
        Assert.Equal(("user/pump-skid-title-block", "user.local"), (block.Id, block.SourceLibrary));
        var placement = Assert.Single(library.PlotFrames.Single(f => f.Id == "user/pump-skid").TitleBlocks);
        Assert.Equal((block.Id, PlacementCorner.TopLeft), (placement.Block.Id, placement.Corner));
        Assert.Contains(host.Opened, o => o.EndsWith("|user/pump-skid", StringComparison.Ordinal));
        Assert.Contains(host.Opened, o => o.EndsWith("|" + block.Id, StringComparison.Ordinal));
    }

    /// <summary>CR-36 b: Duplicate starts the three steps on the chosen frame, keeping its title blocks and naming it a copy.</summary>
    [Fact]
    public void Duplicate_StartsOnTheFrame_KeepsItsTitleBlocks_AndNamesItACopy()
    {
        var (host, _, _) = Project();
        var frame = Revisions() with { Names = ValueDictionary.Create([new KeyValuePair<string, string>("en", "A3 revisions")]) };

        var wizard = Wizard(host, frame);

        Assert.Equal(frame.Id, wizard.SelectedStart?.Frame.Id);
        Assert.Equal(TitleBlockChoiceKind.Keep, wizard.SelectedTitleBlock?.Kind);
        Assert.Equal("A3 revisions (copy)", wizard.Name);
        Assert.Equal(frame.TitleBlocks, wizard.Build().TitleBlocks);
    }

    [Fact]
    public void ForThisProjectOnly_ANewTitleBlockIsNotOffered_AndNoneLeavesThePageWithoutOne()
    {
        var (host, _, store) = Project();
        var wizard = Wizard(host);
        wizard.Target = wizard.Targets.Single(t => t.IsProject);

        Assert.DoesNotContain(wizard.TitleBlocks, o => o.Kind == TitleBlockChoiceKind.DesignNew);
        wizard.SelectedTitleBlock = wizard.TitleBlocks.Single(o => o.Kind == TitleBlockChoiceKind.None);
        wizard.Name = "Plain";
        wizard.CreateCommand.Execute(null);

        Assert.Null(wizard.Error);
        Assert.Empty(store.Current.PlotFrames["mine/plain"].TitleBlocks);
    }

    // Review fixes ----------------------------------------------------------------------------------------------------------------

    [Fact]
    public void AnIdTakenInAShadowedSource_IsStillTaken_ForSaveAndImport()
    {
        var library = new FakeLibraryService(FakeLibraryService.User("a", "A"), FakeLibraryService.User("b", "B"), FakeLibraryService.Bundled());
        var host = new TestHost(library);
        library.PlotFrameList.Add(Revisions("x/foo", "a")); // A wins; B holds one too
        library.PlotFrameList.Add(Revisions("x/foo", "b"));
        var inB = new PlotFrameTarget("b", "B");

        var wizard = Wizard(host);
        wizard.Target = inB;
        wizard.Name = "Foo";
        wizard.Id = "x/foo";
        wizard.CreateCommand.Execute(null);
        Assert.Equal(PlotFrameStrings.Format(PlotFrameStrings.FormIdTaken, "x/foo", "B"), wizard.Error);

        var (frame, error) = PlotFrameOperations.Import(host, library.WritePlotFrameFile(Revisions("x/foo", "a")), inB);
        Assert.Null(frame);
        Assert.Equal(PlotFrameStrings.Format(PlotFrameStrings.ImportExists, "x/foo", "B"), error);
    }

    [Fact]
    public void TheNamesOfOtherLanguages_SurviveAnEditOfTheForm()
    {
        var frame = Revisions() with
        {
            Names = ValueDictionary.Create([new KeyValuePair<string, string>("en", "A3"), new("vi", "A3 vi"), new("de", "A3 de"), new("fr", "A3 fr")]),
        };
        var draft = PlotFrameDraft.From(frame);
        draft.MarginLeftMm = 30;
        draft.NameEn = "A3 renamed";

        var made = draft.ToPlotFrame();

        Assert.Equal(["A3 de", "A3 fr", "A3 renamed", "A3 vi"], [made.Names["de"], made.Names["fr"], made.Names["en"], made.Names["vi"]]);
    }

    [Fact]
    public void ChoosingCustomPaper_NamesItCustom_ExceptForAPaperTheFormDoesNotKnow()
    {
        var a3 = PlotFrameDraft.From(PlotFrameDefaults.Shipped[PlotFrameDefaults.A3LandscapeId]);
        a3.Paper = PlotFrameDraft.CustomPaperName;
        a3.WidthMm = 500;
        Assert.Equal("Custom", a3.ToPlotFrame().Format.Paper);

        var a0 = PlotFrameDraft.From(PlotFrameDefaults.Shipped[PlotFrameDefaults.A3LandscapeId] with { Format = PlotFrameDefaults.Shipped[PlotFrameDefaults.A3LandscapeId].Format with { Paper = "A0" } });
        Assert.Equal("Custom", a0.Paper);
        Assert.Equal("A0", a0.ToPlotFrame().Format.Paper); // its own name is kept while nothing chose another
    }
}

