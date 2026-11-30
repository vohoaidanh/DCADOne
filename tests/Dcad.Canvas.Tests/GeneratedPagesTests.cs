// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas.Rendering;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Model;
using static Dcad.Canvas.Tests.Fixture;

namespace Dcad.Canvas.Tests;

/// <summary>CR-35 step 8 (TB-10, PG-15): a Contents page lists the pages, derived when drawn and never stored, and flows over
/// the next Contents page when long; dcad ships a cover frame.</summary>
public sealed class GeneratedPagesTests
{
    private static ProjectDocument WithPages(int count, params int[] contents)
    {
        var document = Empty();
        for (var n = 1; n <= count; n++)
        {
            var kind = contents.Contains(n) ? SheetKind.Contents : SheetKind.Schematic;
            document = document.Run(new AddSheet(NewSheet(n, n) with { Title = "Page " + n, Kind = kind }));
        }

        return document;
    }

    private static List<string> Texts(ProjectDocument document, int sheet) =>
        [.. SceneBuilder.Build(document.Sheets[S(sheet)], document, TestParts.Catalog).Items.OfType<TextRenderItem>().Select(t => t.Text)];

    [Fact]
    public void AContentsPage_ListsEveryPage_AndGrowsWithTheProject()
    {
        var document = WithPages(3, contents: 1);

        var texts = Texts(document, 1);
        Assert.Contains("Page 2", texts);
        Assert.Contains("Page 3", texts);
        Assert.DoesNotContain("Page 4", texts);

        document = document.Run(new AddSheet(NewSheet(4, 4) with { Title = "Page 4" }));
        Assert.Contains("Page 4", Texts(document, 1));
    }

    [Fact]
    public void ALongContents_FlowsOverTheNextContentsPage()
    {
        var document = WithPages(50, 1, 2);

        var first = Texts(document, 1);
        var second = Texts(document, 2);

        Assert.Contains("Page 3", first);
        Assert.Contains("Page 50", second);
        Assert.DoesNotContain("Page 50", first);
        Assert.DoesNotContain("Page 3", second);

        var more = WithPages(80, 1, 2);
        var left = 80 - (2 * GeneratedPages.RowsPerPage(more.PlotFrames[PlotFrameDefaults.A3LandscapeId]));
        Assert.Contains(Texts(more, 2), t => t.Contains(left.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal) && t.Length > 10); // says what is not listed
    }

    [Fact]
    public void AnOtherPage_HasNoContents_AndTheListIsNeverSelectable()
    {
        var document = WithPages(3, contents: 1);

        Assert.DoesNotContain("Page 3", Texts(document, 2));
        var items = SceneBuilder.Build(document.Sheets[S(1)], document, TestParts.Catalog).Items;
        Assert.NotEmpty(items);
        Assert.All(items, i => Assert.Equal(EntityKind.Sheet, i.Owner.Kind));
    }

    [Fact]
    public void TheShippedCoverFrame_ShowsTheProject_AndIsValid()
    {
        var cover = PlotFrameDefaults.Shipped[PlotFrameDefaults.DcadA3CoverId];

        Assert.Contains(cover.Elements.OfType<TextElement>(), t => t.Text == "{Project.Name}");
        Assert.Empty(FrameValidator.Validate(cover));
    }
}
