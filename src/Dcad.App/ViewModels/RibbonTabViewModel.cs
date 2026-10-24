// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using CommunityToolkit.Mvvm.ComponentModel;

namespace Dcad.App.ViewModels;

/// <summary>A ribbon tab and its groups (SH-05); a contextual tab (SH-06) also has a caption and the entity kinds
/// whose selection shows it.</summary>
public sealed partial class RibbonTabViewModel(
    string id,
    string label,
    IReadOnlyList<RibbonGroupViewModel> groups,
    string? caption = null,
    IReadOnlyList<string>? contextKinds = null) : ObservableObject
{
    [ObservableProperty]
    private bool _isSelected;

    public string Id { get; } = id;

    public string Label { get; } = label;

    public IReadOnlyList<RibbonGroupViewModel> Groups { get; } = groups;

    /// <summary>Caption shown above a contextual tab (e.g. WIRE); null for a normal tab.</summary>
    public string? Caption { get; } = caption;

    public IReadOnlyList<string> ContextKinds { get; } = contextKinds ?? [];

    public bool IsContextual => ContextKinds.Count > 0;

    /// <summary>The KeyTip letter of the tab (Alt, then this letter selects it - SH-05).</summary>
    public string KeyTip { get; internal set; } = string.Empty;
}
