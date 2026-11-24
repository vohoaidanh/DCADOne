// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas.Rendering;
using Dcad.Canvas.Rendering.Blocks;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Model;
using SkiaSharp;

namespace Dcad.Canvas.Tests;

/// <summary>CR-34 T1: the expressions of a block, its lists, and the blocks painted onto a page.</summary>
public sealed class PageBlockRenderingTests
{
    private static readonly SheetTemplate A3 = SheetTemplateDefaults.Shipped[SheetTemplateDefaults.A3LandscapeId];

    private static ProjectDocument Project() => ProjectDocument.Create("Harness 7", new DateTimeOffset(2026, 11, 1, 0, 0, 0, TimeSpan.Zero)) with
    {
        Revisions =
        [
            new Revision("A", new DateTimeOffset(2026, 3, 1, 0, 0, 0, TimeSpan.Zero), "An", "First issue"),
            new Revision("B", new DateTimeOffset(2026, 6, 9, 0, 0, 0, TimeSpan.Zero), "Binh", "Fuse F3 moved to 15 A"),
            new Revision("C", new DateTimeOffset(2026, 9, 2, 0, 0, 0, TimeSpan.Zero), "An", "Lamp relay added"),
        ],
    };

    private static Sheet Page(int number = 2, string title = "Lighting", params (string Key, string Value)[] titleBlock) => new()
    {
        Id = SheetId.New(),
        Number = number,
        Title = title,
        TemplateId = A3.Id,
        TitleBlock = ValueDictionary.Create(titleBlock.Select(t => new KeyValuePair<string, string>(t.Key, t.Value))),
    };

    private static BlockContent Content(ProjectDocument? document, Sheet sheet, string language = "en") =>
        new(document, sheet, TitleBlockCaptions.For(language), new DateTimeOffset(2026, 11, 20, 0, 0, 0, TimeSpan.Zero));

    [Fact]
    public void AnExpression_ReadsTheProject_ThePage_AndAFixedText()
    {
        var content = Content(Project(), Page());

        Assert.Equal("Harness 7 / 2", content.Evaluate("{Project.Name} / {Sheet.Number}"));
        Assert.Equal("Page 2 / 0", content.Evaluate("{page}")); // the project lists no pages
        Assert.Equal("REV", content.Evaluate("{caption.Revision}"));
        Assert.NotEqual("REV", Content(Project(), Page(), "vi").Evaluate("{caption.Revision}"));
    }

    [Fact]
    public void Alternatives_TakeTheFirstThatHasAValue()
    {
        var withField = Content(Project(), Page(2, "Lighting", ("LegalOwner", "ACME")));
        var without = Content(Project(), Page());

        Assert.Equal("ACME", withField.Evaluate("{LegalOwner|Project.Name}"));
        Assert.Equal("Harness 7", without.Evaluate("{LegalOwner|Project.Name}"));
        Assert.Equal(string.Empty, without.Evaluate("{LegalOwner|Nothing.Known}"));
    }

    [Fact]
    public void ACellValue_FallsBack_WhenItsExpressionIsEmpty()
    {
        var cell = new BlockCell { X = 0, Y = 0, Width = 10, Height = 10, Value = "{LegalOwner}", Fallback = "NO OWNER" };

        Assert.Equal("NO OWNER", Content(Project(), Page()).ValueOf(cell));
        Assert.Equal("ACME", Content(Project(), Page(2, "x", ("LegalOwner", "ACME"))).ValueOf(cell));
    }

    [Fact]
    public void ACaption_IsTranslated_OrIsTheLiteral()
    {
        var content = Content(null, Page());

        Assert.Equal("DATE", content.CaptionOf(new BlockCell { X = 0, Y = 0, Width = 1, Height = 1, CaptionKey = "Date" }));
        Assert.Equal("Mine", content.CaptionOf(new BlockCell { X = 0, Y = 0, Width = 1, Height = 1, Caption = "Mine" }));
    }

    [Fact]
    public void TheRevisionList_GivesTheFieldsOfEveryRevision_OldestFirst()
    {
        var rows = BlockTableSources.Find(TableBlock.RevisionsSource)!.Rows(Project(), Page());

        Assert.Equal(["A", "B", "C"], rows.Select(r => r["rev"]));
        Assert.Equal("2026-06-09", rows[1]["date"]);
        Assert.Equal(("Binh", "Fuse F3 moved to 15 A"), (rows[1]["author"], rows[1]["description"]));
        Assert.Equal("Lamp relay added", Content(Project(), Page()).Evaluate("{row.description}", rows[2]));
    }

    [Fact]
    public void ThePageList_IsInOrder()
    {
        var document = Project() with
        {
            Sheets = ValueDictionary.FromValues([Page(2, "Lighting"), Page(1, "Power")], s => s.Id),
        };

        var rows = BlockTableSources.Find(TableBlock.SheetsSource)!.Rows(document, Page());

        Assert.Equal(["Power", "Lighting"], rows.Select(r => r["title"]));
    }

    private static TableBlock RevisionTable(bool newestFirst = false, bool fromBottom = false, int rows = 5) => new()
    {
        Id = "revisions",
        Source = TableBlock.RevisionsSource,
        Anchor = BlockAnchor.BottomRight,
        OffsetYMm = 40,
        Rows = rows,
        NewestFirst = newestFirst,
        FillFromBottom = fromBottom,
        Columns =
        [
            new TableColumn { WidthMm = 15, HeaderKey = "Revision", Value = "{row.rev}" },
            new TableColumn { WidthMm = 25, HeaderKey = "Date", Value = "{row.date}" },
            new TableColumn { WidthMm = 30, HeaderKey = "Author", Value = "{row.author}" },
            new TableColumn { WidthMm = 110, HeaderKey = "Description", Value = "{row.description}" },
        ],
    };

    private static SKBitmap Render(SheetTemplate template, ProjectDocument? document, Sheet? sheet = null)
    {
        var bitmap = new SKBitmap(1200, 900);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.White);
        var viewport = new Viewport(new Point2(template.WidthMm / 2, template.HeightMm / 2), 2.5, 1200, 900);
        Renderer.DrawFrame(canvas, viewport, template, sheet ?? Page(), null, document);
        return bitmap;
    }

    private static bool SameBitmap(SKBitmap a, SKBitmap b) => a.Bytes.AsSpan().SequenceEqual(b.Bytes);

    [Fact]
    public void TheStandardTitleBlock_AsExplicitBlocks_DrawsTheSameAsTheImplicitOne()
    {
        var explicitBlocks = A3 with { Blocks = [StandardTitleBlock.Create()] };
        var document = Project();
        var sheet = Page();

        using var implicitly = Render(A3, document, sheet);
        using var explicitly = Render(explicitBlocks, document, sheet);

        Assert.True(SameBitmap(implicitly, explicitly));
    }

    [Fact]
    public void ARevisionTable_ShowsTheProjectsRevisions_AndGrowsWithThem()
    {
        var template = A3 with { Blocks = [StandardTitleBlock.Create(), RevisionTable()] };
        var sheet = Page();
        var one = Project() with { Revisions = [Project().Revisions[0]] };

        using var none = Render(template, Project() with { Revisions = [] }, sheet);
        using var first = Render(template, one, sheet);
        using var all = Render(template, Project(), sheet);

        Assert.False(SameBitmap(none, first));
        Assert.False(SameBitmap(first, all));
    }

    [Fact]
    public void TheRowsOfATable_AreInTheOrderTheTableSays()
    {
        var sheet = Page();
        var document = Project();

        using var oldestFirst = Render(A3 with { Blocks = [RevisionTable()] }, document, sheet);
        using var newestFirst = Render(A3 with { Blocks = [RevisionTable(newestFirst: true)] }, document, sheet);
        using var fromBottom = Render(A3 with { Blocks = [RevisionTable(fromBottom: true)] }, document, sheet);

        Assert.False(SameBitmap(oldestFirst, newestFirst));
        Assert.False(SameBitmap(oldestFirst, fromBottom));
    }

    [Fact]
    public void ATable_ShowsOnlyTheLatestRows_ItHasRoomFor()
    {
        var sheet = Page();
        var older = Project() with { Revisions = [new Revision("X", DateTimeOffset.UnixEpoch, "Z", "dropped"), .. Project().Revisions] };

        using var threeRevisions = Render(A3 with { Blocks = [RevisionTable(rows: 3)] }, Project(), sheet);
        using var fourRevisions = Render(A3 with { Blocks = [RevisionTable(rows: 3)] }, older, sheet);

        Assert.True(SameBitmap(threeRevisions, fourRevisions)); // the oldest falls off the form
    }

    [Fact]
    public void ATableWithBillionsOfRows_IsDrawnWithTheMostItMayHave_AndReturns()
    {
        var table = RevisionTable() with { Rows = 2_000_000_000, RowHeightMm = 0.001 };
        var clock = System.Diagnostics.Stopwatch.StartNew();

        using var bitmap = Render(A3 with { Blocks = [table] }, Project());

        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(5), $"took {clock.Elapsed}");
        Assert.Contains(bitmap.Pixels, p => p != SKColors.White);
    }

    [Fact]
    public void ABlockNoPainterKnows_IsSkipped_NotAnError()
    {
        var template = A3 with { Blocks = [new UnknownBlock { Id = "x" }] };

        using var bitmap = Render(template, Project());

        Assert.Contains(bitmap.Pixels, p => p != SKColors.White); // the frame is still drawn
    }

    private sealed record UnknownBlock : PageBlock
    {
        public override double WidthMm => 10;

        public override double HeightMm => 10;
    }
}
