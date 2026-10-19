// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia;
using Avalonia.Media;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using Dcad.Canvas.Interaction;
using Dcad.Canvas.Rendering;
using Dcad.Core.Model;
using SkiaSharp;

namespace Dcad.Canvas.Avalonia;

/// <summary>
/// The only class in dcad touching the unstable Skia lease API (<see cref="ISkiaSharpApiLeaseFeature"/>),
/// per docs/03-architecture.md section 4. Drawing itself is delegated to the stateless <see cref="Renderer"/>.
/// A new instance is captured per <see cref="CadCanvasControl.Render"/> call because this operation may be
/// replayed on the render thread after the UI thread has already moved on to new state.
/// </summary>
internal sealed class CadDrawOperation : ICustomDrawOperation
{
    private readonly Scene? _scene;
    private readonly Viewport _viewport;
    private readonly SheetTemplate? _template;
    private readonly Sheet? _sheet;
    private readonly InteractionState? _interactionState;

    public CadDrawOperation(Rect bounds, Scene? scene, Viewport viewport, SheetTemplate? template, Sheet? sheet, InteractionState? interactionState)
    {
        Bounds = bounds;
        _scene = scene;
        _viewport = viewport;
        _template = template;
        _sheet = sheet;
        _interactionState = interactionState;
    }

    public Rect Bounds { get; }

    public bool HitTest(Point p) => Bounds.Contains(p);

    public bool Equals(ICustomDrawOperation? other) =>
        other is CadDrawOperation o
        && o.Bounds == Bounds
        && ReferenceEquals(o._scene, _scene)
        && o._viewport.Equals(_viewport)
        && ReferenceEquals(o._template, _template)
        && ReferenceEquals(o._sheet, _sheet)
        && ReferenceEquals(o._interactionState, _interactionState);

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
        using (var background = new SKPaint { Color = SKColors.White, Style = SKPaintStyle.Fill })
        {
            canvas.DrawRect(new SKRect(0, 0, (float)Bounds.Width, (float)Bounds.Height), background);
        }

        if (_template is not null && _sheet is not null)
        {
            Renderer.DrawFrame(canvas, _viewport, _template, _sheet);
        }

        if (_scene is not null)
        {
            Renderer.DrawBase(canvas, _viewport, _scene);

            if (_interactionState?.Selected is { Count: > 0 } selected)
            {
                Renderer.DrawOverlay(canvas, _viewport, _scene, selected);
            }
        }

        if (_interactionState is not null)
        {
            Renderer.DrawInteraction(canvas, _viewport, _interactionState);
        }

        canvas.Restore();
    }

    public void Dispose()
    {
    }
}
