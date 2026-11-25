// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;
using Dcad.Modules.Library.Frames;

namespace Dcad.Modules.Library.PlotFrames.Editing;

/// <summary>
/// The editing of one plot frame (CR-35, as <c>PartEditSession</c> is for a part): an <see cref="EditSession{T}"/> of the frame, and
/// where it is saved.
/// </summary>
/// <param name="frame">The frame as it is now (or as a new one starts).</param>
/// <param name="target">Where it is saved: a library or the project.</param>
/// <param name="readOnly">Nothing can be edited (a place that cannot be written to).</param>
/// <param name="isNew">A frame not saved yet: dirty from the start.</param>
public sealed class FrameEditSession(PlotFrame frame, PlotFrameTarget target, bool readOnly = false, bool isNew = false)
    : EditSession<PlotFrame>(frame, readOnly, isNew)
{
    public PlotFrameTarget Target { get; } = target ?? throw new ArgumentNullException(nameof(target));
}
