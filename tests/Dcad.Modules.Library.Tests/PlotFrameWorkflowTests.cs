// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Project;
using Dcad.Core.Model;
using Dcad.Modules.Library.Frames;
using Dcad.Modules.Library.PlotFrames;
using Dcad.Modules.Library.PlotFrames.Editing;
using Dcad.Modules.Library.PlotFrames.Editor;
using Dcad.Modules.Library.TitleBlocks;
using Dcad.Sdk.Library;

namespace Dcad.Modules.Library.Tests;

/// <summary>CR-36 d…g: title blocks put on a plot frame from the gallery, edited from where they stand, the updates that follow a save,
/// and frames that open read-only.</summary>
public sealed class PlotFrameWorkflowTests
{
    private const string FrameKind = PlotFrameEditorDocumentKind.KindId;

    private static readonly PlotFrameTarget Mine = new("user.local", "My library");

    private static TitleBlock Company(double height = 40, string description = "Company block") => new()
    {
        Id = "acme/title",
        Description = description,
        WidthMm = 180,
        HeightMm = height,
        Elements = [new RectangleElement { Id = "frame", X = 0, Y = 0, Width = 180, Height = height }],
    };

    private static PlotFrame Frame(string id = "acme/a3", params TitleBlock[] blocks) => PlotFrameDefaults.Shipped[PlotFrameDefaults.DcadA3LandscapePlainId] with
    {
        Id = id,
        TitleBlocks = [.. blocks.Select(b => new TitleBlockPlacement { Block = b })],
    };

    private static PlotFrameEditorViewModel Open(TestHost host, PlotFrame frame, PlotFrameTarget? target = null, bool readOnly = false)
    {
        var at = target ?? Mine;
        var editor = new PlotFrameEditorViewModel(host, new FrameEditSession(frame, at, readOnly), "en");
        FrameEditors.Register(host, FrameKind, PlotFrameEditorOpening.Key(at, frame.Id), editor);
        return editor;
    }

    private static TitleBlockEditorViewModel OpenBlock(TestHost host, string opened) =>
        new(host, TitleBlockEditorOpening.Session(host, opened[(TitleBlockEditorDocumentKind.KindId.Length + 1)..]));

    private static DocumentStore Project(TestHost host, params PlotFrame[] frames)
    {
        var store = new DocumentStore(ProjectDocument.Create("Harness", DateTimeOffset.UnixEpoch), new CommandContext(host.Library.Catalog));
        foreach (var frame in frames)
        {
            Assert.True(store.Execute(new SetPlotFrame(frame)).Succeeded);
        }

        host.Store = store;
        return store;
    }

    // d: where a block goes ------------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(330, 25, PlacementCorner.BottomRight)]
    [InlineData(90, 25, PlacementCorner.BottomLeft)]
    [InlineData(330, 275, PlacementCorner.TopRight)]
    [InlineData(90, 275, PlacementCorner.TopLeft)]
    public void ABlockDroppedNearACorner_SitsInIt(double x, double y, PlacementCorner corner)
    {
        var placed = TitleBlockPlacing.At(Frame(), Company(), new Point2(x, y));

        Assert.Equal((corner, 0.0, 0.0), (placed!.Corner, placed.OffsetXMm, placed.OffsetYMm));
    }

    [Fact]
    public void ABlockDroppedOnAnother_StandsOnTopOfIt_AndOneFarFromEverythingStaysWhereItIs()
    {
        var frame = Frame(blocks: Company());

        var onTop = TitleBlockPlacing.At(frame, RevisionHistoryBlock.Create(3), new Point2(320, 30));
        Assert.Equal((PlacementCorner.BottomRight, 0.0, 40.0), (onTop!.Corner, onTop.OffsetXMm, onTop.OffsetYMm));

        var free = TitleBlockPlacing.At(frame, Company(), new Point2(220, 200));
        var box = frame.BoundsOf(free!);
        Assert.Equal((130.0, 180.0), (box.MinX, box.MinY));
    }

    [Fact]
    public void ABlockLargerThanTheDrawingArea_IsNotPlaced()
    {
        var wide = Company() with { WidthMm = 1000 };

        Assert.Null(TitleBlockPlacing.At(Frame(), wide, new Point2(200, 100)));
    }

    // d: the gallery -------------------------------------------------------------------------------------------------------------

    [Fact]
    public void TheGallery_ListsTheLibrariesBlocks_OneClickedGoesToTheNextPress_AsOneStep_Selected()
    {
        var library = Samples.Service();
        library.TitleBlockList.Add(Company() with { SourceLibrary = "user.local" });
        library.TitleBlockList.Add(RevisionHistoryBlock.Create(3) with { SourceLibrary = "dcad.base" });
        var host = new TestHost(library);
        var editor = Open(host, Frame());
        Assert.Empty(editor.BlockGallery.Cards); // closed: nothing is read or drawn

        Assert.True(editor.Run("titleblock"));
        Assert.Equal(2, editor.BlockGallery.Cards.Count);
        editor.BlockGallery.Search = "company";
        var card = Assert.Single(editor.BlockGallery.Cards);

        editor.BlockGallery.Take(card);
        Assert.Contains("Company block", editor.Hint, StringComparison.Ordinal);
        editor.Drawing.Move(new Point2(330, 25), Dcad.Drawing.ToolModifiers.None, 1);
        Assert.NotEmpty(editor.Drawing.Preview); // the block shows where it would go
        editor.Drawing.Press(new Point2(330, 25), Dcad.Drawing.ToolModifiers.None, 1);

        var placed = Assert.Single(editor.Frame.TitleBlocks);
        Assert.Equal(("acme/title", null, PlacementCorner.BottomRight), (placed.Block.Id, placed.Block.SourceLibrary, placed.Corner));
        Assert.True(editor.IsSelecting);
        Assert.Equal([FrameDrawing.PlacementPrefix + "acme/title"], editor.Drawing.Selection);
        editor.Undo();
        Assert.Empty(editor.Frame.TitleBlocks);
        Assert.False(editor.CanUndo);
    }

    [Fact]
    public void ADraggedCard_IsShownWhileItMoves_PlacedWhereItIsDropped_AndForgottenWhenItLeaves()
    {
        var library = Samples.Service();
        library.TitleBlockList.Add(Company() with { SourceLibrary = "user.local" });
        var editor = Open(new TestHost(library), Frame());

        Assert.False(editor.DragOver("acme/unknown", new Point2(100, 100)));
        Assert.True(editor.DragOver("acme/title", new Point2(90, 25)));
        Assert.NotEmpty(editor.Drawing.Preview);
        editor.DragLeft();
        Assert.True(editor.IsSelecting);

        Assert.True(editor.Drop("acme/title", new Point2(90, 25)));
        Assert.Equal(PlacementCorner.BottomLeft, Assert.Single(editor.Frame.TitleBlocks).Corner);

        var shipped = Open(new TestHost(library), Frame("acme/other"), readOnly: true);
        Assert.False(shipped.Drop("acme/title", new Point2(90, 25)));
        Assert.Empty(shipped.Frame.TitleBlocks);
    }

    [Fact]
    public void ATitleBlockEditor_HasNoGallery_AndSaysSo()
    {
        var library = Samples.Service();
        library.TitleBlockList.Add(Company() with { SourceLibrary = "user.local" });
        var host = new TestHost(library);
        var editor = new TitleBlockEditorViewModel(host, TitleBlockEditorOpening.Session(host, "user.local|acme/title"));

        Assert.True(editor.Run("titleblock"));

        Assert.Null(editor.BlockGallery);
        Assert.Equal(PlotFrameStrings.GalleryOnlyFrames, editor.Message);
    }

    // d: a placed block edited from the frame --------------------------------------------------------------------------------------

    [Fact]
    public void ADoubleClickOnABlockOfTheUsersLibrary_OpensItThere_ElsewhereNothing()
    {
        var library = Samples.Service();
        library.TitleBlockList.Add(Company() with { SourceLibrary = "user.local" });
        var host = new TestHost(library);
        var editor = Open(host, Frame(blocks: Company()));

        Assert.False(editor.OpenAt(new Point2(100, 200)));
        Assert.True(editor.OpenAt(new Point2(320, 30)));

        Assert.Equal([TitleBlockEditorDocumentKind.KindId + ":user.local|acme/title"], host.Opened);
    }

    [Fact]
    public async Task AShippedBlock_IsEditedAsTheFramesOwnCopy_UnderAnIdOfItsOwn_AndItsSaveGoesBackIntoTheFrame()
    {
        var library = Samples.Service();
        library.TitleBlockList.Add(StandardTitleBlock.Create() with { SourceLibrary = "dcad.base" });
        var host = new TestHost(library);
        var frame = Open(host, Frame(blocks: StandardTitleBlock.Create()));
        Assert.True(frame.OpenAt(new Point2(320, 30)));
        var block = OpenBlock(host, Assert.Single(host.Opened));

        Assert.Equal("acme/a3-iso7200", block.Block.Id);
        Assert.False(block.IsReadOnly);
        Assert.False(block.IsDirty); // nothing was changed by looking at it
        Assert.False(block.HasAlsoSave);

        block.Session.Apply(TitleBlockEdits.Description("Ours"));
        Assert.True(await block.SaveAsync());

        var placed = Assert.Single(frame.Frame.TitleBlocks);
        Assert.Equal(("acme/a3-iso7200", "Ours"), (placed.Block.Id, placed.Block.Description));
        Assert.True(frame.IsDirty); // the plot frame itself is still to be saved
        Assert.Empty(FrameEdits.Outdated(frame.Frame, library.TitleBlocks)); // an update from the library never overwrites it
        Assert.Single(library.TitleBlocks); // the shipped one is as it was

        block.Session.Apply(TitleBlockEdits.Description("Ours again"));
        Assert.True(await block.SaveAsync()); // found again under its new id
        Assert.Equal("Ours again", frame.Frame.TitleBlocks[0].Block.Description);

        Assert.True(frame.OpenAt(new Point2(320, 30)));
        Assert.Equal(host.Opened[0], host.Opened[1]); // the same tab
    }

    [Fact]
    public async Task WhenThePlotFrameIsClosed_TheBlocksSaveIsRefused_AndSaysWhy()
    {
        var host = new TestHost(Samples.Service());
        var frame = Open(host, Frame(blocks: Company()));
        frame.OpenAt(new Point2(320, 30));
        var block = OpenBlock(host, Assert.Single(host.Opened));
        block.Session.Apply(TitleBlockEdits.Description("Changed"));

        host.Close(FrameKind, "user.local|acme/a3");

        Assert.False(await block.SaveAsync());
        Assert.Equal(PlotFrameStrings.Format(PlotFrameStrings.FrameClosed, "acme/a3"), block.Message);
        Assert.True(block.IsDirty);
        Assert.Equal("Company block", frame.Frame.TitleBlocks[0].Block.Description);
    }

    [Fact]
    public async Task ABlockMadeTooLargeForTheFrame_IsNotPutBack()
    {
        var host = new TestHost(Samples.Service());
        var frame = Open(host, Frame(blocks: Company()));
        frame.OpenAt(new Point2(320, 30));
        var block = OpenBlock(host, Assert.Single(host.Opened));
        block.Session.Apply(TitleBlockEdits.Width(900));

        Assert.False(await block.SaveAsync());

        Assert.NotNull(block.Message);
        Assert.Equal(180, frame.Frame.TitleBlocks[0].Block.WidthMm);
    }

    [Fact]
    public void ATabOnTheProjectsFrame_ClosesWithTheProject()
    {
        Assert.True(TitleBlockEditorOpening.IsOfProject("@|A3-landscape|mine/a3-landscape-iso7200"));
        Assert.False(TitleBlockEditorOpening.IsOfProject("@user.local|acme/a3|acme/title"));
        Assert.False(TitleBlockEditorOpening.IsOfProject("user.local|acme/title"));
    }

    // e: expressions ---------------------------------------------------------------------------------------------------------------

    [Fact]
    public void ShowExpressions_IsSwitchedByItsAction_AndTheRibbonShowsItPressed()
    {
        var host = new TestHost(Samples.Service());
        var editor = Open(host, Frame());
        var toggle = new FrameEditorRibbon().Toggle(FrameEditorRibbon.ExpressionsItemId, host);

        Assert.False(toggle!.IsOn);
        host.ActiveDocument = new Dcad.Sdk.Ui.DocumentRef(FrameKind, "user.local|acme/a3");
        Assert.True(editor.Run("expressions"));
        Assert.True(editor.ShowExpressions);
        Assert.True(toggle.IsOn);
        editor.Run("expressions");
        Assert.False(toggle.IsOn);
    }

    // f: a title block saved, the frames that use it ---------------------------------------------------------------------------------

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ABlockSaved_UpdatesTheLibrarysFramesThatUseIt_InTheSameSave_UnlessItIsUnticked(bool also)
    {
        var library = Samples.Service();
        library.TitleBlockList.Add(Company() with { SourceLibrary = "user.local" });
        library.PlotFrameList.Add(Frame("acme/a3", Company()) with { SourceLibrary = "user.local" });
        library.PlotFrameList.Add(Frame("acme/a4", Company()) with { SourceLibrary = "user.local" });
        library.PlotFrameList.Add(Frame("acme/plain") with { SourceLibrary = "user.local" });
        library.PlotFrameList.Add(Frame("other/a3", Company()) with { SourceLibrary = "acme" }); // read-only
        var host = new TestHost(library);
        var block = new TitleBlockEditorViewModel(host, TitleBlockEditorOpening.Session(host, "user.local|acme/title"));
        Assert.Equal(PlotFrameStrings.Format(PlotFrameStrings.AlsoUpdateFrames, 2), block.AlsoSaveText);
        Assert.True(block.AlsoSave); // checked by default

        block.AlsoSave = also;
        block.Session.Apply(TitleBlockEdits.Description("Newer"));
        Assert.True(await block.SaveAsync());

        var expected = also ? "Newer" : "Company block";
        Assert.All(library.PlotFrames.Where(f => f.SourceLibrary == "user.local" && f.TitleBlocks.Count > 0), f => Assert.Equal(expected, f.TitleBlocks[0].Block.Description));
        Assert.Equal("Company block", library.PlotFrames.Single(f => f.Id == "other/a3").TitleBlocks[0].Block.Description);
        Assert.Equal(also, host.Reports.Contains(PlotFrameStrings.Format(PlotFrameStrings.FramesUpdated, 2)));
    }

    [Fact]
    public void AnOpenPlotFrame_TakesTheBlockToo_AndIsWrittenOnlyWhenNothingElseWasUnsaved()
    {
        var library = Samples.Service();
        library.TitleBlockList.Add(Company() with { SourceLibrary = "user.local" });
        library.PlotFrameList.Add(Frame("acme/a3", Company()) with { SourceLibrary = "user.local" });
        library.PlotFrameList.Add(Frame("acme/a4", Company()) with { SourceLibrary = "user.local" });
        var host = new TestHost(library);
        var clean = Open(host, Frame("acme/a3", Company()));
        var dirty = Open(host, Frame("acme/a4", Company()));
        dirty.Session.Apply(FrameEdits.Description("being worked on"));
        var project = Open(host, Frame("mine/a3", Company()), new PlotFrameTarget(null, "This project"));

        var update = TitleBlockUse.Update(host, Company(description: "Newer"), libraryFrames: true);

        Assert.Equal((1, 2, 0), (update.Saved, update.Changed, update.Skipped.Count));
        Assert.All([clean, dirty, project], e => Assert.Equal("Newer", e.Frame.TitleBlocks[0].Block.Description));
        Assert.Equal((false, true, true), (clean.IsDirty, dirty.IsDirty, project.IsDirty));
        Assert.Equal("Company block", library.PlotFrames.Single(f => f.Id == "acme/a4").TitleBlocks[0].Block.Description);
    }

    [Fact]
    public void AFrameTheBlockNoLongerFits_IsLeftAsItIs_AndNamed()
    {
        var library = Samples.Service();
        library.PlotFrameList.Add(Frame("acme/a3", Company()) with { SourceLibrary = "user.local" });

        var update = TitleBlockUse.Update(new TestHost(library), Company(height: 900), libraryFrames: true);

        Assert.Equal((0, 0), (update.Saved, update.Changed));
        Assert.Contains("acme/a3", Assert.Single(update.Skipped), StringComparison.Ordinal);
        Assert.Equal(40, library.PlotFrames[0].TitleBlocks[0].Block.HeightMm);
    }

    [Fact]
    public async Task AProjectsCopyOfALibraryFrame_GoesBackToTheLibrary_OnlyWhenTicked()
    {
        var library = Samples.Service();
        library.PlotFrameList.Add(Frame("acme/a3") with { SourceLibrary = "user.local" });
        var host = new TestHost(library);
        var store = Project(host, Frame("acme/a3"));
        var editor = new PlotFrameEditorViewModel(host, PlotFrameEditorOpening.Session(host, "|acme/a3"), "en");
        Assert.Equal(PlotFrameStrings.Format(PlotFrameStrings.AlsoSaveToLibrary, "My library"), editor.AlsoSaveText);
        Assert.False(editor.AlsoSave);

        editor.Session.Apply(FrameEdits.Description("one"));
        Assert.True(await editor.SaveAsync());
        Assert.Equal(PlotFrameStrings.Format(PlotFrameStrings.AlsoSaveReplaces, "My library"), editor.AlsoSaveText); // the library's is another now
        Assert.Equal(("one", string.Empty), (store.Current.PlotFrames["acme/a3"].Description, library.PlotFrames[0].Description));

        editor.AlsoSave = true;
        editor.Session.Apply(FrameEdits.Description("two"));
        Assert.True(await editor.SaveAsync());
        Assert.Equal(("two", "two"), (store.Current.PlotFrames["acme/a3"].Description, library.PlotFrames[0].Description));
    }

    // f: the project's notice ----------------------------------------------------------------------------------------------------------

    [Fact]
    public void FramesOfTheProject_ThatAreNotAsInTheLibrary_AreCounted_Reviewed_AndUpdatedInOneStep()
    {
        var library = Samples.Service();
        library.PlotFrameList.Add(Frame("acme/a3") with { SourceLibrary = "user.local", Description = "newer" });
        library.TitleBlockList.Add(Company(description: "Newer") with { SourceLibrary = "user.local" });
        var host = new TestHost(library);
        var store = Project(host, Frame("acme/a3"), Frame("mine/own", Company())); // the second is the project's only, with an older block
        using var page = new PlotFramesViewModel(host, "en");
        Assert.Equal(2, page.UpdateCount);

        page.ReviewCommand.Execute(null);
        Assert.Equal(["acme/a3", "mine/own"], page.Cards.Select(c => c.Id).Order(StringComparer.Ordinal));
        var steps = store.UndoSteps.Count;
        page.UpdateAllCommand.Execute(null);

        Assert.False(page.HasUpdates);
        Assert.True(page.IsAll); // nothing left to review
        Assert.Equal(steps + 1, store.UndoSteps.Count);
        Assert.Equal("newer", store.Current.PlotFrames["acme/a3"].Description);
        Assert.Equal("Newer", store.Current.PlotFrames["mine/own"].TitleBlocks[0].Block.Description);
        store.Undo();
        Assert.Equal(2, page.UpdateCount);
    }

    [Fact]
    public void TheStandardBlockAtAnotherSize_IsNotAnOlderOne()
    {
        TitleBlock[] library = [StandardTitleBlock.Create()];

        Assert.Null(PlotFrameCatalog.NewerBlock(StandardTitleBlock.Create(180, 35), library));
        Assert.NotNull(PlotFrameCatalog.NewerBlock(StandardTitleBlock.Create(180, 35) with { Description = "older" }, library));
        Assert.NotNull(PlotFrameCatalog.NewerBlock(StandardTitleBlock.Create(), [StandardTitleBlock.Create() with { Description = "the company's" }]));
    }

    // g: the page, and frames that cannot be changed -------------------------------------------------------------------------------------

    [Fact]
    public void ThePage_ShowsAChosenFrame_SaysWhereItIs_AndHandsItToThePlotFrameDialog()
    {
        var library = Samples.Service();
        library.PlotFrameList.Add(Frame("acme/a3", Company()) with { SourceLibrary = "user.local", Names = ValueDictionary.Create([new KeyValuePair<string, string>("en", "Machine A3")]) });
        var host = new TestHost(library);
        Project(host);
        using var page = new PlotFramesViewModel(host, "en");
        Assert.True(page.HasSelection); // the detail is never empty

        page.Selected = page.Cards.Single(c => c.Id == "acme/a3");
        Assert.Equal(("My library", string.Empty), (page.Selected.Where, page.Selected.AlsoIn));
        Assert.Equal(PlotFrameStrings.Format(PlotFrameStrings.DetailTitleBlocks, "Company block"), page.Selected.TitleBlocksLine);
        Assert.Equal(PlotFrameStrings.Format(PlotFrameStrings.ActionDeleteFrom, "My library"), page.DeleteLabel);
        page.UseCommand.Execute(null);
        Assert.Contains("run PLOTFRAME acme/a3", host.Reports);

        page.SetDefaultCommand.Execute(null);
        var card = page.Cards.Single(c => c.Id == "acme/a3");
        Assert.Equal((PlotFrameStrings.WhereProject, PlotFrameStrings.Format(PlotFrameStrings.AlsoIn, "My library")), (card.Where, card.AlsoIn));

        page.Selected = card;
        page.DesignCommand.Execute(null);
        Assert.Equal(FrameKind + ":|acme/a3", host.Opened[^1]); // the copy that is shown is the one that is edited
    }

    [Fact]
    public void AShippedFrame_OpensReadOnly_SaysSo_AndHasNothingToSave()
    {
        var host = new TestHost(Samples.Service());
        using var page = new PlotFramesViewModel(host, "en");
        page.Selected = page.Cards.Single(c => c.Id == PlotFrameDefaults.DcadA2LandscapeId);

        page.DesignCommand.Execute(null);
        PlotFrameEditorOpening.OpenById(host, PlotFrameDefaults.DcadA2LandscapeId);

        var key = FrameKind + ":" + PlotFrameEditorOpening.ShippedSource + "|" + PlotFrameDefaults.DcadA2LandscapeId;
        Assert.Equal([key, key], host.Opened);
        var editor = new PlotFrameEditorViewModel(host, PlotFrameEditorOpening.Session(host, key[(FrameKind.Length + 1)..]), "en");
        Assert.Equal(PlotFrameDefaults.Shipped[PlotFrameDefaults.DcadA2LandscapeId], editor.Frame);
        Assert.Equal((true, false), (editor.IsReadOnly, editor.IsDirty));
        Assert.Equal(PlotFrameStrings.Format(PlotFrameStrings.ReadOnlyNote, PlotFrameStrings.WhereShipped), editor.ReadOnlyNote);
        Assert.Empty(editor.AlsoSaveText);

        PlotFrameEditorOpening.OpenById(host, "acme/none");
        Assert.Contains(PlotFrameStrings.Format(PlotFrameStrings.NoSuchPlotFrame, "acme/none"), host.Reports);
    }

    [Fact]
    public void ATitleBlockOfAReadOnlyLibrary_IsDuplicatedIntoTheUsers_AndOpened()
    {
        var library = Samples.Service();
        library.TitleBlockList.Add(Company() with { SourceLibrary = "acme" });
        var host = new TestHost(library);
        var editor = new TitleBlockEditorViewModel(host, TitleBlockEditorOpening.Session(host, "acme|acme/title"));
        Assert.Equal(PlotFrameStrings.Format(PlotFrameStrings.ReadOnlyNote, "ACME vehicle"), editor.ReadOnlyNote);

        editor.DuplicateCommand.Execute(null);
        editor.DuplicateCommand.Execute(null);

        Assert.Equal(["acme/title-copy", "acme/title-copy-2"], library.TitleBlocks.Where(b => b.SourceLibrary == "user.local").Select(b => b.Id));
        Assert.Equal(TitleBlockEditorDocumentKind.KindId + ":user.local|acme/title-copy", host.Opened[0]);
    }

    [Fact]
    public void ANewTitleBlock_MayBeNamedPlainly_AndGetsItsIdFromTheLibrary()
    {
        var host = new TestHost(Samples.Service());

        TitleBlockEditorOpening.New(host, "Machine block");
        TitleBlockEditorOpening.New(host, "acme/other");
        TitleBlockEditorOpening.New(host, " ");

        Assert.Equal([TitleBlockEditorDocumentKind.KindId + ":user.local|user/machine-block", TitleBlockEditorDocumentKind.KindId + ":user.local|acme/other"], host.Opened);
        Assert.Contains(PlotFrameStrings.NeedANewTitleBlockId, host.Reports);
    }

    [Fact]
    public void TheTitleBlocksTab_NamesTheFramesThatUseABlock()
    {
        var library = Samples.Service();
        library.TitleBlockList.Add(Company() with { SourceLibrary = "user.local" });
        library.PlotFrameList.Add(Frame("acme/a3", Company()) with { SourceLibrary = "user.local" });
        using var tab = new TitleBlocksViewModel(new TestHost(library), "en") { IsShown = true };

        Assert.Equal(["acme/a3"], Assert.Single(tab.Cards).PlacedBy);
        Assert.Equal(PlotFrameStrings.Format(PlotFrameStrings.DetailUsedBy, "acme/a3"), tab.Selected!.UsedByLine);
    }
}
