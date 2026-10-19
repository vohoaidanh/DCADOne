// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Input;
using Dcad.Core;

namespace Dcad.Canvas.Avalonia;

/// <summary>A pointer event already converted to world coordinates via the control's current viewport.</summary>
public sealed class CadPointerEventArgs(
    Point2 worldPoint,
    MouseButton changedButton = MouseButton.None,
    KeyModifiers keyModifiers = KeyModifiers.None,
    int clickCount = 1) : EventArgs
{
    public Point2 WorldPoint { get; } = worldPoint;

    public MouseButton ChangedButton { get; } = changedButton;

    public KeyModifiers KeyModifiers { get; } = keyModifiers;

    public int ClickCount { get; } = clickCount;
}
