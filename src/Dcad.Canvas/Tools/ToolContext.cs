// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas.Interaction;
using Dcad.Canvas.Rendering;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Model;

namespace Dcad.Canvas.Tools;

/// <summary>
/// What a tool needs to turn pointer events into previews and commands: the sheet and document the
/// scene was built from, the current scene and interaction state, plus an output list the tool
/// appends completed commands to. See docs/03-architecture.md section 4.
/// </summary>
public sealed class ToolContext
{
    public required ProjectDocument Document { get; init; }

    public required SheetId SheetId { get; init; }

    public required Scene Scene { get; init; }

    public required InteractionState State { get; init; }

    /// <summary>The modifier keys held during this event.</summary>
    public ToolModifiers Modifiers { get; init; }

    /// <summary>How many Manual wires <see cref="Commands"/> take back to automatic routing (WR-04): the host says so once they have run.</summary>
    public int WiresWentAuto { get; set; }

    /// <summary>Where a point lands on the page's grid; null when GRID is off. A drag snaps what it holds rather than the pointer (SE-03).</summary>
    public Func<Point2, Point2?>? SnapToGrid { get; init; }

    /// <summary>
    /// Commands produced so far; the host applies and clears this after each pointer event. Each entry
    /// is one undo step, so a tool whose single user action needs several commands wraps them in one
    /// <see cref="Transaction"/>.
    /// </summary>
    public List<IDocumentCommand> Commands { get; } = [];
}
