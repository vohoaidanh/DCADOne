// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using CommunityToolkit.Mvvm.ComponentModel;

namespace Dcad.App.ViewModels;

/// <summary>One autocomplete row of the on-canvas command input (SH-14): <c>WIRE · W — Wire</c>.</summary>
/// <param name="insert">CR-30: the text Enter / Tab puts in the box for it (a value, or "GROUND GND1"); null = <paramref name="name"/>.</param>
public sealed partial class CommandSuggestion(string name, string aliases, string? label, string? insert = null) : ObservableObject
{
    [ObservableProperty]
    private bool _isSelected;

    /// <summary>The command name that runs (WIRE).</summary>
    public string Name { get; } = name;

    /// <summary>Its aliases, joined (W).</summary>
    public string Aliases { get; } = aliases;

    /// <summary>The ribbon label of the command in the UI language, when the ribbon has it.</summary>
    public string? Label { get; } = label;

    /// <summary>CR-30: the text that runs for it.</summary>
    public string Insert { get; } = insert ?? name;

    public string Text => (Aliases.Length == 0 ? Name : $"{Name} · {Aliases}") + (Label is null ? string.Empty : $" — {Label}");
}
