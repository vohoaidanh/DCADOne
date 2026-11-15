// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using CommunityToolkit.Mvvm.Input;
using Dcad.Modules.Library.PartEditor.Editing;

namespace Dcad.Modules.Library.PartEditor.Editor;

/// <summary>The Save preview dialog (K-06, CE §10): the lines of <see cref="SavePreview"/>, [Save] [Cancel].</summary>
public sealed partial class SavePreviewViewModel(SavePreview preview)
{
    public IReadOnlyList<string> Lines { get; } = (preview ?? throw new ArgumentNullException(nameof(preview))).Lines;

    /// <summary>True once Save was chosen; Cancel or closing the window leaves it false.</summary>
    public bool Confirmed { get; private set; }

    /// <summary>Raised when the dialog should close.</summary>
    public event EventHandler? Closed;

    [RelayCommand]
    private void Save()
    {
        Confirmed = true;
        Closed?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void Cancel() => Closed?.Invoke(this, EventArgs.Empty);
}
