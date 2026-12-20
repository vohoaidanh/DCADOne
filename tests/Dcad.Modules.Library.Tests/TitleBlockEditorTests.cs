// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Model;
using Dcad.Drawing;
using Dcad.Modules.Library.PlotFrames;
using Dcad.Modules.Library.TitleBlocks;

namespace Dcad.Modules.Library.Tests;

/// <summary>
/// CR-35 step 7, ADR 0022 D3: the title block editor - the second host of the drawing kit on the same shared editing code: elements drawn
/// inside the block, its size and description as fields, saved to its library, opened by command and read-only where the library is.
/// </summary>
public sealed class TitleBlockEditorTests
{
    private const double Near = 0.5;
    private const string KindId = "library.titleblock";

    private static (TestHost Host, FakeLibraryService Library) Host()
    {
        var library = Samples.Service();
        library.TitleBlockList.Add(StandardTitleBlock.Create() with { SourceLibrary = "dcad.base" });
        library.TitleBlockList.Add(StandardTitleBlock.Create() with { Id = "acme/title-a", SourceLibrary = "user.local", Elements = [] });
        return (new TestHost(library), library);
    }

    private static TitleBlockEditorViewModel Editor(TestHost host, string key) => new(host, TitleBlockEditorOpening.Session(host, key));

    [Fact]
    public async Task ABlockOfAWritableLibrary_IsEdited_AndSavedThere()
    {
        var (host, library) = Host();
        var editor = Editor(host, TitleBlockEditorOpening.Key("user.local", "acme/title-a"));
        Assert.False(editor.IsReadOnly);
        Assert.Equal("acme/title-a", editor.Title);

        editor.UseToolCommand.Execute(DrawTools.Rectangle);
        editor.Drawing.Press(new Point2(10, 5), ToolModifiers.None, Near);
        editor.Drawing.Press(new Point2(60, 20), ToolModifiers.None, Near);
        Assert.True(editor.IsDirty);

        Assert.True(await editor.SaveAsync());
        var saved = library.TitleBlockList.Single(b => b.Id == "acme/title-a");
        var box = Assert.IsType<RectangleElement>(Assert.Single(saved.Elements));
        Assert.Equal((10.0, 5.0, 50.0, 15.0), (box.X, box.Y, box.Width, box.Height));
        Assert.False(editor.IsDirty);
    }

    [Fact]
    public void WhatIsDrawn_StaysInsideTheBlock()
    {
        var (host, _) = Host();
        var editor = Editor(host, TitleBlockEditorOpening.Key("user.local", "acme/title-a"));
        editor.UseToolCommand.Execute(DrawTools.Line);

        editor.Drawing.Press(new Point2(10, 10), ToolModifiers.None, Near);
        editor.Drawing.Press(new Point2(400, 10), ToolModifiers.None, Near); // past the 180 mm block

        var line = Assert.IsType<LineElement>(Assert.Single(editor.Block.Elements));
        Assert.Equal(180, line.X2);
    }

    [Fact]
    public void TheSize_IsAField_AndTheViewFitsTheNewSize()
    {
        var (host, _) = Host();
        var editor = Editor(host, TitleBlockEditorOpening.Key("user.local", "acme/title-a"));
        var fits = 0;
        editor.FitRequested += (_, _) => fits++;

        var width = editor.Sections.SelectMany(s => s.Fields).Single(f => f.Key == "width");
        width.Value = "210";
        width.Commit();

        Assert.Equal(210, editor.Block.WidthMm);
        Assert.Equal(new Rect2(0, 0, 210, 40), editor.Extent);
        Assert.Equal(210, editor.Page.Format.WidthMm); // the page around the block follows
        Assert.Equal(1, fits);
        width.Value = "2";
        width.Commit();
        Assert.NotNull(width.Error);
    }

    [Fact]
    public void TheBuiltInBlock_OpensReadOnly_AndAMissingOne_StartsNew()
    {
        var (host, _) = Host();

        var builtIn = Editor(host, TitleBlockEditorOpening.Key("dcad.base", StandardTitleBlock.Id));
        Assert.True(builtIn.IsReadOnly);
        Assert.NotEmpty(builtIn.Block.Elements);
        Assert.False(builtIn.Drawing.SetTool(DrawTools.Line));

        var fresh = Editor(host, TitleBlockEditorOpening.Key("user.local", "acme/new-block"));
        Assert.True(fresh.IsDirty);
        Assert.Empty(fresh.Block.Elements);
        Assert.Equal(180, fresh.Block.WidthMm);
    }

    [Fact]
    public void TheCommands_OpenTheWritableCopy_RefuseANewIdThatIsTaken_AndSayWhatIsMissing()
    {
        var (host, library) = Host();
        library.TitleBlockList.Add(StandardTitleBlock.Create() with { SourceLibrary = "user.local" }); // our own copy of the standard block

        TitleBlockEditorOpening.OpenById(host, StandardTitleBlock.Id);
        TitleBlockEditorOpening.OpenById(host, "acme/none");
        TitleBlockEditorOpening.New(host, "acme/title-a");
        TitleBlockEditorOpening.New(host, "acme/title-b");
        TitleBlockEditorOpening.New(host, "acme/Not An Id");

        Assert.Equal([$"{KindId}:user.local|{StandardTitleBlock.Id}", $"{KindId}:user.local|acme/title-b"], host.Opened);
        Assert.Contains(PlotFrameStrings.Format(PlotFrameStrings.NoSuchTitleBlock, "acme/none"), host.Reports);
        Assert.Contains(PlotFrameStrings.Format(PlotFrameStrings.TitleBlockExists, "acme/title-a"), host.Reports);
        Assert.Contains(PlotFrameStrings.NeedANewTitleBlockId, host.Reports);
    }

    [Fact]
    public void ASelectedElement_ShowsItsFields_AsInThePlotFrameEditor()
    {
        var (host, _) = Host();
        var editor = Editor(host, TitleBlockEditorOpening.Key("user.local", "acme/title-a"));
        editor.UseToolCommand.Execute(DrawTools.Text);
        editor.Drawing.Press(new Point2(5, 5), ToolModifiers.None, Near);

        var insert = editor.Element!.Fields.Single(f => f.Key == "insert");
        insert.Value = "{Project.Name}";

        Assert.Equal(PlotFrameStrings.NewText + "{Project.Name}", Assert.IsType<TextElement>(Assert.Single(editor.Block.Elements)).Text);
    }

    private static TitleBlockFieldRow Row(TitleBlockEditorViewModel editor, string key) => editor.FieldList.Rows.Single(r => r.Field?.Key == key);

    /// <summary>CR-46: any block prints any fields; which ones is read off its texts.</summary>
    [Fact]
    public void ATick_TakesAFieldInHand_TheNextClickPutsItInTheCell_AndClearingTakesItOff()
    {
        var (host, library) = Host();
        library.TitleBlockList.Clear();
        library.TitleBlockList.Add(new TitleBlock
        {
            Id = "acme/title-a",
            SourceLibrary = "user.local",
            WidthMm = 100,
            HeightMm = 20,
            Elements = [new LineElement { Id = "upright", X1 = 40, Y1 = 0, X2 = 40, Y2 = 20 }],
        });
        var editor = Editor(host, TitleBlockEditorOpening.Key("user.local", "acme/title-a"));
        Assert.True(editor.FieldList.HasIsoNote);
        Assert.False(Row(editor, FrameFields.CheckedBy).IsPrinted);

        editor.FieldList.ToggleCommand.Execute(Row(editor, FrameFields.CheckedBy));
        Assert.Contains("click", editor.Hint, StringComparison.Ordinal);
        editor.Drawing.Press(new Point2(5, 18), ToolModifiers.None, Near);

        Assert.True(editor.IsSelecting);
        Assert.True(Row(editor, FrameFields.CheckedBy).IsPrinted);
        var texts = editor.Block.Elements.OfType<TextElement>().ToList();
        Assert.Equal(["{caption.CheckedBy}", "{CheckedBy}"], texts.Select(t => t.Text));
        Assert.All(texts, t => Assert.Equal(40 - 5 - 1.5, t.MaxWidthMm)); // to the upright
        editor.Undo();
        Assert.Single(editor.Block.Elements); // one step
        editor.Redo();

        editor.FieldList.ToggleCommand.Execute(Row(editor, FrameFields.CheckedBy));
        Assert.Equal(["upright"], editor.Block.Elements.Select(e => e.Id));

        editor.FieldList.ToggleCommand.Execute(Row(editor, FrameFields.Title));
        editor.Drawing.Escape();
        Assert.Null(editor.FieldList.InHand);
        Assert.False(Row(editor, FrameFields.Title).IsPrinted);
    }

    [Fact]
    public void AFieldOfOnesOwn_IsDefined_PutOnTheBlock_AndItsTextsFollowWhoseItIs()
    {
        var (host, _) = Host();
        var editor = Editor(host, TitleBlockEditorOpening.Key("user.local", "acme/title-a"));
        var list = editor.FieldList;
        list.OpenFormCommand.Execute(null);
        list.KeepOwnCommand.Execute(null);
        Assert.NotNull(list.FormError);

        list.OwnName = "Số máy (từ)";
        list.KeepOwnCommand.Execute(null);
        editor.Drawing.Press(new Point2(10, 30), ToolModifiers.None, Near);
        var field = Assert.Single(editor.Block.OwnFields);
        Assert.Equal(("SoMayTu", FieldOwner.ProjectThenPage), (field.Key, field.Owner));
        Assert.Equal("SoMayTu", Assert.Single(FrameFields.Of(editor.Block)).Key);
        Assert.Empty(FrameValidator.Validate(editor.Block, forLibrary: true));

        list.OpenFormCommand.Execute(Row(editor, "SoMayTu"));
        list.OwnOwner = list.Owners.Single(o => o.Value == FieldOwner.Page);
        list.KeepOwnCommand.Execute(null);
        Assert.Equal(FieldOwner.Page, Assert.Single(FrameFields.Of(editor.Block)).Owner);
        Assert.Contains(editor.Block.Elements.OfType<TextElement>(), t => t.Text == "{Sheet.Custom.SoMayTu}");
    }

    [Fact]
    public void AFieldInATextWithAnother_IsNotTakenOff_AndTheEditorSaysWhy()
    {
        var (host, library) = Host();
        library.TitleBlockList.Add(new TitleBlock
        {
            Id = "acme/both",
            SourceLibrary = "user.local",
            WidthMm = 100,
            HeightMm = 20,
            Elements = [new TextElement { Id = "both", X = 1, Y = 10, Text = "{DocumentNumber} / {Revision}" }],
        });
        var editor = Editor(host, TitleBlockEditorOpening.Key("user.local", "acme/both"));

        editor.FieldList.ToggleCommand.Execute(Row(editor, FrameFields.Revision));

        Assert.Single(editor.Block.Elements);
        Assert.Contains("{DocumentNumber}", editor.Message, StringComparison.Ordinal);
        Assert.True(Row(editor, FrameFields.Revision).IsPrinted);
    }
}

/// <summary>CR-35 step 7: the Title blocks tab of the page of plot frames - its cards, search, and the actions on a card.</summary>
public sealed class TitleBlocksPageTests
{
    private static (TestHost Host, FakeLibraryService Library) Host()
    {
        var library = Samples.Service();
        library.TitleBlockList.Add(StandardTitleBlock.Create() with { SourceLibrary = "dcad.base" });
        library.TitleBlockList.Add(StandardTitleBlock.Create() with { Id = "acme/title-a", Description = "Ours", SourceLibrary = "user.local" });
        library.PlotFrameList.Add(PlotFrameDefaults.Shipped[PlotFrameDefaults.DcadA3LandscapeId] with { SourceLibrary = "dcad.base", TitleBlocks = [new TitleBlockPlacement { Block = StandardTitleBlock.Create() }] });
        return (new TestHost(library), library);
    }

    private static TitleBlocksViewModel Page(TestHost host) => new(host) { IsShown = true };

    [Fact]
    public void EveryLibraryBlock_IsACard_WithItsSizeLibraryAndUse_AndTheSearchNarrowsThem()
    {
        var (host, _) = Host();
        using var page = Page(host);

        Assert.Equal([StandardTitleBlock.Id, "acme/title-a"], page.Cards.Select(c => c.Id));
        var standard = page.Cards[0];
        Assert.Equal(PlotFrameStrings.Format(PlotFrameStrings.BlockSize, 180.0, 40.0), standard.SizeLine);
        Assert.Equal(PlotFrameStrings.Format(PlotFrameStrings.PlacedByFrames, 1), standard.UsedText);
        Assert.False(standard.IsWritable);
        Assert.True(page.Cards[1].IsWritable);

        page.Search = "ours";
        Assert.Equal(["acme/title-a"], page.Cards.Select(c => c.Id));
    }

    [Fact]
    public void TheCardsAreRead_OnlyWhenTheTabIsShown()
    {
        var (host, library) = Host();
        using var page = new TitleBlocksViewModel(host);
        Assert.Empty(page.Cards);

        page.IsShown = true;
        Assert.Equal(2, page.Cards.Count);
        library.TitleBlockList.Add(StandardTitleBlock.Create() with { Id = "acme/title-b", SourceLibrary = "user.local" });
        library.Raise();
        Assert.Equal(3, page.Cards.Count);
    }

    [Fact]
    public void Create_Design_Duplicate_AndDelete_ActOnTheLibrary()
    {
        var (host, library) = Host();
        using var page = Page(host);

        page.NewId = "acme/title-new";
        page.CreateCommand.Execute(null);
        page.Selected = page.Cards[0];
        page.DesignCommand.Execute(null);
        page.DuplicateCommand.Execute(null);

        Assert.Equal(
            ["library.titleblock:user.local|acme/title-new", $"library.titleblock:dcad.base|{StandardTitleBlock.Id}", "library.titleblock:user.local|dcad/iso7200-copy"],
            host.Opened);
        Assert.Contains(library.TitleBlockList, b => b.Id == "dcad/iso7200-copy" && b.SourceLibrary == "user.local");

        page.Selected = page.Cards.Single(c => c.Id == "acme/title-a");
        page.DeleteCommand.Execute(null);
        Assert.True(page.HasPendingDelete); // asked first
        page.ConfirmDeleteCommand.Execute(null);
        Assert.DoesNotContain(library.TitleBlockList, b => b.Id == "acme/title-a");

        page.Selected = page.Cards.Single(c => c.Id == StandardTitleBlock.Id);
        Assert.False(page.CanDelete); // the bundled library cannot be written to
    }
}
