// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Dcad.App.ViewModels;

/// <summary>An entry of the File backstage navigation (SH-07): a page (Info, New, Recent) shown on the right, an
/// action (Open, Save…) that closes the backstage and runs, an item of a later step (disabled), or a separator.</summary>
public sealed partial class BackstageItemViewModel : ObservableObject
{
    [ObservableProperty]
    private bool _isSelected;

    private BackstageItemViewModel(string id, string label, string icon, string? toolTip, ICommand? command, bool isPage, bool isSeparator)
    {
        Id = id;
        Label = label;
        Icon = icon;
        ToolTip = toolTip;
        Command = command;
        IsPage = isPage;
        IsSeparator = isSeparator;
    }

    public string Id { get; }

    public string Label { get; }

    public string Icon { get; }

    /// <summary>For an item of a later step: which step delivers it.</summary>
    public string? ToolTip { get; }

    /// <summary>What a click does (select the page, or run the action); null for a disabled item or a separator.</summary>
    public ICommand? Command { get; }

    public bool IsPage { get; }

    public bool IsSeparator { get; }

    public bool IsAvailable => Command is not null;

    public static BackstageItemViewModel Separator() => new(string.Empty, string.Empty, string.Empty, null, null, false, true);

    public static BackstageItemViewModel Page(string id, string label, string icon, ICommand select) => new(id, label, icon, null, select, true, false);

    public static BackstageItemViewModel Action(string id, string label, string icon, ICommand run) => new(id, label, icon, null, run, false, false);

    public static BackstageItemViewModel Later(string id, string label, string icon, string toolTip) => new(id, label, icon, toolTip, null, false, false);
}
