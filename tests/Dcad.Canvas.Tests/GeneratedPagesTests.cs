// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas.Rendering;
using Dcad.Core;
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

    private static ProjectDocument WithDevices(int count, params int[] lists)
    {
        var document = Empty();
        foreach (var n in lists)
        {
            document = document.Run(new AddSheet(NewSheet(n, n) with { Kind = SheetKind.DeviceList }));
        }

        for (var i = 1; i <= count; i++)
        {
            document = document.Run(new Dcad.Core.Commands.Devices.AddDevice(new Device { Id = DeviceId.New(), Tag = "E" + i, Description = "Lamp " + i, Location = "Cab", Parts = DeviceParts.Only(TestParts.Lamp.Id) }));
        }

        return document;
    }

    /// <summary>SR-PAGE-13: the devices in natural order with part and location, from the report the Devices table exports.</summary>
    [Fact]
    public void ADeviceListPage_ListsEveryDevice_AndGrowsWithTheProject()
    {
        var document = WithDevices(11, 1);

        var texts = Texts(document, 1);
        Assert.Contains("Device list", texts);
        Assert.True(texts.IndexOf("E2") < texts.IndexOf("E11")); // E2 before E11
        Assert.Contains("Lamp 11", texts);
        Assert.Contains(TestParts.Lamp.Mpn, texts);
        Assert.Contains("Cab", texts);
        Assert.DoesNotContain("E12", texts);

        document = document.Run(new Dcad.Core.Commands.Devices.AddDevice(new Device { Id = DeviceId.New(), Tag = "E12", Parts = DeviceParts.Only(TestParts.Lamp.Id) }));
        Assert.Contains("E12", Texts(document, 1));
    }

    [Fact]
    public void ALongDeviceList_FlowsOverTheNextPage_AndSaysWhatIsNotListed()
    {
        var perPage = GeneratedPages.RowsPerPage(PlotFrameDefaults.All[PlotFrameDefaults.A3LandscapeId]);
        var document = WithDevices((2 * perPage) + 3, 1, 2);

        Assert.Contains("E" + perPage, Texts(document, 1));
        Assert.DoesNotContain("E" + (perPage + 1), Texts(document, 1));
        Assert.Contains("E" + (perPage + 1), Texts(document, 2));
        Assert.Contains("3 more device(s) - add a Device list page to list them", Texts(document, 2));
    }

    [Fact]
    public void ATextTooLongForItsColumn_IsCut_SoItNeverRunsIntoTheNext()
    {
        var document = Empty().Run(new AddSheet(NewSheet(1, 1) with { Kind = SheetKind.DeviceList }));
        document = document.Run(new Dcad.Core.Commands.Devices.AddDevice(new Device { Id = DeviceId.New(), Tag = "E1", Description = new string('W', 200), Parts = DeviceParts.Only(TestParts.Lamp.Id) }));

        var cell = Assert.Single(Texts(document, 1), t => t.StartsWith("WWW", StringComparison.Ordinal));
        Assert.EndsWith("\u2026", cell, StringComparison.Ordinal);
        Assert.InRange(cell.Length, 5, 80);
    }
}
