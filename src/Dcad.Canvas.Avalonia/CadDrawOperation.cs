// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia;
using Avalonia.Media;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using Dcad.Canvas.Rendering;
using SkiaSharp;

namespace Dcad.Canvas.Avalonia;

/// <summary>
/// The only class in dcad touching the unstable Skia lease API (<see cref="ISkiaSharpApiLeaseFeature"/>),
/// per docs/03-architecture.md section 4. Drawing itself is delegated to the stateless <see cref="Renderer"/>.
/// </summary>
internal sealed class CadDrawOperation : ICustomDrawOperation
{
    private readonly Scene? _scene;
    private readonly Viewport _viewport;

    public CadDrawOperation(Rect bounds, Scene? scene, Viewport viewport)
    {
        Bounds = bounds;
        _scene = scene;
        _viewport = viewport;
    }

    public Rect Bounds { get; }

    public bool HitTest(Point p) => Bounds.Contains(p);

    public bool Equals(ICustomDrawOperation? other) =>
        other is CadDrawOperation o && o.Bounds == Bounds && ReferenceEquals(o._scene, _scene) && o._viewport.Equals(_viewport);

    public void Render(ImmediateDrawingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var feature = context.TryGetFeature<ISkiaSharpApiLeaseFeature>();
        if (feature is null)
        {
            return;
        }

        using var lease = feature.Lease();
        var canvas = lease.SkCanvas;
        canvas.Save();
        canvas.ClipRect(new SKRect(0, 0, (float)Bounds.Width, (float)Bounds.Height));
        canvas.Clear(SKColors.White);
        if (_scene is not null)
        {
            Renderer.DrawBase(canvas, _viewport, _scene);
        }

        canvas.Restore();
    }

    public void Dispose()
    {
    }
}
