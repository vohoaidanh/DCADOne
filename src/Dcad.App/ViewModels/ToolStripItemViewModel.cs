// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Dcad.App.ViewModels;

/// <summary>A button of the quick tool strip at the right of the drawing (SH-11); <see cref="IsActive"/> marks the
/// running tool. A null <see cref="Command"/> is a separator.</summary>
public sealed partial class ToolStripItemViewModel(string icon, string toolTip, ICommand? command, string? commandName) : ObservableObject
{
    [ObservableProperty]
    private bool _isActive;

    public string Icon { get; } = icon;

    public string ToolTip { get; } = toolTip;

    public ICommand? Command { get; } = command;

    /// <summary>The typed command this tool runs (SELECT, WIRE, …), matched against the running command.</summary>
    public string? CommandName { get; } = commandName;

    public bool IsSeparator => Command is null;
}
