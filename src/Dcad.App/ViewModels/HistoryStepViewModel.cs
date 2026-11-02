// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using CommunityToolkit.Mvvm.ComponentModel;

namespace Dcad.App.ViewModels;

/// <summary>A row of the History tab (SH-29). Rows are reused as the history moves, so the list keeps its scroll position.</summary>
public sealed partial class HistoryStepViewModel : ObservableObject
{
    [ObservableProperty]
    private string _description = string.Empty;

    /// <summary>From the current position: steps to redo (positive) or undo (negative) to get here.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCurrent))]
    [NotifyPropertyChangedFor(nameof(IsRedo))]
    private int _offset;

    public bool IsCurrent => Offset == 0;

    /// <summary>A step that was undone: it can still be redone.</summary>
    public bool IsRedo => Offset > 0;
}
