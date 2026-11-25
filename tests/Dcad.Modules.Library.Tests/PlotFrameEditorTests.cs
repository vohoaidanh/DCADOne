// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Commands;
using Dcad.Core.Model;
using Dcad.Modules.Library.PlotFrames;
using Dcad.Modules.Library.PlotFrames.Editing;
using Dcad.Modules.Library.PlotFrames.Editor;

namespace Dcad.Modules.Library.Tests;

/// <summary>CR-35 step 4: the plot frame editor - its session and named edits, the table of fields, the way a tab is named and opened, the save.</summary>
public sealed class PlotFrameEditorTests
{
    private static readonly PlotFrameTarget Mine = new("user.local", "My library");

    private static PlotFrame A3() => PlotFrameDefaults.Shipped[PlotFrameDefaults.DcadA3LandscapeId] with { Id = "acme/a3" };

    private static (TestHost Host, FakeLibraryService Library, DocumentStore Store) Project()
    {
        var library = Samples.Service();
        var host = new TestHost(library);
        var store = new DocumentStore(ProjectDocument.Create("Harness", DateTimeOffset.UnixEpoch), new CommandContext(library.Catalog));
        host.Store = store;
        return (host, library, store);
    }

    private static PlotFrameEditorViewModel Editor(TestHost host, FrameEditSession session) => new(host, session, "en");

    // The session -------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void AnEdit_IsOneUndoStep_AndUndoAndRedoWalkTheHistory()
    {
        var session = new FrameEditSession(A3(), Mine);

        Assert.False(session.IsDirty);
        Assert.True(session.Apply(FrameEdits.Paper("A2", PaperOrientation.Landscape)));
        Assert.True(session.Apply(FrameEdits.Margin(MarginSide.Left, 30)));

        Assert.Equal((594.0, 420.0, 12, 8), (session.State.Format.WidthMm, session.State.Format.HeightMm, session.State.Format.Grid.Columns, session.State.Format.Grid.Rows));
        Assert.Equal(30, session.State.Format.MarginLeftMm);
        Assert.True(session.IsDirty);
        Assert.Contains("30", session.UndoDescription);

        session.Undo();
        Assert.Equal(20, session.State.Format.MarginLeftMm);
        Assert.True(session.CanRedo);
        session.Undo();
        Assert.False(session.IsDirty); // back at what was opened
        session.Redo();
        session.Redo();
        Assert.Equal(30, session.State.Format.MarginLeftMm);
    }

    [Fact]
    public void AnEditThatChangesNothing_IsNotAStep_AndAReadOnlySessionTakesNone()
    {
        var session = new FrameEditSession(A3(), Mine);
        var locked = new FrameEditSession(A3(), Mine, readOnly: true);

        Assert.False(session.Apply(FrameEdits.Margin(MarginSide.Left, 20))); // it is 20 already
        Assert.False(session.CanUndo);
        Assert.False(locked.Apply(FrameEdits.Margin(MarginSide.Left, 30)));
        Assert.False(locked.IsDirty);
    }

    [Fact]
    public void ACustomPaper_KeepsItsSize_WhileAPresetSetsSizeAndGrid()
    {
        var session = new FrameEditSession(A3(), Mine);

        session.Apply(FrameEdits.Paper("Custom", PaperOrientation.Landscape));
        session.Apply(FrameEdits.Width(500));
        Assert.Equal(("Custom", 500.0, 297.0), (session.State.Format.Paper, session.State.Format.WidthMm, session.State.Format.HeightMm));

        session.Apply(FrameEdits.Paper("A4", PaperOrientation.Portrait));
        Assert.Equal((210.0, 297.0, 4, 6), (session.State.Format.WidthMm, session.State.Format.HeightMm, session.State.Format.Grid.Columns, session.State.Format.Grid.Rows));
    }

    [Fact]
    public void ANameInALanguage_IsSetAndTakenAway_WithoutTouchingTheOthers()
    {
        var session = new FrameEditSession(A3() with { Names = Dcad.Core.Collections.ValueDictionary.Create([new KeyValuePair<string, string>("de", "A3 de")]) }, Mine);

        session.Apply(FrameEdits.Name("en", "Name", " A3 mine "));
        Assert.Equal(["A3 de", "A3 mine"], [session.State.Names["de"], session.State.Names["en"]]);
        session.Apply(FrameEdits.Name("en", "Name", string.Empty));
        Assert.Equal(["de"], session.State.Names.Keys);
    }

    // The table of fields --------------------------------------------------------------------------------------------------------------

    [Fact]
    public void TypingIntoAField_MakesAnEdit_AndAWrongValueIsAMessage_NotAnEdit()
    {
        var (host, _, _) = Project();
        var editor = Editor(host, new FrameEditSession(A3(), Mine));
        var left = editor.Sections.SelectMany(s => s.Fields).Single(f => f.Key == "marginLeft");

        left.Value = "32.5";
        left.Commit();
        Assert.Equal(32.5, editor.Session.State.Format.MarginLeftMm);
        Assert.Null(left.Error);

        left.Value = "wide";
        left.Commit();
        Assert.Equal(PlotFrameStrings.NotANumber, left.Error);
        left.Value = "9999";
        left.Commit();
        Assert.NotNull(left.Error);
        Assert.Equal(32.5, editor.Session.State.Format.MarginLeftMm);
    }

    [Fact]
    public void TheSizeCanBeTyped_OnlyOnACustomPaper_AndAPaperChoiceChangesTheGridAtOnce()
    {
        var (host, _, _) = Project();
        var editor = Editor(host, new FrameEditSession(A3(), Mine));
        var fields = editor.Sections.SelectMany(s => s.Fields).ToDictionary(f => f.Key);

        Assert.False(fields["width"].IsEnabled);
        fields["paper"].Value = "Custom";
        Assert.True(fields["width"].IsEnabled);
        fields["paper"].Value = "A2";
        Assert.Equal(("594", "12", "8"), (fields["width"].Value, fields["columns"].Value, fields["rows"].Value));
        Assert.False(fields["width"].IsEnabled);
    }

    [Fact]
    public void TheColumn_IsATable_ASectionOrFieldAddedThereShowsUp()
    {
        var (host, _, _) = Project();
        var editor = Editor(host, new FrameEditSession(A3(), Mine));

        var table = FrameEditorSections.For(() => host.Library.TitleBlocks);
        Assert.Equal(["general", "pageFormat", "titleBlocks"], table.Select(s => s.Id));
        Assert.Equal(table.Sum(s => s.Fields.Count), editor.Sections.Sum(s => s.Fields.Count));
        Assert.True(editor.Sections.SelectMany(s => s.Fields).Single(f => f.Key == "id").IsReadOnly);
    }

    // The tab and the save ---------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void ATabsKey_NamesThePlaceAndTheFrame_AndTheProjectsCopyHasNoPlace()
    {
        Assert.Equal("user.local|acme/a3", PlotFrameEditorOpening.Key(Mine, "acme/a3"));
        Assert.Equal(("user.local", "acme/a3"), PlotFrameEditorOpening.ParseKey("user.local|acme/a3"));
        Assert.Equal((null, "acme/a3"), PlotFrameEditorOpening.ParseKey("|acme/a3"));
        Assert.Null(PlotFrameEditorOpening.ParseKey("acme/a3"));
        Assert.Null(PlotFrameEditorOpening.ParseKey("user.local|"));
    }

    [Fact]
    public void TheSessionOfATab_IsTheFrameWhereItIsHeld_AndAGoneFrameStartsAgainAsNew()
    {
        var (host, library, _) = Project();
        library.PlotFrameList.Add(A3() with { SourceLibrary = "user.local", Description = "in the library" });

        var held = PlotFrameEditorOpening.Session(host, "user.local|acme/a3");
        var gone = PlotFrameEditorOpening.Session(host, "user.local|acme/missing");
        var project = PlotFrameEditorOpening.Session(host, "|" + PlotFrameDefaults.A3LandscapeId);

        Assert.Equal(("in the library", false, false), (held.State.Description, held.IsNew, held.IsReadOnly));
        Assert.Null(held.State.SourceLibrary);
        Assert.True(gone.IsNew);
        Assert.True(gone.IsDirty);
        Assert.Equal(PlotFrameDefaults.A3LandscapeId, project.State.Id);
        Assert.True(project.Target.IsProject);
    }

    [Fact]
    public async Task Save_WritesTheFrameWhereItCameFrom_AndMarksItClean_ButARefusalKeepsItDirty()
    {
        var (host, library, _) = Project();
        library.PlotFrameList.Add(A3() with { SourceLibrary = "user.local" });
        var editor = Editor(host, PlotFrameEditorOpening.Session(host, "user.local|acme/a3"));

        editor.Session.Apply(FrameEdits.Description("edited here"));
        Assert.True(editor.IsDirty);
        Assert.True(await editor.SaveAsync());

        Assert.False(editor.IsDirty);
        Assert.Equal("edited here", Assert.Single(library.PlotFrames).Description);
        Assert.True(editor.CanUndo); // the history stays

        editor.Session.Apply(FrameEdits.Margin(MarginSide.Left, 500));
        Assert.False(await editor.SaveAsync()); // the margins leave no room to draw on
        Assert.True(editor.IsDirty);
        Assert.NotNull(editor.Message);
    }

    [Fact]
    public void TheEditor_TellsTheShellAboutHistoryDirtAndTitle()
    {
        var (host, _, _) = Project();
        var editor = Editor(host, new FrameEditSession(A3() with { Names = Dcad.Core.Collections.ValueDictionary.Create([new KeyValuePair<string, string>("en", "A3 mine")]) }, Mine));
        var told = new List<string>();
        editor.HistoryChanged += (_, _) => told.Add("history");
        editor.DirtyChanged += (_, _) => told.Add("dirty");
        editor.TitleChanged += (_, _) => told.Add("title");

        Assert.Equal("A3 mine", editor.Title);
        editor.Session.Apply(FrameEdits.Margin(MarginSide.Top, 8));
        editor.Undo();

        Assert.Equal(["history", "dirty", "title", "history", "dirty", "title"], told);
        Assert.False(editor.IsDirty);
    }
}
