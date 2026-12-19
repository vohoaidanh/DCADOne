// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Core.Model;

/// <summary>CR-50: the side of a channel box a function's pins leave from.</summary>
public enum BoxSide
{
    Left,
    Right,
    Top,
    Bottom,
}

/// <summary>CR-50: one function drawn in a channel box; <paramref name="Side"/> null = where its kind belongs (<see cref="ChannelBox"/>).</summary>
public sealed record BoxFunction(string Id, BoxSide? Side = null);
