// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;

namespace Dcad.Canvas.Tools;

/// <summary>
/// A pointer/keyboard state machine that emits previews (via <see cref="ToolContext.State"/>) and
/// commands (via <see cref="ToolContext.Commands"/>). See docs/03-architecture.md section 4.
/// </summary>
public interface ITool
{
    void PointerDown(ToolContext context, Point2 worldPoint);

    void PointerMove(ToolContext context, Point2 worldPoint);

    void PointerUp(ToolContext context, Point2 worldPoint);

    /// <summary>Aborts any in-progress gesture (e.g. Escape) without emitting a command.</summary>
    void Cancel(ToolContext context);
}
