// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.Frozen;
using Dcad.Canvas.Rendering;
using Dcad.Core;
using Dcad.Core.Model;

namespace Dcad.Canvas.Interaction;

/// <summary>CR-22: one text of a placed symbol - the symbol (its owner on the page) and the text field.</summary>
public readonly record struct TextPick(EntityRef Owner, string Field);

/// <summary>
/// An immutable copy of what <see cref="InteractionState"/> shows in one frame (<see cref="InteractionState.Snapshot"/>).
/// A draw operation may be replayed on the render thread while the UI thread keeps changing the state, so it must
/// never read the live state: it reads this. <see cref="Selected"/> keeps its identity while the selection does not
/// change, which lets a cached layer compare it by reference.
/// </summary>
public sealed record InteractionFrame(
    IReadOnlySet<EntityRef> Selected,
    SnapResult? Snap,
    IReadOnlyList<Point2>? ToolPreview,
    bool ToolPreviewIsBox = false,
    EntityRef? Hover = null,
    Point2? HoverPin = null,
    bool EmphasizeFreePins = false,
    GhostSymbol? Ghost = null,
    MoveGhost? Moving = null,
    GhostText? GhostText = null,
    IReadOnlyList<IReadOnlyList<Point2>>? ToolPreviews = null,
    IReadOnlyList<Point2>? RingedPins = null,
    Rect2? HoverText = null,
    TextPick? PickedText = null,
    IReadOnlyList<IReadOnlyList<Point2>>? Outlines = null,
    bool ToolPreviewRefused = false,
    IReadOnlyList<Point2>? Grips = null)
{
    public static InteractionFrame Empty { get; } = new(FrozenSet<EntityRef>.Empty, null, null);
}
