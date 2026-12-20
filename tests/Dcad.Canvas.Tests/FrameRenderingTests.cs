// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas.Rendering;
using Dcad.Canvas.Rendering.Frames;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Model;
using SkiaSharp;

namespace Dcad.Canvas.Tests;

/// <summary>CR-35: the expressions of a frame's texts, and the elements, title blocks and revision rows painted onto a page.</summary>
public sealed class FrameRenderingTests
{
    private static readonly PlotFrame A3 = PlotFrameDefaults.Shipped[PlotFrameDefaults.A3LandscapeId];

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
        PlotFrameId = A3.Id,
        TitleBlock = ValueDictionary.Create(titleBlock.Select(t => new KeyValuePair<string, string>(t.Key, t.Value))),
    };

    private static FrameContent Content(ProjectDocument? document, Sheet sheet, string language = "en") =>
        new(document, sheet, TitleBlockCaptions.For(language), new DateTimeOffset(2026, 11, 20, 0, 0, 0, TimeSpan.Zero));

    [Fact]
    public void AnExpression_ReadsTheProject_ThePage_AndAFixedText()
    {
        var content = Content(Project(), Page());

        Assert.Equal("Harness 7 / 2", content.Evaluate("{Project.Name} / {Sheet.Number}"));
        Assert.Equal("Page 2 / 0", content.Evaluate("{page}")); // the project lists no pages
        Assert.Equal("REV", content.Evaluate("{caption.Revision}"));
        Assert.NotEqual("REV", Content(Project(), Page(), "vi").Evaluate("{caption.Revision}"));
        Assert.Equal("plain words", content.Evaluate("plain words"));
    }

    [Fact]
    public void Alternatives_TakeTheFirstThatHasAValue_AQuotedOneBeingItself()
    {
        var withField = Content(Project(), Page(2, "Lighting", ("LegalOwner", "ACME")));
        var without = Content(Project(), Page());

        Assert.Equal("ACME", withField.Evaluate("{LegalOwner|Project.Name}"));
        Assert.Equal("Harness 7", without.Evaluate("{LegalOwner|Project.Name}"));
        Assert.Equal(string.Empty, without.Evaluate("{LegalOwner|Nothing.Known}"));
        Assert.Equal("OWNER", without.Evaluate("{LegalOwner|Nothing.Known|'OWNER'}"));
        Assert.Equal("ACME", withField.Evaluate("{LegalOwner|'OWNER'}"));
    }

    [Fact]
    public void TheRevisions_AreNamedFromTheNewest_AndAreEmptyBeyondTheLast()
    {
        var content = Content(Project(), Page());

        Assert.Equal("C", content.Evaluate("{Revision[1].Rev}"));
        Assert.Equal("A", content.Evaluate("{Revision[3].Rev}"));
        Assert.Equal("2026-06-09", content.Evaluate("{Revision[2].Date}"));
        Assert.Equal(("Binh", "Fuse F3 moved to 15 A"), (content.Evaluate("{Revision[2].Author}"), content.Evaluate("{Revision[2].Description}")));
        Assert.Equal(string.Empty, content.Evaluate("{Revision[4].Rev}"));
        Assert.Equal(string.Empty, Content(null, Page()).Evaluate("{Revision[1].Rev}"));
    }

    private static SKBitmap Render(PlotFrame frame, ProjectDocument? document, Sheet? sheet = null)
    {
        var bitmap = new SKBitmap(1200, 900);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.White);
        var viewport = new Viewport(new Point2(frame.Format.WidthMm / 2, frame.Format.HeightMm / 2), 2.5, 1200, 900);
        Renderer.DrawFrame(canvas, viewport, frame, sheet ?? Page(), null, document);
        return bitmap;
    }

    private static bool SameBitmap(SKBitmap a, SKBitmap b) => a.Bytes.AsSpan().SequenceEqual(b.Bytes);

    private static PlotFrame WithRevisions(int rows) =>
        A3 with { TitleBlocks = [new TitleBlockPlacement { Block = StandardTitleBlock.Create() }, new TitleBlockPlacement { Block = RevisionHistoryBlock.Create(rows), OffsetYMm = 40 }] };

    [Fact]
    public void ARevisionHistory_ShowsTheProjectsRevisions_AndGrowsWithThem()
    {
        var frame = WithRevisions(5);
        var sheet = Page();
        var one = Project() with { Revisions = [Project().Revisions[0]] };

        using var none = Render(frame, Project() with { Revisions = [] }, sheet);
        using var first = Render(frame, one, sheet);
        using var all = Render(frame, Project(), sheet);

        Assert.False(SameBitmap(none, first));
        Assert.False(SameBitmap(first, all));
    }

    [Fact]
    public void ARevisionHistory_ShowsOnlyTheNewestRows_ItHasRoomFor()
    {
        var frame = WithRevisions(3);
        var sheet = Page();
        var older = Project() with { Revisions = [new Revision("X", DateTimeOffset.UnixEpoch, "Z", "dropped"), .. Project().Revisions] };

        using var threeRevisions = Render(frame, Project(), sheet);
        using var fourRevisions = Render(frame, older, sheet);

        Assert.True(SameBitmap(threeRevisions, fourRevisions)); // the oldest falls off the form
    }

    [Fact]
    public void AnElementOfThePlotFrame_IsDrawn_AndMovesWithItsPosition()
    {
        var line = new LineElement { Id = "l", X1 = 30, Y1 = 150, X2 = 130, Y2 = 150, Pen = FramePen.Heavy };
        using var plain = Render(A3, Project());
        using var drawn = Render(A3 with { Elements = [line] }, Project());
        using var moved = Render(A3 with { Elements = [line with { Y1 = 160, Y2 = 160 }] }, Project());

        Assert.False(SameBitmap(plain, drawn));
        Assert.False(SameBitmap(drawn, moved));
    }

    [Fact]
    public void ATextElement_IsMadeOfItsExpression_AndShrinksToItsMaximumWidth()
    {
        var text = new TextElement { Id = "t", X = 40, Y = 150, Text = "{Project.Name}", HeightMm = 5 };
        var narrow = text with { MaxWidthMm = 10 };
        using var wide = Render(A3 with { Elements = [text] }, Project());
        using var shrunk = Render(A3 with { Elements = [narrow] }, Project());
        using var other = Render(A3 with { Elements = [text] }, Project() with { Meta = Project().Meta with { Name = "Another project name" } });

        Assert.False(SameBitmap(wide, shrunk));
        Assert.False(SameBitmap(wide, other));
    }

    [Fact]
    public void AFrameWithTooManyElements_IsRefusedByTheValidator_NotDrawn()
    {
        var many = A3 with { Elements = [.. Enumerable.Range(0, FrameValidator.MaxElements + 1).Select(i => (FrameElement)new TextElement { Id = $"t{i}", X = 30, Y = 30, Text = "x" })] };

        Assert.Contains(FrameValidator.Validate(many), e => e.Code == "FRAME_ELEMENT_LIMIT");
    }

    [Fact]
    public void AnElementNoPainterKnows_IsSkipped_NotAnError()
    {
        var frame = A3 with { Elements = [new UnknownElement { Id = "x" }] };

        using var bitmap = Render(frame, Project());

        Assert.Contains(bitmap.Pixels, p => p != SKColors.White); // the frame is still drawn
    }

    private sealed record UnknownElement : FrameElement;

    [Fact]
    public void APolyline_ACircle_AndAnArc_AreDrawn_AndAFilledShapeHidesWhatIsUnder()
    {
        var under = new LineElement { Id = "under", X1 = 60, Y1 = 150, X2 = 140, Y2 = 150, Pen = FramePen.Heavy };
        var square = new PolylineElement { Id = "p", Points = [new Point2(80, 130), new Point2(120, 130), new Point2(120, 170), new Point2(80, 170)], Closed = true };
        using var plain = Render(A3, Project());
        using var lined = Render(A3 with { Elements = [under] }, Project());
        using var open = Render(A3 with { Elements = [under, square] }, Project());
        using var hidden = Render(A3 with { Elements = [under, square with { Filled = true }] }, Project());
        using var circle = Render(A3 with { Elements = [new CircleElement { Id = "c", X = 100, Y = 150, Radius = 20 }] }, Project());
        using var arc = Render(A3 with { Elements = [new ArcElement { Id = "a", X = 100, Y = 150, Radius = 20, SweepDeg = 90 }] }, Project());

        Assert.False(SameBitmap(lined, open));
        Assert.False(SameBitmap(open, hidden)); // the line inside the filled square is hidden
        Assert.False(SameBitmap(plain, circle));
        Assert.False(SameBitmap(plain, arc));
        Assert.False(SameBitmap(circle, arc));
    }
}
