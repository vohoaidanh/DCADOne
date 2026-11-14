// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.Sdk.Library;

namespace Dcad.Modules.Library.Sources;

/// <summary>One row of Settings ▸ Libraries (LB-03): a library source and its two switches.</summary>
public sealed partial class SourceRowViewModel(LibrarySource source, SourcesViewModel owner) : ObservableObject
{
    public LibrarySource Source { get; private set; } = source;

    public string Id => Source.Id;

    public string Name => Source.Name;

    public string Folder => IsBundled ? LibraryStrings.Bundled : Source.Path;

    public string Parts => Source.Missing ? "—" : Source.PartCount.ToString(System.Globalization.CultureInfo.CurrentCulture);

    public string Symbols => Source.Missing ? "—" : Source.SymbolCount.ToString(System.Globalization.CultureInfo.CurrentCulture);

    public bool IsBundled => Source.Kind == LibrarySourceKind.Bundled;

    public bool IsUser => !IsBundled;

    public bool IsMissing => Source.Missing;

    public string LockTip => IsBundled ? LibraryStrings.BundledFixed : Source.ReadOnly ? LibraryStrings.LockOn : LibraryStrings.LockOff;

    /// <summary>On / off (<see cref="ILibraryService.SetEnabled"/>); the bundled row is always on.</summary>
    public bool IsEnabled
    {
        get => Source.Enabled;
        set
        {
            if (value != Source.Enabled && IsUser)
            {
                owner.SetEnabled(this, value);
            }
        }
    }

    public bool IsReadOnly => Source.ReadOnly;

    internal void Update(LibrarySource source)
    {
        Source = source;
        OnPropertyChanged(string.Empty);
    }

    [RelayCommand]
    private void ToggleLock()
    {
        if (IsUser)
        {
            owner.SetReadOnly(this, !Source.ReadOnly);
        }
    }
}
