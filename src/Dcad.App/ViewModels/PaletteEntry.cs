// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Dcad.App.ViewModels;

/// <summary>One row of the command palette (SH-15): label, shortcut, where it lives, and what it runs.
/// <see cref="SearchText"/> holds the English and Vietnamese labels and the command name, lower case.</summary>
public sealed partial class PaletteEntry(string label, string? shortcut, string group, string searchText, ICommand run) : ObservableObject
{
    [ObservableProperty]
    private bool _isSelected;

    public string Label { get; } = label;

    public string? Shortcut { get; } = shortcut;

    /// <summary>The ribbon tab (or "Command") the entry comes from.</summary>
    public string Group { get; } = group;

    public string SearchText { get; } = searchText;

    public ICommand Run { get; } = run;
}
