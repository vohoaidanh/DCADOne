// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas.Interaction;
using Dcad.Canvas.Rendering;
using Dcad.Canvas.Routing;
using Dcad.Canvas.Tools;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.IO.Project;
using Dcad.IO.Project.Library;

namespace Dcad.App.Tests;

/// <summary>CR-47 on a real drawing, samples/machine-24v.dcad.</summary>
public sealed class WiresApartTests
{
    private readonly IPartCatalog _catalog;
    private readonly ProjectDocument _document;

    public WiresApartTests()
    {
        var root = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(root, "dcad.slnx")))
        {
            root = Path.GetDirectoryName(root)!;
        }

        _catalog = LibraryStore.Load([Path.Combine(root, "tests", "TestLibrary"), Path.Combine(root, "library")]);
        _document = ProjectStorage.Load(Path.Combine(root, "samples", "machine-24v.dcad")).Document;
    }

    [Fact]
    public void WiresThatLayOnAnotherWithNoPinInCommon_AreDrawnApart()
    {
        var off = Drawn(_document with { Settings = _document.Settings with { Drawing = _document.Settings.Drawing with { KeepWiresApart = false } } });
        var on = Drawn(_document);

        Assert.True(OnStrangers(off) > 250, $"{OnStrangers(off)}");
        // What is left runs straight from pin to pin through the symbols of one row (page 3): no run of it can move (WR-05).
        Assert.True(OnStrangers(on) < 250, $"{OnStrangers(on)}");
        foreach (var (before, after) in off.SelectMany(w => w).Zip(on.SelectMany(w => w)))
        {
            Assert.Equal((before.Points[0], before.Points[^1], before.Points.Count), (after.Points[0], after.Points[^1], after.Points.Count));
        }
    }

    /// <summary>What the pointer shows is what a release draws, for every symbol of every page.</summary>
    [Fact]
    public void TheGhostOfAMove_IsThePageAfterIt()
    {
        var context = new CommandContext(_catalog);
        foreach (var sheet in _document.Sheets.Values)
        {
            var scene = SceneBuilder.Build(sheet, _document, _catalog);
            foreach (var symbol in sheet.Symbols.Values)
            {
                var delta = new Point2(10, -5);
                var targets = SheetMove.Targets(sheet, [EntityRef.Of(symbol.Id)]);

                var ghost = SheetMove.Preview(scene, sheet, targets, delta, keepApart: true);
                var after = SheetMove.Move(scene, sheet, targets, delta).Command.Apply(_document, context).Document!;

                var paths = Wires(after.Sheets[sheet.Id], after).Select(w => string.Join(' ', w.Points)).ToHashSet();
                Assert.All(ghost.Wires, w => Assert.Contains(string.Join(' ', w), paths));
            }
        }
    }

    private List<List<WireRenderItem>> Drawn(ProjectDocument document) => [.. document.Sheets.Values.Select(s => Wires(s, document))];

    private List<WireRenderItem> Wires(Sheet sheet, ProjectDocument document) =>
        [.. SceneBuilder.Build(sheet, document, _catalog).Items.OfType<WireRenderItem>()];

    /// <summary>The length of wires lying on a wire they share no end with, in mm.</summary>
    private static double OnStrangers(List<List<WireRenderItem>> pages) => pages.Sum(wires =>
        wires.SelectMany((a, i) => wires.Skip(i + 1).Where(b => !SharesEnd(a, b)).Select(b => WireSpreader.OverlapMm(a.Points, b.Points))).Sum());

    private static bool SharesEnd(WireRenderItem a, WireRenderItem b) =>
        a.Points[0] == b.Points[0] || a.Points[0] == b.Points[^1] || a.Points[^1] == b.Points[0] || a.Points[^1] == b.Points[^1];
}
