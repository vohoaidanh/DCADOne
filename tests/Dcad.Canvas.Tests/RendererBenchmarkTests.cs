// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Diagnostics;
using Dcad.Canvas.Rendering;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Model;
using SkiaSharp;

namespace Dcad.Canvas.Tests;

/// <summary>M4-T8: 10k-primitive render benchmark (docs/10-implementation-plan.md).</summary>
public sealed class RendererBenchmarkTests
{
    private const int ItemCount = 10_000;

    [Fact]
    public void FullRender_Of10kItems_AndOverlayRedraw_StayWithinBudget()
    {
        var items = BuildItems(ItemCount);
        var scene = new Scene(items);
        var viewport = new Viewport(new Point2(500, 500), 1, 1000, 1000);

        using var bitmap = new SKBitmap(1000, 1000);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.White);

        // Warm up JIT/caches once; the timed pass below measures steady-state throughput.
        Renderer.DrawBase(canvas, viewport, scene);

        var fullRender = Stopwatch.StartNew();
        Renderer.DrawBase(canvas, viewport, scene);
        fullRender.Stop();

        var selected = items.Take(50).Select(i => i.Owner).ToHashSet();
        Renderer.DrawOverlay(canvas, viewport, scene, selected);

        var overlay = Stopwatch.StartNew();
        Renderer.DrawOverlay(canvas, viewport, scene, selected);
        overlay.Stop();

        // Reported for the PR description (docs/10-implementation-plan.md M4-T8 "Report numbers in PR").
        Console.WriteLine($"Full render of {ItemCount} items: {fullRender.Elapsed.TotalMilliseconds:F2} ms");
        Console.WriteLine($"Overlay-only redraw: {overlay.Elapsed.TotalMilliseconds:F2} ms");

        // Overlay budget is tracked as < 4 ms "on a dev machine"; CI/shared runners can be slower, so this
        // uses a looser bound, consistent with the NetBuilder benchmark's note in docs/net-builder-optimization.md.
        Assert.True(overlay.Elapsed.TotalMilliseconds < 50, $"Overlay redraw took {overlay.Elapsed.TotalMilliseconds} ms, expected < 50 ms.");
        Assert.True(fullRender.Elapsed.TotalMilliseconds < 2000, $"Full render took {fullRender.Elapsed.TotalMilliseconds} ms, expected < 2000 ms.");
    }

    [Fact]
    public void PointerOnlyFrame_ReplaysTheCachedBaseLayer()
    {
        // A hover / snap-marker frame: before the BaseLayerCache it walked and drew the whole scene again.
        var items = BuildItems(ItemCount);
        var scene = new Scene(items);
        var viewport = new Viewport(new Point2(500, 500), 1, 1000, 1000);
        IReadOnlySet<EntityRef> selected = items.Take(50).Select(i => i.Owner).ToHashSet();
        using var bitmap = new SKBitmap(1000, 1000);
        using var canvas = new SKCanvas(bitmap);
        using var cache = new BaseLayerCache();

        BaseLayerCache.DrawLayers(canvas, viewport, scene, null, null, selected);
        cache.Draw(canvas, viewport, scene, null, null, selected);

        const int frames = 20;
        var direct = Stopwatch.StartNew();
        for (var i = 0; i < frames; i++)
        {
            BaseLayerCache.DrawLayers(canvas, viewport, scene, null, null, selected);
        }

        direct.Stop();
        var replay = Stopwatch.StartNew();
        for (var i = 0; i < frames; i++)
        {
            cache.Draw(canvas, viewport, scene, null, null, selected);
        }

        replay.Stop();

        // Measured 2026-10-24 (Release, CPU raster): direct ~12.5 ms, cached ~4.7 ms per frame.
        Console.WriteLine($"Pointer-only frame, {ItemCount} items: direct {direct.Elapsed.TotalMilliseconds / frames:F2} ms, cached {replay.Elapsed.TotalMilliseconds / frames:F2} ms");
        Assert.Equal(1, cache.Recordings);
    }

    private static List<RenderItem> BuildItems(int count)
    {
        var items = new List<RenderItem>(count);
        var random = new Random(1);
        for (var i = 0; i < count; i++)
        {
            var x = random.NextDouble() * 1000;
            var y = random.NextDouble() * 1000;
            var owner = new EntityRef(EntityKind.Wire, Guid.NewGuid());
            var from = new Point2(x, y);
            var to = new Point2(x + 5, y + 5);
            items.Add(new WireRenderItem { Owner = owner, Bounds = Rect2.FromCorners(from, to), Points = ValueList.From([from, to]) });
        }

        return items;
    }
}
