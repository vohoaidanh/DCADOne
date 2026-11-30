// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia;
using Avalonia.Media;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using Dcad.Canvas.Interaction;
using Dcad.Canvas.Rendering;
using Dcad.Core;
using Dcad.Core.Model;
using SkiaSharp;
using RenderOptions = Dcad.Canvas.Rendering.RenderOptions;

namespace Dcad.Canvas.Avalonia;

/// <summary>
/// The only class in dcad touching the unstable Skia lease API (<see cref="ISkiaSharpApiLeaseFeature"/>),
/// per docs/03-architecture.md section 4. Drawing itself is delegated to the stateless <see cref="Renderer"/>.
/// A new instance is captured per <see cref="CadCanvasControl.Render"/> call because this operation may be
/// replayed on the render thread after the UI thread has already moved on to new state: it therefore holds only
/// immutable values (the scene, the sheet and an <see cref="InteractionFrame"/> snapshot), never the live state.
/// The frame, scene and selection come from the control's <see cref="BaseLayerCache"/>, so a pointer-only frame
/// replays them and draws just the snap marker and tool preview.
/// </summary>
internal sealed class CadDrawOperation : ICustomDrawOperation
{
    private readonly Scene? _scene;
    private readonly Viewport _viewport;
    private readonly PlotFrame? _template;
    private readonly Sheet? _sheet;
    private readonly InteractionFrame _interaction;
    private readonly BaseLayerCache _baseLayer;
    private readonly RenderOptions _options;
    private readonly ProjectDocument? _document;

    public CadDrawOperation(Rect bounds, Scene? scene, Viewport viewport, PlotFrame? template, Sheet? sheet, InteractionFrame interaction, BaseLayerCache baseLayer, RenderOptions options, ProjectDocument? document = null)
    {
        _document = document;
        _options = options;
        Bounds = bounds;
        _scene = scene;
        _viewport = viewport;
        _template = template;
        _sheet = sheet;
        _interaction = interaction;
        _baseLayer = baseLayer;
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
        && ReferenceEquals(o._document, _document)
        && ReferenceEquals(o._baseLayer, _baseLayer)
        && o._options.Equals(_options)
        && o._interaction.ToolPreviewIsBox == _interaction.ToolPreviewIsBox
        && o._interaction.Hover == _interaction.Hover
        && o._interaction.HoverPin == _interaction.HoverPin
        && o._interaction.HoverText == _interaction.HoverText
        && o._interaction.PickedText == _interaction.PickedText
        && o._interaction.Ghost == _interaction.Ghost
        && o._interaction.Moving == _interaction.Moving
        && o._interaction.EmphasizeFreePins == _interaction.EmphasizeFreePins
        && ReferenceEquals(o._interaction.Selected, _interaction.Selected)
        && o._interaction.Snap == _interaction.Snap
        && SamePreview(o._interaction.ToolPreview, _interaction.ToolPreview)
        && ReferenceEquals(o._interaction.ToolPreviews, _interaction.ToolPreviews)
        && ReferenceEquals(o._interaction.Outlines, _interaction.Outlines)
        && o._interaction.ToolPreviewRefused == _interaction.ToolPreviewRefused
        && ReferenceEquals(o._interaction.Grips, _interaction.Grips);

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
        using (var background = new SKPaint { Color = _options.Board ? _options.Style.Paper : _options.Style.Outside, Style = SKPaintStyle.Fill })
        {
            canvas.DrawRect(new SKRect(0, 0, (float)Bounds.Width, (float)Bounds.Height), background);
        }

        _baseLayer.Draw(canvas, _viewport, _scene, _template, _sheet, _interaction.Selected, _options, _document);
        Renderer.DrawInteraction(canvas, _viewport, _interaction, _options, _scene);
        canvas.Restore();
    }

    public void Dispose()
    {
    }

    private static bool SamePreview(IReadOnlyList<Point2>? a, IReadOnlyList<Point2>? b) =>
        a is null ? b is null : b is not null && a.SequenceEqual(b);
}
