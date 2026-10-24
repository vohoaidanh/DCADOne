// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using CommunityToolkit.Mvvm.ComponentModel;

namespace Dcad.App.ViewModels;

/// <summary>A ribbon tab and its groups (SH-05).</summary>
public sealed partial class RibbonTabViewModel(string id, string label, IReadOnlyList<RibbonGroupViewModel> groups) : ObservableObject
{
    [ObservableProperty]
    private bool _isSelected;

    public string Id { get; } = id;

    public string Label { get; } = label;

    public IReadOnlyList<RibbonGroupViewModel> Groups { get; } = groups;
}
