// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Core.Model;
using Dcad.Drawing;
using Dcad.Modules.Library.Frames;
using Dcad.Modules.Library.PlotFrames;
using Dcad.Modules.Library.PlotFrames.Editing;
using Dcad.Modules.Library.PlotFrames.Editor;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Library.Tests;

/// <summary>CR-36 c: the frame editors' Structure list (selection both ways, the title blocks' state) and their ribbon tab and
/// <c>FRAMEEDIT</c> actions on the active editor.</summary>
public sealed class FrameEditorStructureTests
{
    private static readonly PlotFrameTarget Mine = new("user.local", "My library");

    private static PlotFrame A3() => PlotFrameDefaults.Shipped[PlotFrameDefaults.DcadA3LandscapeId] with
    {
        Id = "acme/a3",
        Elements =
        [
            new LineElement { Id = "rule", X1 = 30, Y1 = 100, X2 = 130, Y2 = 100, Pen = FramePen.Heavy, Locked = true },
            new TextElement { Id = "name", X = 30, Y = 120, Text = "{Project.Name}", HeightMm = 5, Anchor = TextAnchor.BottomLeft, Role = PenRole.Caption },
        ],
    };

    private static (PlotFrameEditorViewModel Editor, TestHost Host, FrameEditSession Session) Open(FakeLibraryService? library = null)
    {
        var host = new TestHost(library ?? Samples.Service());
        var session = new FrameEditSession(A3(), Mine);
        var editor = new PlotFrameEditorViewModel(host, session, "en");
        return (editor, host, session);
    }

    [Fact]
    public void TheStructure_ListsThePageFormat_TheTitleBlocksWithTheirState_AndTheElements()
    {
        var library = Samples.Service();
        var (editor, _, _) = Open(library);

        var labels = editor.Structure.Select(n => n.Label).ToList();
        Assert.Equal(PlotFrameStrings.SectionPageFormat, labels[0]);
        Assert.Equal(PlotFrameStrings.SectionTitleBlocks, labels[1]);
        var block = editor.Structure[2];
        Assert.StartsWith(FrameDrawing.PlacementPrefix, block.ItemId, StringComparison.Ordinal);
        Assert.Equal(PlotFrameStrings.StructureOwnCopy, block.Detail); // the sample library holds no title blocks
        Assert.Contains(editor.Structure, n => n is { ItemId: "rule", IsLocked: true });
        Assert.Contains(editor.Structure, n => n is { ItemId: "name", Detail: "{Project.Name}" });

        library.TitleBlockList.Add(A3().TitleBlocks[0].Block with { SourceLibrary = "dcad.base" });
        var (same, _, _) = Open(library);
        Assert.Equal(PlotFrameStrings.StructureAsInLibrary, same.Structure[2].Detail);

        library.TitleBlockList[0] = library.TitleBlockList[0] with { Description = "changed" };
        var (older, _, _) = Open(library);
        Assert.Equal(PlotFrameStrings.StructureNewerInLibrary, older.Structure[2].Detail);
    }

    [Fact]
    public void ALineOfTheStructure_SelectsItsItem_AndASelectionOnTheCanvas_ChoosesItsLine_AndEditsFollow()
    {
        var (editor, _, session) = Open();

        editor.SelectedStructure = editor.Structure.Single(n => n.ItemId == "name");
        Assert.Equal(["name"], editor.Drawing.Selection);
        Assert.NotNull(editor.Element);

        editor.Drawing.Select(["rule"]);
        Assert.Equal("rule", editor.SelectedStructure?.ItemId);

        editor.SelectedStructure = editor.Structure[0]; // a heading: nothing selected, the page's sections show
        Assert.Empty(editor.Drawing.Selection);

        editor.Drawing.Select(["name"]);
        editor.Run("delete");
        Assert.DoesNotContain(editor.Structure, n => n.ItemId == "name");
        Assert.DoesNotContain(session.State.Elements, e => e.Id == "name");
    }

    [Fact]
    public void Run_ArmsTools_ChangesTheSelection_AndRefusesANameItDoesNotKnow()
    {
        var (editor, _, session) = Open();

        Assert.True(editor.Run("line"));
        Assert.True(editor.IsLineTool);
        Assert.True(editor.Run("select"));
        Assert.True(editor.IsSelecting);

        editor.Drawing.Select(["name"]);
        Assert.True(editor.Run("lock"));
        Assert.True(session.State.Elements.Single(e => e.Id == "name").Locked);
        Assert.True(editor.Run("unlock"));
        Assert.False(session.State.Elements.Single(e => e.Id == "name").Locked);

        Assert.False(editor.Run("explode"));
        Assert.All(DrawingEditorViewModel.Actions, a => Assert.Equal(a, a.ToLowerInvariant()));
        Assert.Contains("alignleft", DrawingEditorViewModel.Actions);
    }

    [Fact]
    public void FrameEdit_ActsOnTheActiveEditor_AsksForTheStepOfCopies_AndSaysWhenNoEditorIsActive()
    {
        var (editor, host, session) = Open();

        FrameEditCommand.Run(host, "line");
        Assert.Contains(PlotFrameStrings.FrameEditNoEditor, host.Reports);
        Assert.False(editor.IsLineTool);

        FrameEditors.Register(host, PlotFrameEditorDocumentKind.KindId, "user.local|acme/a3", editor);
        host.ActiveDocument = new DocumentRef(PlotFrameEditorDocumentKind.KindId, "user.local|acme/a3");
        FrameEditCommand.Run(host, "LINE");
        Assert.True(editor.IsLineTool);

        editor.Run("select");
        editor.Drawing.Select(["name"]);
        FrameEditCommand.Run(host, "copystep");
        Assert.NotNull(host.Asked);
        Assert.Null(host.Asked!.Value.Answer("0,-5,3"));
        Assert.Equal(5, session.State.Elements.Count); // rule, name and three copies
        Assert.Equal(-15.0 + 120, ((TextElement)session.State.Elements[^1]).Y, 6);
        Assert.Equal(PlotFrameStrings.CopyStepInvalid, host.Asked!.Value.Answer("nonsense"));
    }

    [Fact]
    public void TheRibbonTab_ShowsForBothEditors_EveryItemRunsFrameEdit_OrWaitsForItsSlice_AndHasEnglishAndVietnameseLabels()
    {
        var ribbon = new FrameEditorRibbon();
        var tab = Assert.Single(ribbon.Tabs);

        Assert.Equal(2, tab.ContextKinds?.Count);
        var items = tab.Groups.SelectMany(g => g.Items).ToList();
        foreach (var item in items)
        {
            Assert.True(
                item.CommandName is { } line && DrawingEditorViewModel.Actions.Contains(line[(FrameEditCommand.Name.Length + 1)..])
                || item.Id == FrameEditorRibbon.AlignItemId
                || item.AvailableIn is not null,
                item.Id);
        }

        var keys = new[] { tab.LabelKey, tab.CaptionKey! }.Concat(tab.Groups.Select(g => g.LabelKey)).Concat(items.Select(i => i.LabelKey));
        foreach (var key in keys)
        {
            Assert.NotNull(ribbon.Label(key, CultureInfo.InvariantCulture));
            Assert.NotNull(ribbon.Label(key, new CultureInfo("vi")));
        }

        foreach (var item in items)
        {
            Assert.NotNull(ribbon.Label(item.LabelKey + "_Help", new CultureInfo("vi")));
        }

        var align = ribbon.Choices(FrameEditorRibbon.AlignItemId, new TestHost(Samples.Service()));
        Assert.Equal(6, align?.Options.Count);
    }
}
