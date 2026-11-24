// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Model;
using Dcad.Modules.Library.Templates;

namespace Dcad.Modules.Library.Tests;

/// <summary>CR-34 T3: the page of templates - what it lists, what the form makes, what its actions do to the project and the libraries.</summary>
public sealed class TemplatesTests
{
    private static SheetTemplate Revisions(string id = "acme/a3-revisions", string source = "user.local") =>
        SheetTemplateDefaults.Shipped[SheetTemplateDefaults.DcadA3LandscapeId] with
        {
            Id = id,
            SourceLibrary = source,
            Names = ValueDictionary.Create([new KeyValuePair<string, string>("en", "A3 revisions"), new KeyValuePair<string, string>("vi", "A3 sửa đổi")]),
            Blocks = RevisionBlocks(),
        };

    private static ValueList<PageBlock> RevisionBlocks()
    {
        var draft = TemplateDraft.Blank();
        draft.Id = "x/y";
        draft.RevisionTable = true;
        return draft.ToTemplate().Blocks;
    }

    private static (TestHost Host, FakeLibraryService Library, DocumentStore Store) Project()
    {
        var library = Samples.Service();
        var host = new TestHost(library);
        var store = new DocumentStore(ProjectDocument.Create("Harness", DateTimeOffset.UnixEpoch), new CommandContext(library.Catalog));
        host.Store = store;
        return (host, library, store);
    }

    private static Avalonia.Media.Imaging.Bitmap? NoPicture(SheetTemplate template, ProjectDocument? document, int width, string language) => null;

    // The catalog ---------------------------------------------------------------------------------------------------------------

    [Fact]
    public void TheCatalog_ListsEveryTemplateOnce_FromTheProjectTheLibrariesAndDcad()
    {
        var (_, library, store) = Project();
        library.TemplateList.Add(Revisions());
        Assert.True(store.Execute(new Dcad.Core.Commands.Project.SetSheetTemplate(Revisions() with { SourceLibrary = null })).Succeeded);

        var entries = TemplateCatalog.Build(store.Current, library.Templates, "en");

        Assert.Equal(entries.Count, entries.Select(e => e.Id).Distinct().Count());
        var ours = entries.Single(e => e.Id == "acme/a3-revisions");
        Assert.Equal(TemplateOrigin.Project | TemplateOrigin.Library, ours.Origins);
        Assert.Equal("user.local", ours.SourceId);
        Assert.Contains(entries, e => e.Id == SheetTemplateDefaults.A3LandscapeId && e.Origins.HasFlag(TemplateOrigin.Shipped));
        Assert.True(ours.HasRevisionTable);
    }

    [Fact]
    public void TheDefaultComesFirst_ThenByName_AndTheCountsAreThePagesUsingEach()
    {
        var (_, library, store) = Project();
        var page = new Sheet { Id = SheetId.New(), Number = 1, TemplateId = SheetTemplateDefaults.A4LandscapeId };
        Assert.True(store.Execute(new AddSheet(page)).Succeeded);

        var entries = TemplateCatalog.Build(store.Current, library.Templates, "en");

        Assert.True(entries[0].IsDefault);
        Assert.Equal(store.Current.Settings.DefaultSheetTemplateId, entries[0].Id);
        Assert.Equal(1, entries.Single(e => e.Id == SheetTemplateDefaults.A4LandscapeId).PagesUsing);
    }

    [Fact]
    public void AProjectCopyThatDiffersFromTheLibrary_IsFlagged_AndSearchFindsByNameIdOrPaper()
    {
        var (_, library, store) = Project();
        library.TemplateList.Add(Revisions());
        Assert.True(store.Execute(new Dcad.Core.Commands.Project.SetSheetTemplate(Revisions() with { SourceLibrary = null, Description = "older" })).Succeeded);

        var entries = TemplateCatalog.Build(store.Current, library.Templates, "en");

        Assert.True(entries.Single(e => e.Id == "acme/a3-revisions").ProjectCopyDiffers);
        Assert.Equal(["acme/a3-revisions"], TemplateCatalog.Search(entries, "A3 revisions", "en").Select(e => e.Id));
        Assert.Equal(["acme/a3-revisions"], TemplateCatalog.Search(entries, "ACME/a3", "en").Select(e => e.Id));
        Assert.Contains(TemplateCatalog.Search(entries, "a1 landscape", "en"), e => e.Id == SheetTemplateDefaults.A1LandscapeId);
        Assert.Equal("A3 sửa đổi", entries.Single(e => e.Id == "acme/a3-revisions").Template.NameFor("vi"));
    }

    [Fact]
    public void ATemplateAPageUsesOrTheDefault_CannotBeTakenOutOfTheProject()
    {
        var (_, library, store) = Project();
        Assert.True(store.Execute(new AddSheet(new Sheet { Id = SheetId.New(), Number = 1, TemplateId = SheetTemplateDefaults.A3LandscapeId })).Succeeded);
        var entries = TemplateCatalog.Build(store.Current, library.Templates, "en");

        Assert.Equal(TemplateRemovalBlock.Used, TemplateCatalog.WhyNotRemovedFromProject(entries.Single(e => e.Id == SheetTemplateDefaults.A3LandscapeId)));
        Assert.Null(TemplateCatalog.WhyNotRemovedFromProject(entries.Single(e => e.Id == SheetTemplateDefaults.A2LandscapeId)));
    }

    // The form's data ----------------------------------------------------------------------------------------------------------

    [Fact]
    public void ABlankDraft_IsAnA3WithTheStandardTitleBlock_AndNoBlocksOfItsOwn()
    {
        var draft = TemplateDraft.Blank();
        draft.Id = "acme/blank";

        var template = draft.ToTemplate();

        Assert.Equal(("A3", 420.0, 297.0, true), (template.Paper, template.WidthMm, template.HeightMm, template.HasTitleBlock));
        Assert.Empty(template.Blocks);
        Assert.Empty(draft.Errors(forLibrary: true));
    }

    [Fact]
    public void TheRevisionTable_MakesTheTitleBlockAndAnAdjacentTable_AndReadsBackAsTheSameForm()
    {
        var draft = TemplateDraft.Blank();
        draft.Id = "acme/with-revisions";
        draft.RevisionTable = true;
        draft.RevisionRows = 7;

        var template = draft.ToTemplate();
        var table = template.Blocks.OfType<TableBlock>().Single();

        Assert.Equal(2, template.Blocks.Count);
        Assert.Equal((7, 40.0, TableBlock.RevisionsSource), (table.Rows, table.OffsetYMm, table.Source));
        Assert.Equal(180.0, table.WidthMm);
        var again = TemplateDraft.From(template);
        Assert.True(again.OwnsBlocks);
        Assert.Equal((true, 7), (again.RevisionTable, again.RevisionRows));
        Assert.Equal(template, again.ToTemplate());
    }

    [Fact]
    public void ATemplateWithBlocksTheFormCannotSay_KeepsThemWhenOnlyThePaperChanges()
    {
        var custom = SheetTemplateDefaults.Shipped[SheetTemplateDefaults.A3LandscapeId] with
        {
            Id = "acme/own",
            Blocks = [new CellBlock { Id = "own", Width = 100, Height = 20, Frame = true }],
        };

        var draft = TemplateDraft.From(custom);
        draft.MarginLeftMm = 30;
        draft.HasTitleBlock = true;
        draft.RevisionTable = true; // the form cannot touch what it does not own

        var made = draft.ToTemplate();

        Assert.False(draft.OwnsBlocks);
        Assert.Equal(custom.Blocks, made.Blocks);
        Assert.Equal(30, made.MarginLeftMm);
    }

    [Fact]
    public void ThePaperChoice_SetsTheSizeAndTheZoneGrid_ForTheOrientation()
    {
        var draft = TemplateDraft.Blank();

        draft.UsePaper("A4", PaperOrientation.Portrait);

        Assert.Equal((210.0, 297.0, 4, 6), (draft.WidthMm, draft.HeightMm, draft.ZoneColumns, draft.ZoneRows));
        draft.Orientation = PaperOrientation.Landscape; // changing the orientation turns the same paper
        Assert.Equal((297.0, 210.0, 6, 4), (draft.WidthMm, draft.HeightMm, draft.ZoneColumns, draft.ZoneRows));
    }

    [Fact]
    public void TheDraft_SaysWhatIsWrong_InWords()
    {
        var draft = TemplateDraft.Blank();

        Assert.Equal([TemplateStrings.FormIdEmpty], draft.Errors(forLibrary: true));
        draft.Id = "No Namespace";
        Assert.Contains(TemplateStrings.FormIdInvalid, draft.Errors(forLibrary: true));
        Assert.DoesNotContain(TemplateStrings.FormIdInvalid, draft.Errors(forLibrary: false)); // a project id may be anything
        draft.Id = "acme/ok";
        draft.RevisionTable = true;
        draft.RevisionRows = 0;
        Assert.Contains(TemplateStrings.FormRevisionRowsInvalid, draft.Errors(forLibrary: true));
        draft.RevisionRows = 3;
        draft.MarginLeftMm = 500;
        Assert.NotEmpty(draft.Errors(forLibrary: true)); // no room to draw on
    }

    // The actions ---------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Save_GoesToTheChosenLibrary_OrIntoTheProject()
    {
        var (host, library, store) = Project();
        var draft = TemplateDraft.Blank();
        draft.Id = "acme/new";

        Assert.Null(TemplateOperations.Save(host, draft.ToTemplate(), new TemplateTarget("user.local", "My library")));
        Assert.Contains(library.Templates, t => t.Id == "acme/new" && t.SourceLibrary == "user.local");
        Assert.NotNull(TemplateOperations.Save(host, draft.ToTemplate(), new TemplateTarget("acme", "ACME"))); // read-only

        var steps = store.UndoSteps.Count;
        Assert.Null(TemplateOperations.Save(host, draft.ToTemplate(), new TemplateTarget(null, "This project only")));
        Assert.True(store.Current.SheetTemplates.ContainsKey("acme/new"));
        Assert.Equal(steps + 1, store.UndoSteps.Count);
    }

    [Fact]
    public void SetDefault_PutsACopyIntoTheProject_AndMakesItTheDefault_InOneUndoStep()
    {
        var (host, library, store) = Project();
        library.TemplateList.Add(Revisions());
        var entry = TemplateCatalog.Build(store.Current, library.Templates, "en").Single(e => e.Id == "acme/a3-revisions");
        var steps = store.UndoSteps.Count;

        Assert.Null(TemplateOperations.SetDefault(host, entry));

        Assert.Equal("acme/a3-revisions", store.Current.Settings.DefaultSheetTemplateId);
        Assert.True(store.Current.SheetTemplates.ContainsKey("acme/a3-revisions"));
        Assert.Equal(steps + 1, store.UndoSteps.Count);
        store.Undo();
        Assert.False(store.Current.SheetTemplates.ContainsKey("acme/a3-revisions"));
        Assert.Equal(SheetTemplateDefaults.A3LandscapeId, store.Current.Settings.DefaultSheetTemplateId);
    }

    [Fact]
    public void RemoveFromProject_IsRefusedWhilePagesUseIt_AndSaysHowMany()
    {
        var (host, library, store) = Project();
        Assert.True(store.Execute(new Dcad.Core.Commands.Project.SetSheetTemplate(Revisions() with { SourceLibrary = null })).Succeeded);
        Assert.True(store.Execute(new AddSheet(new Sheet { Id = SheetId.New(), Number = 1, TemplateId = "acme/a3-revisions" })).Succeeded);
        Assert.True(store.Execute(new AddSheet(new Sheet { Id = SheetId.New(), Number = 2, TemplateId = "acme/a3-revisions" })).Succeeded);

        var entry = TemplateCatalog.Build(store.Current, library.Templates, "en").Single(e => e.Id == "acme/a3-revisions");
        var refused = TemplateOperations.RemoveFromProject(host, entry);

        Assert.Equal(TemplateStrings.Format(TemplateStrings.BlockedUsed, "acme/a3-revisions", 2), refused);
        Assert.True(store.Current.SheetTemplates.ContainsKey("acme/a3-revisions"));
    }

    [Fact]
    public void RemoveFromProject_TakesAnUnusedCopyOut_AndTheDefaultIsRefused()
    {
        var (host, library, store) = Project();
        Assert.True(store.Execute(new Dcad.Core.Commands.Project.SetSheetTemplate(Revisions() with { SourceLibrary = null })).Succeeded);
        var entries = TemplateCatalog.Build(store.Current, library.Templates, "en");

        Assert.Null(TemplateOperations.RemoveFromProject(host, entries.Single(e => e.Id == "acme/a3-revisions")));
        Assert.False(store.Current.SheetTemplates.ContainsKey("acme/a3-revisions"));
        Assert.Equal(
            TemplateStrings.Format(TemplateStrings.BlockedDefault, SheetTemplateDefaults.A3LandscapeId),
            TemplateOperations.RemoveFromProject(host, entries.Single(e => e.IsDefault)));
    }

    [Fact]
    public void DeleteFromLibrary_RemovesTheLibraryFile_AndTheProjectKeepsItsCopy()
    {
        var (host, library, store) = Project();
        library.TemplateList.Add(Revisions());
        Assert.True(store.Execute(new Dcad.Core.Commands.Project.SetSheetTemplate(Revisions() with { SourceLibrary = null })).Succeeded);
        var entry = TemplateCatalog.Build(store.Current, library.Templates, "en").Single(e => e.Id == "acme/a3-revisions");

        Assert.Null(TemplateOperations.DeleteFromLibrary(host, entry));

        Assert.DoesNotContain(library.Templates, t => t.Id == "acme/a3-revisions");
        Assert.True(store.Current.SheetTemplates.ContainsKey("acme/a3-revisions"));
    }

    [Fact]
    public void UseLibraryVersion_ReplacesTheProjectsCopy_WithTheLibrarys()
    {
        var (host, library, store) = Project();
        library.TemplateList.Add(Revisions() with { Description = "newer" });
        Assert.True(store.Execute(new Dcad.Core.Commands.Project.SetSheetTemplate(Revisions() with { SourceLibrary = null, Description = "older" })).Succeeded);
        var entry = TemplateCatalog.Build(store.Current, library.Templates, "en").Single(e => e.Id == "acme/a3-revisions");

        Assert.Null(TemplateOperations.UseLibraryVersion(host, entry));

        Assert.Equal("newer", store.Current.SheetTemplates["acme/a3-revisions"].Description);
    }

    [Fact]
    public void ExportThenImport_BringsATemplateBack_ButNotOverOneThatIsThere()
    {
        var (host, library, _) = Project();
        var target = new TemplateTarget("user.local", "My library");
        var file = library.WriteTemplateFile(Revisions("acme/exported"));

        var (imported, error) = TemplateOperations.Import(host, file, target);
        Assert.Null(error);
        Assert.Equal("acme/exported", imported!.Id);
        Assert.Contains(library.Templates, t => t.Id == "acme/exported");

        var (again, refusal) = TemplateOperations.Import(host, file, target);
        Assert.Null(again);
        Assert.Equal(TemplateStrings.Format(TemplateStrings.ImportExists, "acme/exported", "My library"), refusal);
        Assert.Null(TemplateOperations.Import(host, [1, 2, 3], target).Template);
    }

    [Fact]
    public void TheTargets_AreTheWritableSources_ThenTheProject()
    {
        var (host, _, _) = Project();

        Assert.Equal(["user.local", null], TemplateOperations.Targets(host).Select(t => t.SourceId));
        host.Store = null;
        Assert.Equal(["user.local"], TemplateOperations.Targets(host).Select(t => t.SourceId));
    }

    // The page -----------------------------------------------------------------------------------------------------------------

    [Fact]
    public void ThePage_ListsTheCards_FiltersThem_AndFollowsTheLibraries()
    {
        var (host, library, _) = Project();
        using var page = new TemplatesViewModel(host, "en");
        var all = page.Cards.Count;

        page.ShowLibraryCommand.Execute(null);
        Assert.Empty(page.Cards);
        library.TemplateList.Add(Revisions());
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
        library.TemplateList.Add(Revisions());
        using var page = new TemplatesViewModel(host, "en");
        page.Selected = page.Cards.Single(c => c.Id == "acme/a3-revisions");

        page.SetDefaultCommand.Execute(null);
        Assert.Equal("acme/a3-revisions", store.Current.Settings.DefaultSheetTemplateId);
        Assert.True(page.Cards[0].IsDefault);

        page.Selected = page.Cards.Single(c => c.Id == "acme/a3-revisions");
        page.DeleteFromLibraryCommand.Execute(null);
        Assert.True(page.HasPendingDelete);
        Assert.Contains("My library", page.DeleteQuestion, StringComparison.Ordinal);
        Assert.Contains(library.Templates, t => t.Id == "acme/a3-revisions"); // nothing is deleted until it is confirmed
        page.CancelDeleteCommand.Execute(null);
        Assert.False(page.HasPendingDelete);
        page.DeleteFromLibraryCommand.Execute(null);
        page.ConfirmDeleteCommand.Execute(null);
        Assert.DoesNotContain(library.Templates, t => t.Id == "acme/a3-revisions");
    }

    [Fact]
    public void ABuiltInTemplate_CannotBeEdited_OrDeleted_ButCanBeMadeTheDefault()
    {
        var (host, _, _) = Project();
        using var page = new TemplatesViewModel(host, "en");
        page.Selected = page.Cards.Single(c => c.Id == SheetTemplateDefaults.A4PortraitId); // shipped, not yet in the project

        Assert.False(page.CanEdit);
        Assert.False(page.CanDeleteFromLibrary);
        Assert.False(page.CanRemoveFromProject);
        Assert.True(page.CanSetDefault);
    }

    [Fact]
    public void TheForm_SuggestsAnIdFromTheName_UntilItIsTyped_AndSavesToTheLibrary()
    {
        var (host, library, _) = Project();
        using var form = new TemplateFormViewModel(host, TemplateDraft.Blank(), isNew: true, fixedTarget: null, "en", NoPicture);

        form.Draft.NameEn = "Machine A3";
        Assert.Equal("user/machine-a3", form.Draft.Id);
        form.Draft.Id = "acme/mine";
        form.Draft.NameEn = "Machine A3 v2";
        Assert.Equal("acme/mine", form.Draft.Id); // typed by hand: left alone

        form.SaveCommand.Execute(null);

        Assert.Null(form.Error);
        Assert.Contains(library.Templates, t => t.Id == "acme/mine" && t.SourceLibrary == "user.local");
    }

    [Fact]
    public void TheForm_RefusesAnIdTheLibraryHas_AndABadOne_WithoutSavingAnything()
    {
        var (host, library, _) = Project();
        library.TemplateList.Add(Revisions());
        using var form = new TemplateFormViewModel(host, TemplateDraft.Blank(), isNew: true, fixedTarget: null, "en", NoPicture);
        form.Draft.Id = "acme/a3-revisions";

        form.SaveCommand.Execute(null);
        Assert.Equal(TemplateStrings.Format(TemplateStrings.FormIdTaken, "acme/a3-revisions", "My library"), form.Error);

        form.Draft.Id = "Bad Id";
        form.SaveCommand.Execute(null);
        Assert.Equal(TemplateStrings.FormIdInvalid, form.Error);
        Assert.Single(library.Templates);
    }

    [Fact]
    public void EditingALibraryTemplate_KeepsItsId_AndWritesTheChangeBackToItsLibrary()
    {
        var (host, library, _) = Project();
        library.TemplateList.Add(Revisions());
        var draft = TemplateDraft.From(library.Templates[0]);
        using var form = new TemplateFormViewModel(host, draft, isNew: false, new TemplateTarget("user.local", "My library"), "en", NoPicture);

        form.Draft.Description = "edited";
        form.Draft.RevisionRows = 9;
        form.SaveCommand.Execute(null);

        Assert.Null(form.Error);
        var saved = Assert.Single(library.Templates);
        Assert.Equal(("acme/a3-revisions", "edited"), (saved.Id, saved.Description));
        Assert.Equal(9, saved.Blocks.OfType<TableBlock>().Single().Rows);
    }

    // Review fixes ----------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Edit_StartsFromTheCopyOfThePlaceItIsSavedTo_NotFromTheOtherOne()
    {
        var (host, library, store) = Project();
        library.TemplateList.Add(Revisions() with { Description = "from the library" });
        Assert.True(store.Execute(new Dcad.Core.Commands.Project.SetSheetTemplate(Revisions() with { SourceLibrary = null, Description = "from the project" })).Succeeded);
        var entry = TemplateCatalog.Build(store.Current, library.Templates, "en").Single(e => e.Id == "acme/a3-revisions");

        Assert.Equal("from the project", entry.Template.Description); // the project copy is the one that applies
        Assert.Equal("from the library", TemplateOperations.EditedCopy(host, entry, new TemplateTarget("user.local", "My library")).Description);
        Assert.Equal("from the project", TemplateOperations.EditedCopy(host, entry, new TemplateTarget(null, "This project only")).Description);
    }

    [Fact]
    public void AnIdTakenInAShadowedSource_IsStillTaken_ForSaveAndImport()
    {
        var library = new FakeLibraryService(FakeLibraryService.User("a", "A"), FakeLibraryService.User("b", "B"), FakeLibraryService.Bundled());
        var host = new TestHost(library);
        library.TemplateList.Add(Revisions("x/foo", "a")); // A wins; B holds one too
        library.TemplateList.Add(Revisions("x/foo", "b"));
        var inB = new TemplateTarget("b", "B");

        var draft = TemplateDraft.Blank();
        draft.Id = "x/foo";
        using var form = new TemplateFormViewModel(host, draft, isNew: true, inB, "en", (_, _, _, _) => null);
        form.SaveCommand.Execute(null);
        Assert.Equal(TemplateStrings.Format(TemplateStrings.FormIdTaken, "x/foo", "B"), form.Error);

        var (template, error) = TemplateOperations.Import(host, library.WriteTemplateFile(Revisions("x/foo", "a")), inB);
        Assert.Null(template);
        Assert.Equal(TemplateStrings.Format(TemplateStrings.ImportExists, "x/foo", "B"), error);
    }

    [Fact]
    public void TheNamesOfOtherLanguages_SurviveAnEditOfTheForm()
    {
        var template = Revisions() with
        {
            Names = ValueDictionary.Create([new KeyValuePair<string, string>("en", "A3"), new("vi", "A3 vi"), new("de", "A3 de"), new("fr", "A3 fr")]),
        };
        var draft = TemplateDraft.From(template);
        draft.MarginLeftMm = 30;
        draft.NameEn = "A3 renamed";

        var made = draft.ToTemplate();

        Assert.Equal(["A3 de", "A3 fr", "A3 renamed", "A3 vi"], [made.Names["de"], made.Names["fr"], made.Names["en"], made.Names["vi"]]);
    }

    [Fact]
    public void ChoosingCustomPaper_NamesItCustom_ExceptForAPaperTheFormDoesNotKnow()
    {
        var a3 = TemplateDraft.From(SheetTemplateDefaults.Shipped[SheetTemplateDefaults.A3LandscapeId]);
        a3.Paper = TemplateDraft.CustomPaperName;
        a3.WidthMm = 500;
        Assert.Equal("Custom", a3.ToTemplate().Paper);

        var a0 = TemplateDraft.From(SheetTemplateDefaults.Shipped[SheetTemplateDefaults.A3LandscapeId] with { Paper = "A0" });
        Assert.Equal("Custom", a0.Paper);
        Assert.Equal("A0", a0.ToTemplate().Paper); // its own name is kept while nothing chose another
    }
}

