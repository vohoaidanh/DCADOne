// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.App.ViewModels;

/// <summary>An entry of the project's location pick-list; <see cref="Code"/> null means "no location".</summary>
public sealed record LocationOption(string? Code, string Label)
{
    public override string ToString() => Label;
}
