// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas.Interaction;
using Dcad.Canvas.Rendering;
using Dcad.Core;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Model;
using SkiaSharp;
using static Dcad.Canvas.Tests.Fixture;

namespace Dcad.Canvas.Tests;

/// <summary>The cached base layer (frame, scene, selection) and the interaction snapshot the render thread reads.</summary>
public sealed class BaseLayerCacheTests
{
    private static readonly PlotFrame PlotFrame = PlotFrameDefaults.All[PlotFrameDefaults.A4LandscapeId];

    private static (Sheet Sheet, Scene Scene) TwoLamps()
    {
        var doc = Empty()
            .Run(new AddDevice(NewDevice(1, "E1", TestParts.Lamp.Id)))
            .Run(new AddDevice(NewDevice(2, "E2", TestParts.Lamp.Id)))
            .Run(new AddSheet(NewSheet(1, 1) with { PlotFrameId = PlotFrameDefaults.A4LandscapeId }))
            .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(1), DeviceId = D(1), Position = new Point2(40, 60) }))
            .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(2), DeviceId = D(2), Position = new Point2(120, 60) }));
        var sheet = doc.Sheets[S(1)];
        return (sheet, SceneBuilder.Build(sheet, doc, TestParts.Catalog));
    }

    private static Viewport View(double zoom = 2) => new(new Point2(PlotFrame.Format.WidthMm / 2, PlotFrame.Format.HeightMm / 2), zoom, 640, 460);

    private static byte[] Pixels(Action<SKCanvas> draw)
    {
        using var bitmap = new SKBitmap(640, 460);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.White);
            draw(canvas);
        }

        return bitmap.Bytes;
    }

    [Fact]
    public void Draw_RecordsOnce_WhileNothingItDependsOnChanges()
    {
        var (sheet, scene) = TwoLamps();
        using var cache = new BaseLayerCache();
        var selection = InteractionFrame.Empty.Selected;

        Pixels(c => cache.Draw(c, View(), scene, PlotFrame, sheet, selection));
        Pixels(c => cache.Draw(c, View(), scene, PlotFrame, sheet, selection));
        Pixels(c => cache.Draw(c, View(), scene, PlotFrame, sheet, selection));
        Pixels(c => cache.Draw(c, View(), scene, PlotFrame, sheet, selection));

        Assert.Equal(1, cache.Recordings);
    }

    [Fact]
    public void Draw_RecordsAgain_WhenTheViewOrTheSelectionChanges_AndRepeats()
    {
        var (sheet, scene) = TwoLamps();
        using var cache = new BaseLayerCache();
        var state = new InteractionState(View());
        void Frame(double zoom) => Pixels(c => cache.Draw(c, View(zoom), scene, PlotFrame, sheet, state.Snapshot().Selected));

        Frame(2);
        Frame(2); // repeated: recorded
        Frame(3);
        Frame(3); // new view, repeated: recorded again
        state.ReplaceSelection([EntityRef.Of(Sym(1))]);
        Frame(3);
        Frame(3); // new selection, repeated: recorded again

        Assert.Equal(3, cache.Recordings);
    }

    [Fact]
    public void PanningOrZooming_DrawsDirectly_WithoutRecordingEveryFrame()
    {
        var (sheet, scene) = TwoLamps();
        using var cache = new BaseLayerCache();
        var selection = InteractionFrame.Empty.Selected;

        for (var i = 0; i < 10; i++)
        {
            Pixels(c => cache.Draw(c, View(2 + i * 0.1), scene, PlotFrame, sheet, selection));
        }

        Assert.Equal(0, cache.Recordings);
    }

    [Fact]
    public void TheCachedPicture_DrawsTheSamePixels_AsDrawingDirectly()
    {
        var (sheet, scene) = TwoLamps();
        using var cache = new BaseLayerCache();
        IReadOnlySet<EntityRef> selection = new HashSet<EntityRef> { EntityRef.Of(Sym(2)) };

        var direct = Pixels(c => BaseLayerCache.DrawLayers(c, View(), scene, PlotFrame, sheet, selection));
        var first = Pixels(c => cache.Draw(c, View(), scene, PlotFrame, sheet, selection));
        var replayed = Pixels(c => cache.Draw(c, View(), scene, PlotFrame, sheet, selection));

        Assert.Equal(direct, first);
        Assert.Equal(direct, replayed);
    }

    [Fact]
    public void ADisposedCache_StillDraws_WithoutCaching()
    {
        var (sheet, scene) = TwoLamps();
        var cache = new BaseLayerCache();
        cache.Dispose();
        var selection = InteractionFrame.Empty.Selected;

        var drawn = Pixels(c => cache.Draw(c, View(), scene, PlotFrame, sheet, selection));

        Assert.Equal(Pixels(c => BaseLayerCache.DrawLayers(c, View(), scene, PlotFrame, sheet, selection)), drawn);
        Assert.Equal(0, cache.Recordings);
    }

    [Fact]
    public void Snapshot_KeepsTheSelectionIdentity_UntilTheSelectionChanges()
    {
        var state = new InteractionState(View());
        state.Selected.Add(EntityRef.Of(Sym(1))); // mutated directly, as tools may

        var first = state.Snapshot();
        state.Snap = new SnapResult(new Point2(1, 2), SnapKind.Grid, null);
        var second = state.Snapshot();
        state.Selected.Add(EntityRef.Of(Sym(2)));
        var third = state.Snapshot();

        Assert.Same(first.Selected, second.Selected);
        Assert.NotSame(second.Selected, third.Selected);
        Assert.Equal(2, third.Selected.Count);
        Assert.Single(first.Selected); // a snapshot never changes afterwards
        Assert.Equal(new Point2(1, 2), second.Snap?.WorldPoint);
    }
}
