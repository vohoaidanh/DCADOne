// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Model;
using SkiaSharp;

namespace Dcad.Canvas.Rendering;

/// <summary>
/// Keeps the layers that change only with the document, the view or the selection - sheet frame, scene and selection
/// highlight - as one recorded <see cref="SKPicture"/>, so a frame caused only by the pointer (hover, snap marker, tool
/// preview) replays the picture instead of walking the scene again. Owned by one canvas; <see cref="Renderer"/> stays
/// stateless. Thread-safe: a draw operation may run on the render thread.
/// <para>
/// A picture is recorded only when the same layers are drawn in two frames in a row. While panning or zooming every frame
/// has a new view, so recording each one would cost more than drawing it; those frames draw directly, and the first
/// repeated frame (the pointer moving over a still view) records the picture that the following frames replay.
/// </para>
/// </summary>
public sealed class BaseLayerCache : IDisposable
{
    private readonly Lock _lock = new();
    private Key? _key;
    private Key? _lastUncached;
    private SKPicture? _picture;
    private bool _disposed;

    /// <summary>How many times the layers were recorded (a cache miss); for tests and diagnostics.</summary>
    public int Recordings { get; private set; }

    /// <summary>Draws the frame (when <paramref name="template"/> and <paramref name="sheet"/> are set), the scene and the
    /// highlight of <paramref name="selected"/>, from the cached picture when nothing they depend on changed. CR-25: the
    /// <paramref name="document"/> fills the title block as it is printed (project name, page count, author).</summary>
    public void Draw(SKCanvas canvas, Viewport viewport, Scene? scene, SheetTemplate? template, Sheet? sheet, IReadOnlySet<EntityRef> selected, RenderOptions? options = null, ProjectDocument? document = null)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(selected);
        var opts = options ?? RenderOptions.Default;
        var key = new Key(viewport, scene, template, sheet, selected, opts, document);
        lock (_lock)
        {
            if (_disposed)
            {
                DrawLayers(canvas, viewport, scene, template, sheet, selected, opts, document);
                return;
            }

            if (_picture is null || !key.Matches(_key))
            {
                if (!key.Matches(_lastUncached))
                {
                    // A new view (pan, zoom, edit): draw it directly; record only if the next frame repeats it.
                    _lastUncached = key;
                    DrawLayers(canvas, viewport, scene, template, sheet, selected, opts, document);
                    return;
                }

                _lastUncached = null;
                _picture?.Dispose();
                using var recorder = new SKPictureRecorder();
                var recording = recorder.BeginRecording(new SKRect(0, 0, (float)viewport.ScreenWidth, (float)viewport.ScreenHeight));
                DrawLayers(recording, viewport, scene, template, sheet, selected, opts, document);
                _picture = recorder.EndRecording();
                _key = key;
                Recordings++;
            }

            canvas.DrawPicture(_picture);
        }
    }

    /// <summary>The same layers drawn directly, without caching (also what a disposed cache does).</summary>
    public static void DrawLayers(SKCanvas canvas, Viewport viewport, Scene? scene, SheetTemplate? template, Sheet? sheet, IReadOnlySet<EntityRef> selected, RenderOptions? options = null, ProjectDocument? document = null)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(selected);
        if (template is not null && sheet is not null)
        {
            Renderer.DrawFrame(canvas, viewport, template, sheet, options, document);
        }
        else if (template is null && options?.GridStepMm is > 0)
        {
            // A drawing with no paper (the component editor, CE-03): the grid everywhere it is seen (D-94: on a board).
            if (options.Board)
            {
                Renderer.DrawBoard(canvas, viewport, options);
            }
            else
            {
                Renderer.DrawGrid(canvas, viewport, new Rect2(-1e6, -1e6, 1e6, 1e6), options);
            }
        }

        if (scene is not null)
        {
            Renderer.DrawBase(canvas, viewport, scene, options);
            if (selected.Count > 0)
            {
                Renderer.DrawOverlay(canvas, viewport, scene, selected, options);
            }
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            _disposed = true;
            _picture?.Dispose();
            _picture = null;
        }
    }

    /// <summary>What the cached picture depends on. The model objects are immutable, so identity is enough and avoids a
    /// deep comparison of the scene or sheet on every frame.</summary>
    private sealed record Key(Viewport Viewport, Scene? Scene, SheetTemplate? Template, Sheet? Sheet, IReadOnlySet<EntityRef> Selected, RenderOptions Options, ProjectDocument? Document)
    {
        public bool Matches(Key? other) =>
            other is not null
            && Viewport.Equals(other.Viewport)
            && ReferenceEquals(Scene, other.Scene)
            && ReferenceEquals(Template, other.Template)
            && ReferenceEquals(Sheet, other.Sheet)
            && ReferenceEquals(Selected, other.Selected)
            && ReferenceEquals(Document, other.Document)
            && Options.Equals(other.Options);
    }
}
