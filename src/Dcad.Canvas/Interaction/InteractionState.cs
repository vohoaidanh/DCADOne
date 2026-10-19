// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas.Rendering;
using Dcad.Core;

namespace Dcad.Canvas.Interaction;

/// <summary>
/// Viewport, selection, hover, snap result and tool preview geometry. A plain observable object with
/// no drawing code (the Renderer reads it; tools write to it). See docs/03-architecture.md section 4.
/// </summary>
public sealed class InteractionState
{
    public event Action? Changed;

    private Viewport _viewport;

    public InteractionState(Viewport viewport) => _viewport = viewport;

    public Viewport Viewport
    {
        get => _viewport;
        set
        {
            _viewport = value;
            Changed?.Invoke();
        }
    }

    public HashSet<RenderOwner> Selected { get; } = [];

    public RenderOwner? Hover { get; set; }

    public SnapResult? Snap { get; set; }

    /// <summary>World-space points of the active tool's preview geometry (rubber-band box, wire-in-progress, drag ghost), or null.</summary>
    public IReadOnlyList<Point2>? ToolPreview { get; set; }

    public void ReplaceSelection(IEnumerable<RenderOwner> owners)
    {
        Selected.Clear();
        Selected.UnionWith(owners);
        Changed?.Invoke();
    }

    public void ClearSelection()
    {
        if (Selected.Count == 0)
        {
            return;
        }

        Selected.Clear();
        Changed?.Invoke();
    }

    public void NotifyChanged() => Changed?.Invoke();
}
