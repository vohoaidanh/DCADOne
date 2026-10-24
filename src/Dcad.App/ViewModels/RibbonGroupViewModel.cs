// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.App.ViewModels;

/// <summary>A ribbon group: caption under its items (SH-05).</summary>
public sealed class RibbonGroupViewModel(string label, IReadOnlyList<RibbonItemViewModel> items)
{
    public string Label { get; } = label;

    public IReadOnlyList<RibbonItemViewModel> Items { get; } = items;
}
