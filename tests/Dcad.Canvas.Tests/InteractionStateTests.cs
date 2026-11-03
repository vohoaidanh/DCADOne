// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas.Interaction;
using Dcad.Canvas.Rendering;
using Dcad.Core;
using Dcad.Core.Model;

namespace Dcad.Canvas.Tests;

/// <summary>Changed must fire for every mutation a host uses to decide when to redraw.</summary>
public sealed class InteractionStateTests
{
    [Fact]
    public void SettingHover_RaisesChanged()
    {
        var state = new InteractionState(new Viewport(Point2.Origin, 1, 800, 600));
        var raised = false;
        state.Changed += () => raised = true;

        state.Hover = new EntityRef(EntityKind.Wire, Guid.NewGuid());

        Assert.True(raised);
    }

    [Fact]
    public void SettingSnap_RaisesChanged()
    {
        var state = new InteractionState(new Viewport(Point2.Origin, 1, 800, 600));
        var raised = false;
        state.Changed += () => raised = true;

        state.Snap = new SnapResult(new Point2(1, 1), SnapKind.Grid, null);

        Assert.True(raised);
    }

    [Fact]
    public void SettingToolPreview_RaisesChanged()
    {
        var state = new InteractionState(new Viewport(Point2.Origin, 1, 800, 600));
        var raised = false;
        state.Changed += () => raised = true;

        state.ToolPreview = [new Point2(1, 1), new Point2(2, 2)];

        Assert.True(raised);
    }
}
